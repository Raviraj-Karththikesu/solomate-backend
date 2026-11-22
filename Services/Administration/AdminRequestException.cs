namespace Solo_Mate_backend.Services.Administration;

public enum AdminFailure { InvalidInput, Forbidden, Conflict }

public sealed class AdminRequestException(AdminFailure failure) : Exception
{
    public AdminFailure Failure { get; } = failure;
}
