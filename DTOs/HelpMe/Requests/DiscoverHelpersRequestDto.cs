namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record DiscoverHelpersRequestDto
{
    public required Guid RequestId { get; init; }
}
