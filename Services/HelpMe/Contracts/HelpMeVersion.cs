using System.Buffers.Binary;

namespace Solo_Mate_backend.Services.HelpMe.Contracts;

/// <summary>
/// Converts persistence concurrency tokens to the approved 12-character
/// HelpMe version format accepted by ConcurrencyVersionValidator.
/// </summary>
public static class HelpMeVersion
{
    /// <summary>Version reported for a row that does not exist yet.</summary>
    public static readonly string Initial = Convert.ToBase64String(new byte[8]);

    public static string FromRowVersion(byte[] rowVersion)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        if (rowVersion.Length != 8)
            throw new InvalidOperationException("Unexpected row version length.");
        return Convert.ToBase64String(rowVersion);
    }

    public static bool TryToRowVersion(string? version, out byte[] rowVersion)
    {
        rowVersion = Array.Empty<byte>();
        if (!Validation.ConcurrencyVersionValidator.IsValid(version)) return false;
        rowVersion = Convert.FromBase64String(version!);
        return true;
    }

    /// <summary>UserPreference uses UpdatedAtUtc as its concurrency token.</summary>
    public static string FromTimestamp(DateTimeOffset value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(buffer, value.UtcTicks);
        return Convert.ToBase64String(buffer);
    }

    public static bool TryToTimestamp(string? version, out DateTimeOffset value)
    {
        value = default;
        if (!TryToRowVersion(version, out var bytes)) return false;
        var ticks = BinaryPrimitives.ReadInt64BigEndian(bytes);
        if (ticks <= 0 || ticks > DateTimeOffset.MaxValue.UtcTicks) return false;
        value = new DateTimeOffset(ticks, TimeSpan.Zero);
        return true;
    }
}
