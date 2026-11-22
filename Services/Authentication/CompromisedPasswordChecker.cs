using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class CompromisedPasswordChecker
    : ICompromisedPasswordChecker
{
    public Task<CompromisedPasswordStatus> CheckAsync(
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        // Production data source requires centralized approval.
        // Never report an unchecked password as safe.

        return Task.FromResult(
            CompromisedPasswordStatus.Unavailable);
    }
}
