using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class SparklineTests
{
    [Fact]
    public void Fewer_than_two_values_draw_nothing()
    {
        Assert.Empty(Sparkline.Points([], 100, 50));
        Assert.Empty(Sparkline.Points([5], 100, 50));
    }

    [Fact]
    public void Points_span_the_full_width_and_scale_to_the_maximum()
    {
        var points = Sparkline.Points([0, 50, 100], 200, 40);

        (double X, double Y)[] expected = [(0, 40), (100, 20), (200, 0)];
        Assert.Equal(expected, points);
    }

    [Fact]
    public void All_zero_values_draw_a_flat_line_at_the_bottom()
    {
        var points = Sparkline.Points([0, 0, 0], 100, 30);

        Assert.All(points, p => Assert.Equal(30, p.Y));
    }

    [Fact]
    public void A_shared_maximum_keeps_two_series_comparable()
    {
        var points = Sparkline.Points([50, 50], 10, 10, max: 100);

        Assert.All(points, p => Assert.Equal(5, p.Y));
    }
}
