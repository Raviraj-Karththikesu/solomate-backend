using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public enum ProfileWriteStatus
{
    Updated,
    NotFound,
    Conflict,
    Created
}

public sealed record ProfileWriteResult(
    ProfileWriteStatus Status,
    ProfileResponse? Profile);
