namespace Solo_Mate_backend.Services.Administration;

public enum AdminFailure { InvalidInput, Forbidden, Conflict, Unavailable }

public sealed class AdminRequestException(AdminFailure failure) : Exception
{
    public AdminFailure Failure { get; } = failure;
}
