using SoloMate.BuildingBlocks.Application;
using SoloMate.BuildingBlocks.Domain;
using Xunit;

namespace SoloMate.UnitTests;

public sealed class SharedKernelTests
{
    [Fact]
    public void Entities_WithSameTypeAndId_AreEqual()
    {
        var first = new TestEntity(42);
        var second = new TestEntity(42);

        Assert.Equal(first, second);
        Assert.True(first == second);
    }

    [Fact]
    public void FailedResult_DoesNotExposeValue()
    {
        Result<string> result = Result.Failure<string>(new Error("test.failure", "Expected failure"));

        Assert.True(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void AggregateRoot_CollectsAndClearsDomainEvents()
    {
        var aggregate = new TestAggregate(Guid.NewGuid());

        aggregate.RecordEvent();
        Assert.Single(aggregate.DomainEvents);

        aggregate.ClearDomainEvents();
        Assert.Empty(aggregate.DomainEvents);
    }

    private sealed class TestEntity(int id) : Entity<int>(id);

    private sealed class TestAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void RecordEvent() => RaiseDomainEvent(new TestEvent());
    }

    private sealed record TestEvent : DomainEvent;
}
