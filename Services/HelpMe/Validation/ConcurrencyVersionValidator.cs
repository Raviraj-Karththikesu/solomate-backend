namespace Solo_Mate_backend.Services.HelpMe.Validation;

public static class ConcurrencyVersionValidator
{
    // Proposed SQL Server rowversion contract.
    // Centralized compatibility approval is pending.

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length != 12)
        {
            return false;
        }

        Span<byte> buffer = stackalloc byte[8];

        if (!Convert.TryFromBase64String(
                value,
                buffer,
                out var bytesWritten))
        {
            return false;
        }

        if (bytesWritten != 8)
        {
            return false;
        }

        return string.Equals(
            Convert.ToBase64String(buffer),
            value,
            StringComparison.Ordinal);
    }

    public static bool Matches(
        string? expectedVersion,
        string? currentVersion)
    {
        return IsValid(expectedVersion) &&
               IsValid(currentVersion) &&
               string.Equals(
                   expectedVersion,
                   currentVersion,
                   StringComparison.Ordinal);
    }
}
