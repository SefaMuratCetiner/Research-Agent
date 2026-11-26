namespace Provenance.Application.Shared;

/// <summary>Who caused a ledger entry, from which trace and conversation, and how it ended.</summary>
/// <param name="TraceId">The W3C trace id the message was handled in.</param>
/// <param name="CorrelationId">The business correlation id the message travelled with.</param>
/// <param name="Actor">The caller who caused it, or <c>system</c>.</param>
/// <param name="Outcome">A short word such as <c>completed</c> or <c>failed:agent.no_sources</c>.</param>
public sealed record LedgerAudit(string? TraceId, Guid? CorrelationId, string? Actor, string Outcome);
