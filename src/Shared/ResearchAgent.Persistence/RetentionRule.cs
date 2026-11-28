namespace ResearchAgent.Persistence;

/// <summary>
/// Rows of one table that may be deleted once they are older than <see cref="Age"/>. <see cref="Selection"/> is the
/// SQL <c>WHERE</c> condition, with <c>@Cutoff</c> standing for now minus the age.
/// </summary>
/// <example><c>new RetentionRule("outbox", "published_at IS NOT NULL AND published_at &lt; @Cutoff", TimeSpan.FromDays(7))</c></example>
public sealed record RetentionRule(string Table, string Selection, TimeSpan Age);
