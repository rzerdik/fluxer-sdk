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
    public void FromTimestamp_round_trips_to_millisecond()
    {
        var t = DateTimeOffset.Parse("2026-11-13T16:04:25.918Z", CultureInfo.InvariantCulture);
        Snowflake.FromTimestamp(t).CreatedAt.ShouldBe(t);
    }

    [Fact]
    public void FromTimestamp_before_epoch_throws() =>
        Should.Throw<ArgumentOutOfRangeException>(
            () => Snowflake.FromTimestamp(new DateTimeOffset(2014, 12, 31, 0, 0, 0, TimeSpan.Zero)));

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
    public void Parse_accepts_valid(string s, ulong v) => Snowflake.Parse(s, CultureInfo.InvariantCulture).Value.ShouldBe(v);

    [Fact]
    public void Parse_without_provider_is_culture_invariant()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
#pragma warning disable CA1305 // The provider-less overload is the one under test.
            Snowflake.Parse("1234567890123").Value.ShouldBe(1234567890123UL);
#pragma warning restore CA1305
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" 1")]
    [InlineData("-1")]
    [InlineData("1.0")]
    [InlineData("18446744073709551616")]
    [InlineData("abc")]
    public void TryParse_rejects_invalid(string s) => Snowflake.TryParse(s, null, out _).ShouldBeFalse();

    [Fact]
    public void Comparison_orders_by_value() => (new Snowflake(1) < new Snowflake(2)).ShouldBeTrue();

    [Fact]
    public void TryFormat_utf8_writes_digits()
    {
        Span<byte> b = stackalloc byte[32];
        new Snowflake(42).TryFormat(b, out var n, default, null).ShouldBeTrue();
        Encoding.UTF8.GetString(b[..n]).ShouldBe("42");
    }
}
