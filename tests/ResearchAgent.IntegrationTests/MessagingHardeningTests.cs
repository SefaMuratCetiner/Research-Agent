using System.Net;
using System.Net.Http.Json;
using AgentExecution.Application.Common;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ResearchAgent.Application.Abstractions.DeadLetters;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.IntegrationTests;

/// <summary>
/// The fixes from the 2026-11-27 ADR review, against real Postgres and RabbitMQ: health endpoints, the audited
/// dead-letter replay, the shared step budget ledger and the retention job.
/// </summary>
[Collection(nameof(SystemCollection))]
public sealed class MessagingHardeningTests(SystemFixture system)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<WebApplication> AgentAsync()
    {
        if (system.Agent is null)
        {
            await system.StartAgentAsync();
        }

        return system.Agent!;
    }

    private static HttpClient ClientOf(WebApplication app) => new() { BaseAddress = new Uri(app.Urls.First()) };

    [Fact]
    public async Task Liveness_and_readiness_answer_ok()
    {
        using var client = ClientOf(await AgentAsync());

        using var live = await client.GetAsync("/health/live", Ct);
        using var ready = await client.GetAsync("/health/ready", Ct);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task Dead_letter_replay_is_audited_with_the_caller()
    {
        var app = await AgentAsync();
        using var client = ClientOf(app);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/dead-letters/replay?max=5");
        request.Headers.Add("X-Caller-Id", "sefa@ops");

        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<DeadLetterReplayResult>(Ct);
        Assert.NotNull(result);
        Assert.Equal(0, result.Replayed);

        await using var connection = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(Ct);
        var actor = await connection.ExecuteScalarAsync<string?>(
            "SELECT actor FROM outbox WHERE type LIKE '%DeadLettersReplayedV1%' ORDER BY occurred_at DESC LIMIT 1");
        Assert.Equal("sefa@ops", actor);
    }

    [Fact]
    public async Task Parallel_attempts_never_reserve_past_the_step_cap()
    {
        var app = await AgentAsync();
        var runId = Guid.NewGuid();
        var stepId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var cap = Money.FromUsd(0.010m);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<IStepBudgetLedger>();
            Assert.Equal(StepBudgetState.Open, await ledger.OpenAsync(runId, stepId, cap, now, Ct));
            Assert.Equal(StepBudgetState.Open, await ledger.OpenAsync(runId, stepId, cap, now, Ct));

            var outcomes = await Task.WhenAll(Enumerable.Range(0, 20)
                .Select(_ => ledger.TryReserveAsync(stepId, Money.FromUsd(0.001m), Ct)));

            Assert.Equal(10, outcomes.Count(o => o == ReserveOutcome.Reserved));
            Assert.Equal(10, outcomes.Count(o => o == ReserveOutcome.OverCap));
            Assert.Equal(Money.Zero, await ledger.RemainingAsync(stepId, Ct));

            await ledger.CommitAsync(stepId, Money.FromUsd(0.001m), Money.FromUsd(0.0005m), Ct);
            await ledger.ReleaseAsync(stepId, Money.FromUsd(0.001m), Ct);
            Assert.Equal(Money.FromUsd(0.0015m), await ledger.RemainingAsync(stepId, Ct));
        }

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<IStepBudgetLedger>();
            var charge = await ledger.CloseAsync(stepId, now, Ct);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(Ct);

            // 0.0005 spent plus the eight reservations other attempts still hold.
            Assert.Equal(Money.FromUsd(0.0085m), charge);
        }

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<IStepBudgetLedger>();
            Assert.Null(await ledger.CloseAsync(stepId, now, Ct));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(Ct);
            Assert.Equal(ReserveOutcome.Stopped, await ledger.TryReserveAsync(stepId, Money.FromUsd(0.0001m), Ct));
            Assert.Equal(StepBudgetState.Closed, await ledger.OpenAsync(runId, stepId, cap, now, Ct));
        }
    }

    [Fact]
    public async Task A_finished_run_stops_its_open_steps()
    {
        var app = await AgentAsync();
        var runId = Guid.NewGuid();
        var stepId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var scope = app.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<IStepBudgetLedger>();
        await ledger.OpenAsync(runId, stepId, Money.FromUsd(0.05m), now, Ct);
        Assert.Equal(ReserveOutcome.Reserved, await ledger.TryReserveAsync(stepId, Money.FromUsd(0.01m), Ct));

        await ledger.MarkRunFinishedAsync(runId, now, Ct);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(Ct);

        Assert.Equal(ReserveOutcome.Stopped, await ledger.TryReserveAsync(stepId, Money.FromUsd(0.01m), Ct));
        Assert.Equal(StepBudgetState.RunFinished, await ledger.OpenAsync(runId, Guid.NewGuid(), Money.FromUsd(0.05m), now, Ct));
    }

    [Fact]
    public async Task Retention_deletes_old_rows_and_keeps_fresh_ones()
    {
        var app = await AgentAsync();
        var old = DateTimeOffset.UtcNow.AddDays(-90);
        var fresh = DateTimeOffset.UtcNow;
        var oldOutbox = Guid.NewGuid();
        var freshOutbox = Guid.NewGuid();
        var unpublishedOld = Guid.NewGuid();
        var oldInbox = Guid.NewGuid();
        var freshInbox = Guid.NewGuid();
        var oldCall = "it-old-" + Guid.NewGuid().ToString("N");
        var freshCall = "it-fresh-" + Guid.NewGuid().ToString("N");

        await using var connection = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(Ct);
        await connection.ExecuteAsync(
            """
            INSERT INTO outbox (id, type, payload, occurred_at, published_at) VALUES
                (@OldOutbox, 'it', '{}', @Old, @Old), (@FreshOutbox, 'it', '{}', @Fresh, @Fresh), (@UnpublishedOld, 'it', '{}', @Old, NULL);
            UPDATE outbox SET parked_at = @Old WHERE id = @UnpublishedOld;
            INSERT INTO inbox (message_id, consumer, processed_at) VALUES (@OldInbox, 'it', @Old), (@FreshInbox, 'it', @Fresh);
            INSERT INTO model_calls (call_key, purpose, provider, model, response_text, input_tokens, output_tokens, cost_usd, latency_ms, created_at)
            VALUES (@OldCall, 'it', 'fake', 'fake', '', 0, 0, 0, 0, @Old), (@FreshCall, 'it', 'fake', 'fake', '', 0, 0, 0, 0, @Fresh);
            """,
            new { OldOutbox = oldOutbox, FreshOutbox = freshOutbox, UnpublishedOld = unpublishedOld, OldInbox = oldInbox, FreshInbox = freshInbox, OldCall = oldCall, FreshCall = freshCall, Old = old, Fresh = fresh });

        var deleted = await app.Services.GetRequiredService<RetentionJob>().RunOnceAsync(Ct);

        Assert.True(deleted["outbox"] >= 1);
        Assert.True(deleted["inbox"] >= 1);
        Assert.True(deleted["model_calls"] >= 1);
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM outbox WHERE id = @OldOutbox", new { OldOutbox = oldOutbox }));
        Assert.Equal(2, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM outbox WHERE id IN (@FreshOutbox, @UnpublishedOld)", new { FreshOutbox = freshOutbox, UnpublishedOld = unpublishedOld }));
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM inbox WHERE message_id = @OldInbox", new { OldInbox = oldInbox }));
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM inbox WHERE message_id = @FreshInbox", new { FreshInbox = freshInbox }));
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM model_calls WHERE call_key = @OldCall", new { OldCall = oldCall }));
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM model_calls WHERE call_key = @FreshCall", new { FreshCall = freshCall }));
    }
}
