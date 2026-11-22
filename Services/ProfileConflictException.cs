namespace Solo_Mate_backend.Services;

public sealed class ProfileConflictException : Exception
{
    public ProfileConflictException(string message)
        : base(message)
    {
    }
}
