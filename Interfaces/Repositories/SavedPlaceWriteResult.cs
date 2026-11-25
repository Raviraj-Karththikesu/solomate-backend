using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public enum SavedPlaceWriteStatus
{
    Saved,
    AlreadySaved,
    Removed,
    NotFound,
    IneligibleTraveler,
    IneligibleAttraction
}

public sealed record SavedPlaceWriteResult(
    SavedPlaceWriteStatus Status,
    SavedPlaceResponse? Place = null);
