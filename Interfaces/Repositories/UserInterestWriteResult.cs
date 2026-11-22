using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public enum UserInterestWriteStatus
{
    Updated,
    IneligibleTraveler,
    InvalidInterestSelection
}

public sealed record UserInterestWriteResult(
    UserInterestWriteStatus Status,
    IReadOnlyList<TravelInterestResponse>? Interests);
