using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fluxer.Sdk.Serialization;

public sealed class SnowflakeJsonConverterTests
{
    [Theory]
    [InlineData("\"1529905932924878848\"")]
    [InlineData("1529905932924878848")]
    public void Read_accepts_string_and_number(string json) =>
        JsonSerializer.Deserialize(json, TestJsonContext.Default.Snowflake)
            .ShouldBe(new Snowflake(1529905932924878848));

    [Fact]
    public void Read_accepts_escaped_digit_string() =>
        JsonSerializer.Deserialize("\"\\u0034\\u0032\"", TestJsonContext.Default.Snowflake)
            .ShouldBe(new Snowflake(42));

    [Fact]
    public void Read_accepts_max_value() =>
        JsonSerializer.Deserialize("\"18446744073709551615\"", TestJsonContext.Default.Snowflake)
            .ShouldBe(new Snowflake(ulong.MaxValue));

    [Fact]
    public void Write_emits_string() =>
        JsonSerializer.Serialize(new Snowflake(42), TestJsonContext.Default.Snowflake).ShouldBe("\"42\"");

    [Fact]
    public void Dictionary_key_round_trips()
    {
        var json = JsonSerializer.Serialize(
            new Dictionary<Snowflake, int> { [new Snowflake(42)] = 1 },
            TestJsonContext.Default.DictionarySnowflakeInt32);
        json.ShouldBe("{\"42\":1}");

        var back = JsonSerializer.Deserialize(json, TestJsonContext.Default.DictionarySnowflakeInt32);
        back.ShouldNotBeNull();
        back[new Snowflake(42)].ShouldBe(1);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"\"")]
    [InlineData("\" 1\"")]
    [InlineData("\"+1\"")]
    [InlineData("\"1.5\"")]
    [InlineData("\"abc\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("18446744073709551616")]
    [InlineData("\"18446744073709551616\"")]
    public void Read_rejects_invalid_input(string json) =>
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize(json, TestJsonContext.Default.Snowflake));

    [Fact]
    public void Dictionary_key_rejects_invalid() =>
        Should.Throw<JsonException>(
            () => JsonSerializer.Deserialize("{\"x\":1}", TestJsonContext.Default.DictionarySnowflakeInt32));

    [Fact]
    public void Read_accepts_string_split_across_segments()
    {
        var reader = SplitReader("\"15299", "05932924878848\"");

        JsonSerializer.Deserialize(ref reader, TestJsonContext.Default.Snowflake)
            .ShouldBe(new Snowflake(1529905932924878848));
    }

    [Fact]
    public void Read_rejects_invalid_string_split_across_segments()
    {
        Should.Throw<JsonException>(() =>
        {
            var reader = SplitReader("\"15x", "99\"");
            JsonSerializer.Deserialize(ref reader, TestJsonContext.Default.Snowflake);
        });
    }

    [Fact]
    public void Read_rejects_overlong_string_split_across_segments()
    {
        Should.Throw<JsonException>(() =>
        {
            var reader = SplitReader("\"1234567890123", "45678901234567890\"");
            JsonSerializer.Deserialize(ref reader, TestJsonContext.Default.Snowflake);
        });
    }

    [Fact]
    public void Dictionary_key_accepts_name_split_across_segments()
    {
        var reader = SplitReader("{\"15299", "05932924878848\":1}");

        var result = JsonSerializer.Deserialize(ref reader, TestJsonContext.Default.DictionarySnowflakeInt32);

        result.ShouldNotBeNull();
        result[new Snowflake(1529905932924878848)].ShouldBe(1);
    }

    private static Utf8JsonReader SplitReader(string first, string second)
    {
        var head = new Segment(Encoding.UTF8.GetBytes(first));
        var tail = head.Append(Encoding.UTF8.GetBytes(second));
        return new Utf8JsonReader(new ReadOnlySequence<byte>(head, 0, tail, tail.Memory.Length));
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(byte[] data) => Memory = data;

        public Segment Append(byte[] data)
        {
            var next = new Segment(data) { RunningIndex = RunningIndex + Memory.Length };
            Next = next;
            return next;
        }
    }
}

[JsonSerializable(typeof(Snowflake))]
[JsonSerializable(typeof(Dictionary<Snowflake, int>))]
internal sealed partial class TestJsonContext : JsonSerializerContext;
