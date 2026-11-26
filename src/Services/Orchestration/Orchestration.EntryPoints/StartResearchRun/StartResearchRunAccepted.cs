namespace Orchestration.EntryPoints.StartResearchRun;

public sealed record StartResearchRunAccepted(Guid RunId, string Status, string Events, string Report);
