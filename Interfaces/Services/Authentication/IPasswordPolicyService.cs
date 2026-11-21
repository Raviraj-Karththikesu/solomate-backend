namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IPasswordPolicyService
{
    Task<PasswordPolicyResult> ValidateAsync(
        string password,
        CancellationToken cancellationToken = default);
}

public sealed class PasswordPolicyResult
{
    public bool IsValid { get; init; }

    public IReadOnlyList<string> Errors { get; init; }
        = Array.Empty<string>();
}
