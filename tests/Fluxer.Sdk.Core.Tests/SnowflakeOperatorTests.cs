namespace Fluxer.Sdk;

public sealed class SnowflakeOperatorTests
{
    [Fact]
    public void Implicit_conversions_round_trip_the_raw_value()
    {
        Snowflake id = 42UL;
        ulong raw = id;

        id.Value.ShouldBe(42UL);
        raw.ShouldBe(42UL);
    }

    [Fact]
    public void Comparison_operators_order_by_value()
    {
        var low = new Snowflake(1);
        var high = new Snowflake(2);

        (low < high).ShouldBeTrue();
        (low <= high).ShouldBeTrue();
        (low <= new Snowflake(1)).ShouldBeTrue();
        (high > low).ShouldBeTrue();
        (high >= low).ShouldBeTrue();
        (high >= new Snowflake(2)).ShouldBeTrue();
        (high < low).ShouldBeFalse();
        (low > high).ShouldBeFalse();
    }

    [Fact]
    public void CompareTo_orders_by_value()
    {
        new Snowflake(1).CompareTo(new Snowflake(2)).ShouldBeLessThan(0);
        new Snowflake(2).CompareTo(new Snowflake(2)).ShouldBe(0);
        new Snowflake(3).CompareTo(new Snowflake(2)).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Generic_parsing_interfaces_parse_decimal_digits()
    {
        Parse<Snowflake>("123").Value.ShouldBe(123UL);
        TryParse<Snowflake>("123", out var parsed).ShouldBeTrue();
        parsed.Value.ShouldBe(123UL);
        TryParse<Snowflake>("abc", out _).ShouldBeFalse();
        ParseSpan<Snowflake>("456".AsSpan()).Value.ShouldBe(456UL);
        TryParseSpan<Snowflake>("456".AsSpan(), out var spanParsed).ShouldBeTrue();
        spanParsed.Value.ShouldBe(456UL);
    }

    private static T Parse<T>(string s)
        where T : IParsable<T> => T.Parse(s, null);

    private static bool TryParse<T>(string s, out T result)
        where T : IParsable<T> => T.TryParse(s, null, out result!);

    private static T ParseSpan<T>(ReadOnlySpan<char> s)
        where T : ISpanParsable<T> => T.Parse(s, null);

    private static bool TryParseSpan<T>(ReadOnlySpan<char> s, out T result)
        where T : ISpanParsable<T> => T.TryParse(s, null, out result!);
}
