using System;

namespace Solo_Mate_backend.Services.ConnectMe.Mapping;

/// <summary>
/// Maps centralized DateTimeOffset persistence values
/// to UTC DateTime response values.
/// </summary>
public static class ConnectMeUtcMapper
{
    public static DateTime ToUtcDateTime(
        DateTimeOffset value)
    {
        return value.UtcDateTime;
    }

    public static DateTime? ToUtcDateTime(
        DateTimeOffset? value)
    {
        return value.HasValue
            ? value.Value.UtcDateTime
            : null;
    }
}
