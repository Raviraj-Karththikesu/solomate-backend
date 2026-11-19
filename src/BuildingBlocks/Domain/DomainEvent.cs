namespace SoloMate.BuildingBlocks.Domain;

/// <summary>Provides the timestamp shared by all domain events.</summary>
public abstract record DomainEvent : IDomainEvent
{
    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
}
