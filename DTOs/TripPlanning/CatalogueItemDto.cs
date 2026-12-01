namespace Solo_Mate_backend.DTOs.TripPlanning;

/// <summary>An active catalogue entry (a district or a travel interest).</summary>
public sealed class CatalogueItemDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;
}
