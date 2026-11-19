namespace SoloMate.BuildingBlocks.Domain;

/// <summary>Represents an event raised by the domain model.</summary>
public interface IDomainEvent
{
    DateTime OccurredOnUtc { get; }
}
