namespace ResearchAgent.Persistence;

/// <summary>Set by the message consumer so the inbox row is written in the same transaction as the handler's work.</summary>
public interface IInboxRecorder
{
    void RecordProcessed(Guid messageId, string consumer);
}
