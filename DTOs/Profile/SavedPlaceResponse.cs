namespace Solo_Mate_backend.DTOs.Profile;

public sealed class SavedPlaceResponse
{
    public Guid AttractionId { get; init; }

    public Guid DistrictId { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; }
}
