using ResearchAgent.Contracts.Runs;

namespace AgentExecution.Application.Roles;

/// <summary>Builds citation lists from finding data, never from model text, so every citation points at a real snapshot span.</summary>
public static class ReportBuilder
{
    public static ReportV1 WithCitations(string title, string summary, IReadOnlyList<ReportSectionV1> sections, IReadOnlyDictionary<Guid, FindingV1> findings)
    {
        var cited = sections.SelectMany(s => s.Sentences).SelectMany(s => s.FindingIds).Distinct()
            .Where(findings.ContainsKey)
            .Select(id => findings[id])
            .Select(f => new CitationV1(f.FindingId, f.Url, f.Title, f.RetrievedAt, f.ContentHash, f.Quote, f.SnapshotId, f.StartOffset, f.EndOffset))
            .ToList();
        return new ReportV1(title, summary, sections, cited);
    }
}
