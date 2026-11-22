namespace Solo_Mate_backend.Services.HelpMe.Authorization;

/// <summary>
/// Trusted backend actor information.
/// Must never be populated directly from client input.
/// </summary>
public sealed record HelpActorContext
{
    public required Guid UserId { get; init; }

    public required bool IsAuthenticated { get; init; }

    public required bool IsTraveler { get; init; }

    public required bool IsAccountActive { get; init; }

    public required bool IsRestricted { get; init; }
}
