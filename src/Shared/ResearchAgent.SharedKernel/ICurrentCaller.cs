namespace ResearchAgent.SharedKernel;

/// <summary>Who is calling. One user today; the port leaves room for ownership checks later.</summary>
public interface ICurrentCaller
{
    string CallerId { get; }
}
