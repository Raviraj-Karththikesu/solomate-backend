using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Repositories;

public enum TripWriteOutcome
{
    Success,
    NotFound,
    ConcurrencyConflict,
    InvalidState
}

public sealed record TripWriteResult(
    TripWriteOutcome Outcome,
    Guid? TripId = null,
    byte[]? RowVersion = null)
{
    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();
}

public interface ITripWriteRepository
{
    // Create a complete trip atomically.
    // Owner and schedule must be resolved by the server.
    Task<TripWriteResult> CreateAsync(
        Guid travelerUserId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        CancellationToken cancellationToken = default);

    // Update an existing owned trip atomically.
    // Validate ExpectedVersion before any changes.
    Task<TripWriteResult> UpdateAsync(
        Guid travelerUserId,
        Guid tripId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        CancellationToken cancellationToken = default);
}
