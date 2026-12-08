using System.Text.Json;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.PackChecker;

// A traveler and an API host can use different time zones. Never infer the host's
// offset from a phone's wall-clock time.
public sealed class PackInstantConverter : JsonConverter<DateTimeOffset>
{
    internal static DateTimeOffset ReadInstant(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String && reader.TryGetDateTimeOffset(out var value))
        {
            var text = reader.GetString()!;
            if (text.EndsWith('Z') || (text.Length >= 6 && text[^6] is '+' or '-' && text[^3] == ':'))
                return value;
        }
        throw new JsonException("Use an ISO 8601 timestamp with Z or a UTC offset.");
    }
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        ReadInstant(ref reader);
    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

public sealed class OptionalPackInstantConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? null : PackInstantConverter.ReadInstant(ref reader);
    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(value.Value);
        else writer.WriteNullValue();
    }
}
