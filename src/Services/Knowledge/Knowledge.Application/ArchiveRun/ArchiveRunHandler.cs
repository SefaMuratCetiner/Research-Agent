using Knowledge.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.ArchiveRun;

/// <summary>
/// Archives a finished run: its report (when it has one) and every verified finding. Findings never go stale, so
/// they stay available for reuse by later runs, whatever the run's own outcome was.
/// </summary>
public sealed class ArchiveRunHandler(IKnowledgeStore store, IClock clock) : ICommandHandler<ArchiveRunCommand>
{
    public async Task<Result> Handle(ArchiveRunCommand request, CancellationToken cancellationToken)
    {
        var run = request.Run;
        var report = run.Report is { } r
            ? new ArchivedReport(run.RunId, run.Question, run.Status, r.Title, r.Summary, r, run.SpentUsd, run.CompletedAt)
            : null;
        await store.ArchiveAsync(run.RunId, report, run.VerifiedFindings, clock.UtcNow, cancellationToken);
        return Result.Success();
    }
}
