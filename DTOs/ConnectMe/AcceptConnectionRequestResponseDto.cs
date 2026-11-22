using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class AcceptConnectionRequestResponseDto
{
    public required ConnectionRequestResponseDto Request
    {
        get;
        init;
    }

    public Guid ConnectionId { get; init; }
}