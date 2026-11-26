using ResearchAgent.SharedKernel;

namespace Orchestration.Domain;

public sealed record FindingVerification(bool QuoteMatched, Support Support, string JudgeProvider);

/// <summary>A claim with an exact quote located in a stored snapshot. Citable only once verified as supported.</summary>
public sealed class Finding : Entity<Guid>
{
    public Finding(Guid id, Guid? stepId, string claim, string quote, Guid snapshotId, int startOffset, int endOffset,
        string url, string title, DateTimeOffset retrievedAt, string contentHash, string extractedByProvider,
        FindingVerification? verification = null)
        : base(id)
    {
        StepId = stepId;
        Claim = claim;
        Quote = quote;
        SnapshotId = snapshotId;
        StartOffset = startOffset;
        EndOffset = endOffset;
        Url = url;
        Title = title;
        RetrievedAt = retrievedAt;
        ContentHash = contentHash;
        ExtractedByProvider = extractedByProvider;
        Verification = verification;
    }

    public Guid? StepId { get; }
    public string Claim { get; }
    public string Quote { get; }
    public Guid SnapshotId { get; }
    public int StartOffset { get; private set; }
    public int EndOffset { get; private set; }
    public string Url { get; }
    public string Title { get; }
    public DateTimeOffset RetrievedAt { get; }
    public string ContentHash { get; }
    public string ExtractedByProvider { get; }
    public FindingVerification? Verification { get; private set; }

    /// <summary>Only a matched quote that the judge rated as supporting the claim may be cited.</summary>
    public bool IsCitable => Verification is { QuoteMatched: true, Support: Support.Supported };

    internal void Verify(FindingVerification verification) => Verification = verification;
}

public sealed record SubQuestion(string Text, IReadOnlyList<string> Queries);
