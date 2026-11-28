using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Ai.Common;
using ResearchAgent.Ai.Prices;
using ResearchAgent.Ai.Providers;
using ResearchAgent.Ai.TextGeneration;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Tests.TextGeneration;

public sealed class TextGeneratorPipelineTests
{
    private sealed class FakeProvider(string name, Func<ProviderRequest, Result<ProviderResponse>> respond) : IModelProvider
    {
        public List<ProviderRequest> Calls { get; } = [];
        public string Name => name;

        public Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken)
        {
            lock (Calls)
            {
                Calls.Add(request);
            }

            return Task.FromResult(respond(request));
        }
    }

    private sealed class MemoryStore : IModelCallStore
    {
        public Dictionary<string, StoredModelCall> Calls { get; } = [];
        public Task<StoredModelCall?> FindAsync(string callKey, CancellationToken cancellationToken) =>
            Task.FromResult(Calls.GetValueOrDefault(callKey));
        public Task SaveAsync(StoredModelCall modelCall, CancellationToken cancellationToken)
        {
            Calls[modelCall.CallKey] = modelCall;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
    }

    private static readonly IOptions<AiOptions> _options = Microsoft.Extensions.Options.Options.Create(new AiOptions
    {
        Routes =
        {
            ["judge"] = new RouteOptions { Provider = ProviderNames.OpenAI, Model = "judge-model" },
            ["judge-alt"] = new RouteOptions { Provider = ProviderNames.Anthropic, Model = "alt-model" },
        },
        Prices =
        {
            ["judge-model"] = new ModelPrice { InputPerMillionUsd = 1m, OutputPerMillionUsd = 10m },
            ["alt-model"] = new ModelPrice { InputPerMillionUsd = 1m, OutputPerMillionUsd = 10m },
        },
        CharactersPerToken = 3,
    });

    private static (ITextGenerator Generator, FakeProvider OpenAi, FakeProvider Anthropic, StepBudgetMeter Meter, UsageCollector Usage, MemoryStore Store)
        Build(decimal capUsd, Func<ProviderRequest, Result<ProviderResponse>>? respond = null)
    {
        respond ??= _ => new ProviderResponse("{\"ok\":true}", 1_000, 100);
        var openAi = new FakeProvider(ProviderNames.OpenAI, respond);
        var anthropic = new FakeProvider(ProviderNames.Anthropic, respond);
        var routes = new RouteResolver(_options);
        var prices = new PriceCalculator(_options);
        var meter = new StepBudgetMeter(Money.FromUsd(capUsd));
        var usage = new UsageCollector();
        var store = new MemoryStore();
        var generator = new CachingTextGenerator(
            new BudgetingTextGenerator(new RoutingTextGenerator([openAi, anthropic], routes, prices), meter, new ConfiguredCallPricing(routes, prices), usage),
            store, usage, new FixedClock());
        return (generator, openAi, anthropic, meter, usage, store);
    }

    private static TextGenerationRequest Request(string key = "k1", int maxTokens = 1_000, string? avoid = null) =>
        new(key, "judge", "system", [new ChatMessage(ChatRole.User, "hello")], maxTokens, AvoidProvider: avoid);

    [Fact]
    public async Task Charges_the_actual_cost_and_records_usage()
    {
        var (generator, _, _, meter, usage, _) = Build(1m);
        var result = await generator.GenerateAsync(Request(), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(Money.FromUsd(0.002m), result.Value.Cost); // 1000 in at $1/M + 100 out at $10/M
        Assert.Equal(Money.FromUsd(0.002m), meter.Spent);
        Assert.Equal(Money.Zero, meter.Reserved);
        Assert.Single(usage.Records);
    }

    [Fact]
    public async Task A_repeated_call_key_is_served_from_the_store_for_free()
    {
        var (generator, openAi, _, meter, usage, _) = Build(1m);
        await generator.GenerateAsync(Request(), TestContext.Current.CancellationToken);
        var replay = await generator.GenerateAsync(Request(), TestContext.Current.CancellationToken);

        Assert.True(replay.Value.CacheHit);
        Assert.Equal(Money.Zero, replay.Value.Cost);
        Assert.Single(openAi.Calls);
        Assert.Equal(Money.FromUsd(0.002m), meter.Spent);
        Assert.True(usage.Records[^1].CacheHit);
    }

    [Fact]
    public async Task Refuses_a_call_whose_worst_case_cannot_fit()
    {
        var (generator, openAi, _, _, _, _) = Build(0.0005m);
        var result = await generator.GenerateAsync(Request(maxTokens: 10_000), TestContext.Current.CancellationToken);

        Assert.Equal(AiErrors.BudgetExceeded, result.Error);
        Assert.Empty(openAi.Calls);
    }

    [Fact]
    public async Task Shrinks_the_output_allowance_to_what_the_step_can_afford()
    {
        var (generator, openAi, _, meter, _, _) = Build(0.006m);
        var result = await generator.GenerateAsync(Request(maxTokens: 1_000), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var sent = Assert.Single(openAi.Calls).Request.MaxOutputTokens;
        Assert.InRange(sent, 256, 599);
        Assert.True(meter.Spent <= meter.Cap);
    }

    [Fact]
    public async Task Avoiding_the_routed_provider_uses_the_alternate_route()
    {
        var (generator, openAi, anthropic, _, _, _) = Build(1m);
        var result = await generator.GenerateAsync(Request(avoid: ProviderNames.OpenAI), TestContext.Current.CancellationToken);

        Assert.Equal(ProviderNames.Anthropic, result.Value.Provider);
        Assert.Empty(openAi.Calls);
        Assert.Single(anthropic.Calls);
    }

    [Fact]
    public async Task A_failed_call_is_charged_at_the_worst_case_and_not_stored()
    {
        var (generator, _, _, meter, _, store) = Build(1m, _ => AiErrors.Truncated);
        var result = await generator.GenerateAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(AiErrors.Truncated, result.Error);
        Assert.True(meter.Spent.IsPositive);
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task Parallel_calls_never_pass_the_cap()
    {
        var (generator, _, _, meter, _, _) = Build(0.05m);
        var calls = Enumerable.Range(0, 40).Select(i => generator.GenerateAsync(Request($"k{i}"), TestContext.Current.CancellationToken));
        var results = await Task.WhenAll(calls);

        Assert.Contains(results, r => r.IsFailure && r.Error == AiErrors.BudgetExceeded);
        Assert.True(meter.Spent <= meter.Cap);
    }

    [Fact]
    public void Validator_rejects_same_provider_for_cross_provider_pairs()
    {
        var options = new AiOptions
        {
            Routes =
            {
                ["extract"] = new RouteOptions { Provider = ProviderNames.Anthropic, Model = "m" },
                ["judge"] = new RouteOptions { Provider = ProviderNames.Anthropic, Model = "m" },
            },
            Prices = { ["m"] = new ModelPrice() },
            CrossProviderPairs = [["extract", "judge"]],
        };

        var result = new AiOptionsValidator().Validate(null, options);
        Assert.True(result.Failed);
    }
}
