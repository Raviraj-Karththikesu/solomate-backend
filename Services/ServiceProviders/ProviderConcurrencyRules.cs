namespace Solo_Mate_backend.Services.ServiceProviders;
/// <summary>
/// Defines the provider module's eight-byte rowversion contract.
/// Database operations must still enforce atomic concurrency checks.
/// </summary>
public static class ProviderConcurrencyRules
{
    public const int RowVersionLength = 8;
    public static byte[] DecodeExpectedVersion(
        string? expectedVersion)
    {
        Span<byte> decoded =
            stackalloc byte[RowVersionLength];
        if (string.IsNullOrWhiteSpace(expectedVersion) ||
            expectedVersion.Length != 12 ||
            !Convert.TryFromBase64String(
                expectedVersion,
                decoded,
                out var written) ||
            written != RowVersionLength ||
            !string.Equals(
                Convert.ToBase64String(decoded),
                expectedVersion,
                StringComparison.Ordinal))
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "ExpectedVersion must be canonical Base64 encoding of eight bytes.");
        }
        return decoded.ToArray();
    }
    public static byte[] RequireMatch(
        string? expectedVersion,
        byte[]? persistedVersion)
    {
        var expected =
            DecodeExpectedVersion(expectedVersion);
        RequireValidPersistedVersion(
            persistedVersion);
        if (!expected.AsSpan().SequenceEqual(
                persistedVersion!))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The record has changed. Reload the latest version and retry.");
        }
        // A separate array is returned for subsequent
        // EF Core OriginalValue configuration.
        return expected;
    }
    public static string EncodePersistedVersion(
        byte[]? persistedVersion)
    {
        RequireValidPersistedVersion(
            persistedVersion);
        return Convert.ToBase64String(
            persistedVersion!);
    }
    private static void RequireValidPersistedVersion(
        byte[]? persistedVersion)
    {
        if (persistedVersion is null ||
            persistedVersion.Length != RowVersionLength)
        {
            // Invalid persisted data is not a client error.
            throw new InvalidOperationException(
                "Invalid persisted provider rowversion.");
        }
    }
}
