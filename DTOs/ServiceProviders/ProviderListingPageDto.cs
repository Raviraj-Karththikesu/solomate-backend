namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderListingPageDto
{
    public IReadOnlyList<ProviderListingDto> Items { get; init; }
        = Array.Empty<ProviderListingDto>();

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }
}
