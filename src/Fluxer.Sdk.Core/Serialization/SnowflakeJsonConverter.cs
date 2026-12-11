using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fluxer.Sdk.Serialization;

/// <summary>Reads a <see cref="Snowflake"/> from a JSON string or number and writes it as a JSON string.</summary>
public sealed class SnowflakeJsonConverter : JsonConverter<Snowflake>
{
    // Longest ulong is 20 digits.
    private const int MaxDigits = 20;

    /// <inheritdoc/>
    public override Snowflake Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => ReadString(ref reader),
            JsonTokenType.Number when reader.TryGetUInt64(out var value) => new Snowflake(value),
            _ => throw new JsonException("Expected a snowflake as a JSON string or unsigned integer."),
        };

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Snowflake value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Span<byte> buffer = stackalloc byte[MaxDigits];
        value.Value.TryFormat(buffer, out var written, default, CultureInfo.InvariantCulture);
        writer.WriteStringValue(buffer[..written]);
    }

    /// <inheritdoc/>
    public override Snowflake ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadString(ref reader);

    /// <inheritdoc/>
    public override void WriteAsPropertyName(Utf8JsonWriter writer, Snowflake value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Span<byte> buffer = stackalloc byte[MaxDigits];
        value.Value.TryFormat(buffer, out var written, default, CultureInfo.InvariantCulture);
        writer.WritePropertyName(buffer[..written]);
    }

    private static Snowflake ReadString(ref Utf8JsonReader reader)
    {
        // ValueSpan is empty for multi-segment input, so only the contiguous, unescaped case is parsed in place.
        var parsed = reader.HasValueSequence || reader.ValueIsEscaped
            ? Snowflake.TryParse(reader.GetString(), out var decoded) ? decoded : (Snowflake?)null
            : ulong.TryParse(reader.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? new Snowflake(value) : null;

        return parsed ?? throw new JsonException("The JSON string is not a valid snowflake.");
    }
}
