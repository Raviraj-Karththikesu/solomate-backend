using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class PreferenceVersionValidator
{
    public static byte[]? ParseExpectedVersion(
        string? expectedVersion)
    {
        // The only initialization representation
        // is an omitted or explicit null version.
        if (expectedVersion is null)
            return null;

        // Eight bytes produce exactly twelve Base64
        // characters, including the final padding.
        if (expectedVersion.Length != 12)
        {
            throw new ValidationException(
                "ExpectedVersion must be canonical Base64 for eight bytes.");
        }

        Span<byte> buffer = stackalloc byte[8];

        if (!Convert.TryFromBase64String(
                expectedVersion,
                buffer,
                out int written) ||
            written != 8)
        {
            throw new ValidationException(
                "ExpectedVersion must be canonical Base64 for eight bytes.");
        }

        byte[] decoded = buffer.ToArray();

        if (!string.Equals(
                Convert.ToBase64String(decoded),
                expectedVersion,
                StringComparison.Ordinal))
        {
            throw new ValidationException(
                "ExpectedVersion is not canonical Base64.");
        }

        return decoded;
    }

    public static void ValidateCurrentVersion(
        bool preferenceExists,
        byte[]? currentVersion,
        byte[]? expectedVersion)
    {
        if (expectedVersion is not null &&
            expectedVersion.Length != 8)
        {
            throw new ValidationException(
                "ExpectedVersion must contain exactly eight bytes.");
        }

        if (!preferenceExists)
        {
            if (currentVersion is not null)
            {
                throw new InvalidOperationException(
                    "Preference existence metadata is inconsistent.");
            }

            if (expectedVersion is not null)
            {
                throw new DbUpdateConcurrencyException(
                    "Conversation preference does not exist.");
            }

            return;
        }

        if (currentVersion is null ||
            currentVersion.Length != 8)
        {
            throw new InvalidOperationException(
                "Stored preference version is invalid.");
        }

        if (expectedVersion is null)
        {
            throw new DbUpdateConcurrencyException(
                "Conversation preference already exists.");
        }

        if (!currentVersion.AsSpan()
            .SequenceEqual(expectedVersion))
        {
            throw new DbUpdateConcurrencyException(
                "Conversation preference version has changed.");
        }
    }
}
