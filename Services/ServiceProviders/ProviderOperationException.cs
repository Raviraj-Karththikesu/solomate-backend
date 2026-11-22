namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Module-level failure categories.
/// Centralized HTTP mapping requires separate approval.
/// </summary>
public enum ProviderOperationError
{
    Unauthenticated,
    Forbidden,
    NotFound,
    InvalidInput,
    Conflict,
    PolicyPending
}

public sealed class ProviderOperationException : Exception
{
    public ProviderOperationError Error { get; }

    public ProviderOperationException(
        ProviderOperationError error,
        string message)
        : base(message)
    {
        Error = error;
    }
}
