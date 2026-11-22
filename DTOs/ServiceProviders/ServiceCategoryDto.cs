namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ServiceCategoryDto
{
    public Guid CategoryId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Slug { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}
