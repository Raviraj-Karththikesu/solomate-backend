
namespace Solo_Mate_backend.Services.Administration.Policies;

public static class ReportConcurrencyPolicy
{
    public const int RequiredVersionLength = 8;

    public static bool IsValidVersion(byte[]? version)
    {
        return version is not null &&
               version.Length == RequiredVersionLength;
    }

    public static bool VersionsMatch(
        byte[]? currentVersion,
        byte[]? expectedVersion)
    {
        if (!IsValidVersion(currentVersion) ||
            !IsValidVersion(expectedVersion))
        {
            return false;
        }

        return currentVersion!
            .AsSpan()
            .SequenceEqual(expectedVersion!);
    }
}
