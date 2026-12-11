using System.Globalization;
using System.Text;

namespace Fluxer.Sdk;

public sealed class SnowflakeTests
{
    [Fact]
    public void CreatedAt_decodes_timestamp_bits() =>
        new Snowflake(1529905932924878848).CreatedAt
            .ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1_420_070_400_000 + (long)(1529905932924878848UL >> 22)));

    [Fact]
    public void Epoch_is_2015_01_01_utc() =>
        Snowflake.Epoch.ShouldBe(new DateTimeOffset(2015, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void FromTimestamp_round_trips_to_millisecond()
    {
        var t = DateTimeOffset.Parse("2026-11-13T16:04:25.918Z", CultureInfo.InvariantCulture);
        Snowflake.FromTimestamp(t).CreatedAt.ShouldBe(t);
    }

    [Fact]
    public void FromTimestamp_clears_low_22_bits() =>
        (Snowflake.FromTimestamp(DateTimeOffset.Parse("2026-11-13T16:04:25.918Z", CultureInfo.InvariantCulture)).Value & 0x3FFFFFUL)
            .ShouldBe(0UL);

    [Fact]
    public void FromTimestamp_truncates_sub_millisecond()
    {
        var t = DateTimeOffset.Parse("2026-11-13T16:04:25.918Z", CultureInfo.InvariantCulture);
        Snowflake.FromTimestamp(t.AddTicks(9_999)).ShouldBe(Snowflake.FromTimestamp(t));
    }

    [Fact]
    public void FromTimestamp_before_epoch_throws() =>
        Should.Throw<ArgumentOutOfRangeException>(
            () => Snowflake.FromTimestamp(new DateTimeOffset(2014, 12, 31, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void FromTimestamp_beyond_42_bit_range_throws() =>
        Should.Throw<ArgumentOutOfRangeException>(
            () => Snowflake.FromTimestamp(new DateTimeOffset(2200, 1, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void ToString_is_invariant_digits()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            new Snowflake(1234567890123).ToString().ShouldBe("1234567890123");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("0", 0UL)]
    [InlineData("18446744073709551615", ulong.MaxValue)]
    public void Parse_accepts_valid(string s, ulong v) => Snowflake.Parse(s).Value.ShouldBe(v);

    [Theory]
    [InlineData("abc")]
    [InlineData("18446744073709551616")]
    public void Parse_throws_FormatException_for_invalid(string s) =>
        Should.Throw<FormatException>(() => Snowflake.Parse(s));

    [Fact]
    public void Parse_null_throws() => Should.Throw<ArgumentNullException>(() => Snowflake.Parse(null!));

    [Theory]
    [InlineData("")]
    [InlineData(" 1")]
    [InlineData("-1")]
    [InlineData("1.0")]
    [InlineData("18446744073709551616")]
    [InlineData("abc")]
    public void TryParse_rejects_invalid(string s) => Snowflake.TryParse(s, out _).ShouldBeFalse();

    [Fact]
    public void TryParse_null_returns_false() => Snowflake.TryParse((string?)null, out _).ShouldBeFalse();

    [Fact]
    public void TryParse_span_accepts_valid()
    {
        Snowflake.TryParse("42".AsSpan(), out var id).ShouldBeTrue();
        id.Value.ShouldBe(42UL);
    }

    [Fact]
    public void Comparison_orders_by_value() => (new Snowflake(1) < new Snowflake(2)).ShouldBeTrue();

    [Fact]
    public void TryFormat_utf8_writes_digits()
    {
        Span<byte> b = stackalloc byte[32];
        ((IUtf8SpanFormattable)new Snowflake(42)).TryFormat(b, out var n, default, null).ShouldBeTrue();
        Encoding.UTF8.GetString(b[..n]).ShouldBe("42");
    }

    [Fact]
    public void TryFormat_chars_writes_digits()
    {
        Span<char> b = stackalloc char[32];
        ((ISpanFormattable)new Snowflake(42)).TryFormat(b, out var n, "D", null).ShouldBeTrue();
        b[..n].ToString().ShouldBe("42");
    }

    [Fact]
    public void TryFormat_returns_false_for_small_buffer()
    {
        Span<char> b = stackalloc char[1];
        ((ISpanFormattable)new Snowflake(42)).TryFormat(b, out _, default, null).ShouldBeFalse();
    }

    [Fact]
    public void Unsupported_format_throws()
    {
        Span<char> b = stackalloc char[32];
        var id = new Snowflake(42);
        Should.Throw<FormatException>(() => ((IFormattable)id).ToString("X", null));
        try
        {
            ((ISpanFormattable)id).TryFormat(b, out _, "X", null);
            Assert.Fail("Expected FormatException.");
        }
        catch (FormatException)
        {
        }
    }

    [Fact]
    public void Formattable_accepts_general_format() => ((IFormattable)new Snowflake(42)).ToString("G", null).ShouldBe("42");
}
