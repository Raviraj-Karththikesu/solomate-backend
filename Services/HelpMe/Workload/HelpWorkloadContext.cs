using Solo_Mate_backend.Services.HelpMe.Authorization;

namespace Solo_Mate_backend.Services.HelpMe.Workload;

/// <summary>
/// Trusted server-side workload information.
///
/// Counts must originate from authorized repository
/// queries, not client-provided request data.
///
/// This is not an EF Core entity or client DTO.
/// </summary>
public sealed record HelpWorkloadContext
{
    public required HelpActorContext Actor { get; init; }

    public required Guid WorkloadOwnerUserId { get; init; }

    public required int ActiveRequestCount { get; init; }

    public required int ActiveAssignmentCount { get; init; }
}
