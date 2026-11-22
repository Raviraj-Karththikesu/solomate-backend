namespace Solo_Mate_backend.Services.HelpMe.Validation;

public static class IdempotencyKeyValidator
{
    public static bool IsValid(
        string? value,
        int maximumLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumLength);

        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > maximumLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            var valid =
                character is >= 'a' and <= 'z' ||
                character is >= 'A' and <= 'Z' ||
                character is >= '0' and <= '9' ||
                character is '-' or '_' or '.';

            if (!valid)
            {
                return false;
            }
        }

        return true;
    }
}
