namespace ResearchAgent.SharedKernel;

/// <summary>
/// The expected failures a module can return. Each code starts with <see cref="Prefix"/> and a dot.
/// Hosts register their catalogs and validate them all at startup.
/// </summary>
public interface IErrorCatalog
{
    string Prefix { get; }

    IReadOnlyCollection<AppError> Errors { get; }
}
