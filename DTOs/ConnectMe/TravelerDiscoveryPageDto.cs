using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerDiscoveryPageDto
{
    public IReadOnlyList<TravelerDiscoveryDto> Travelers
    { get; init; } = new List<TravelerDiscoveryDto>();

    public string? NextCursor { get; init; }

    public bool HasMore { get; init; }
}