namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IGoogleTokenValidator
{
    Task<GoogleIdentityResult?> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default);
}

public sealed class GoogleIdentityResult
{
    public string ProviderSubject { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? FullName { get; init; }

    public bool IsEmailVerified { get; init; }
}
