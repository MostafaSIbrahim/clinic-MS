using System.Globalization;
using SafyaClinic.Web.Components;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>N1b: the weight chart places weights left to right, scales them between round weights, and needs two.</summary>
public class WeightChartTests
{
    private static WeightChart Chart(params decimal[] kgs) =>
        WeightChart.Build(kgs.Select((kg, i) => new WeightPoint($"Week {i + 1}", kg)));

    [Fact]
    public void Fewer_than_two_weights_draw_nothing()
    {
        Assert.False(Chart().HasChart);
        Assert.False(Chart(80m).HasChart);
        Assert.Empty(Chart(80m).Plotted);
        Assert.True(Chart(80m, 79m).HasChart);
    }

    [Fact]
    public void Weights_run_left_to_right_and_a_lower_weight_sits_lower()
    {
        var chart = Chart(92m, 90.5m, 89m, 88.4m);

        Assert.Equal(4, chart.Plotted.Count);
        Assert.True(chart.Plotted.Zip(chart.Plotted.Skip(1)).All(p => p.First.X < p.Second.X));
        Assert.True(chart.Plotted.Zip(chart.Plotted.Skip(1)).All(p => p.First.Y < p.Second.Y));   // SVG y grows downwards
        Assert.Equal(chart.PlotLeft, chart.Plotted[0].X);
        Assert.Equal(chart.PlotRight, chart.Plotted[^1].X);
        Assert.StartsWith("M ", chart.Path);
        Assert.Equal(3, chart.Path.Split(" L ").Length - 1);
    }

    [Fact]
    public void The_scale_runs_between_round_weights_beyond_the_range_and_at_least_four_kg()
    {
        var wide = Chart(92m, 84.6m);
        Assert.Equal(new[] { "83", "85.5", "88", "90.5", "93" }, wide.Ticks.Select(t => t.Label));   // 1 kg beyond each end

        var narrow = Chart(80m, 79.8m);   // a 0.2 kg change isn't stretched across the whole chart
        Assert.Equal(5, narrow.Ticks.Count);
        var labels = narrow.Ticks.Select(t => decimal.Parse(t.Label, CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(4m, labels.Max() - labels.Min());
        Assert.All(narrow.Plotted, p => Assert.InRange(p.Y, narrow.Ticks.Min(t => t.Y), narrow.Ticks.Max(t => t.Y)));
    }

    [Theory]
    [InlineData(new[] { 80.0, 78.6 }, "−1.4")]
    [InlineData(new[] { 80.0, 80.5 }, "+0.5")]
    [InlineData(new[] { 80.0, 80.0 }, "0")]
    public void The_change_is_signed_with_a_real_minus(double[] kgs, string expected)
    {
        Assert.Equal(expected, Chart(kgs.Select(k => (decimal)k).ToArray()).Change);
    }

    [Fact]
    public void Numbers_use_a_dot_whatever_the_page_language()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-EG");
            var chart = Chart(80.25m, 79.5m, 78.75m);
            Assert.DoesNotContain(",", chart.Path);
            Assert.DoesNotContain("٫", chart.Path);   // the Arabic decimal separator
            Assert.Equal("79.5", chart.Plotted[1].Kg);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void The_first_weight_of_each_enrollment_is_marked()
    {
        var chart = WeightChart.Build(new[]
        {
            new WeightPoint("01 Nov", 90m, StartsEnrollment: true),
            new WeightPoint("08 Nov", 89m),
            new WeightPoint("06 Dec", 88m, StartsEnrollment: true),
        });

        Assert.Equal(new[] { true, false, true }, chart.Plotted.Select(p => p.StartsEnrollment));
    }
}
