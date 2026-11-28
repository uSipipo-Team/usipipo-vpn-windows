using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class TrafficTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rate_between_two_samples_is_bytes_per_second()
    {
        var a = new TrafficSample(1_000, 500, T0);
        var b = new TrafficSample(3_000, 900, T0.AddSeconds(2));

        var rate = TrafficSample.RateBetween(a, b);

        Assert.Equal(1_000, rate.RxPerSecond);
        Assert.Equal(200, rate.TxPerSecond);
    }

    [Fact]
    public void Rate_is_zero_when_no_time_elapsed()
    {
        var a = new TrafficSample(1_000, 500, T0);

        var rate = TrafficSample.RateBetween(a, a);

        Assert.Equal(0, rate.RxPerSecond);
        Assert.Equal(0, rate.TxPerSecond);
    }

    [Fact]
    public void Rate_is_zero_when_counters_reset()
    {
        // Al reconectar el adaptador los contadores vuelven a 0: nunca una velocidad negativa.
        var a = new TrafficSample(9_000, 9_000, T0);
        var b = new TrafficSample(100, 100, T0.AddSeconds(1));

        var rate = TrafficSample.RateBetween(a, b);

        Assert.Equal(0, rate.RxPerSecond);
        Assert.Equal(0, rate.TxPerSecond);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5_242_880, "5.0 MB")]
    [InlineData(3_221_225_472, "3.0 GB")]
    public void FormatBytes_uses_binary_units(long bytes, string expected)
        => Assert.Equal(expected, TrafficSample.FormatBytes(bytes));

    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(59, "00:00:59")]
    [InlineData(3661, "01:01:01")]
    [InlineData(90_000, "25:00:00")] // las horas no se reinician a las 24
    [InlineData(-5, "00:00:00")]     // un reloj que retrocede no produce negativos
    public void FormatDuration_is_hh_mm_ss(int seconds, string expected)
        => Assert.Equal(expected, TrafficSample.FormatDuration(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void FormatSession_shows_duration_and_total_volume()
        => Assert.Equal("Duración 00:01:05 · Total 3.0 KB", TrafficSample.FormatSession(TimeSpan.FromSeconds(65), 1_024, 2_048));
}
