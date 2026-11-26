namespace ResearchAgent.SharedKernel;

public interface IDomainEvent;

public abstract class Entity<TId>
    where TId : notnull
{
    protected Entity(TId id) => Id = id;

    public TId Id { get; }
}

/// <summary>A consistency boundary. Queues domain events and carries a version for optimistic concurrency.</summary>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id, int version) : base(id) => Version = version;

    /// <summary>The version loaded from storage. The repository saves only if storage still holds this version.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>Called by the repository after a successful save.</summary>
    public void MarkSaved() => Version++;
}
