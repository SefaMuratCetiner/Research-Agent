namespace ResearchAgent.SharedKernel;

/// <summary>Creates identifiers. Production uses time-ordered UUID v7.</summary>
public interface IIdGenerator
{
    Guid NewId();
}
