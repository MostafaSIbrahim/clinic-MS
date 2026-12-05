using System.Globalization;

namespace SafyaClinic.Web.Components;

/// <summary>N1b: one weight on the chart: its label on the time axis (a week or a date) and the weight in kg.</summary>
/// <param name="StartsEnrollment">The first weight of an enrollment, marked on the patient's chart.</param>
public sealed record WeightPoint(string Label, decimal Kg, bool StartsEnrollment = false);

/// <summary>A weight placed on the drawing.</summary>
public sealed record PlottedWeight(double X, double Y, string Label, string Kg, bool StartsEnrollment);

/// <summary>A line across the drawing at a round weight, with its label.</summary>
public sealed record WeightTick(double Y, string Label);

/// <summary>
/// N1b: a weight chart, drawn on the server as SVG so it needs no script or library, works offline and prints.
/// Time runs left to right in both languages, as on most medical charts. Colours come from the style sheet
/// (design tokens). With fewer than two weights there's nothing to draw, and the page says so instead.
/// </summary>
public sealed class WeightChart
{
    public const double Width = 640, Height = 240;
    private const double Left = 52, Right = 20, Top = 16, Bottom = 40;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public required IReadOnlyList<WeightPoint> Points { get; init; }
    public IReadOnlyList<PlottedWeight> Plotted { get; private init; } = Array.Empty<PlottedWeight>();
    public IReadOnlyList<WeightTick> Ticks { get; private init; } = Array.Empty<WeightTick>();
    /// <summary>The SVG path through the weights ("M x y L x y …").</summary>
    public string Path { get; private init; } = string.Empty;
    public double PlotLeft => Left;
    public double PlotRight => Width - Right;
    public double PlotBottom => Height - Bottom;

    public bool HasChart => Points.Count >= 2;
    public decimal First => Points[0].Kg;
    public decimal Last => Points[^1].Kg;
    /// <summary>The change from the first weight to the last, signed, e.g. "−2.4" or "+0.5".</summary>
    public string Change => SignedKg(Last - First);

    public static string Kg(decimal kg) => kg.ToString("0.#", Inv);

    public static string SignedKg(decimal kg) => kg switch
    {
        > 0 => "+" + Kg(kg),
        < 0 => "−" + Kg(-kg),   // a real minus sign
        _ => "0",
    };

    /// <summary>Places the weights: evenly along the time axis, scaled between round weights a little beyond the range.</summary>
    public static WeightChart Build(IEnumerable<WeightPoint> points)
    {
        var list = points.ToList();
        if (list.Count < 2) return new WeightChart { Points = list };

        var low = Math.Floor(list.Min(p => p.Kg) - 1m);
        var high = Math.Ceiling(list.Max(p => p.Kg) + 1m);
        if (high - low < 4m)   // keep small changes readable, not exaggerated
        {
            var middle = (low + high) / 2m;
            low = Math.Floor(middle - 2m);
            high = low + 4m;
        }

        double X(int i) => Left + i * ((Width - Left - Right) / (list.Count - 1));
        double Y(decimal kg) => Top + (double)((high - kg) / (high - low)) * (Height - Top - Bottom);

        var plotted = list.Select((p, i) => new PlottedWeight(Math.Round(X(i), 1), Math.Round(Y(p.Kg), 1), p.Label, Kg(p.Kg), p.StartsEnrollment)).ToList();
        var ticks = Enumerable.Range(0, 5)
            .Select(n => low + (high - low) * n / 4m)
            .Select(kg => new WeightTick(Math.Round(Y(kg), 1), Kg(Math.Round(kg, 1))))
            .ToList();
        var path = string.Join(" ", plotted.Select((p, i) => (i == 0 ? "M " : "L ") + p.X.ToString(Inv) + " " + p.Y.ToString(Inv)));

        return new WeightChart { Points = list, Plotted = plotted, Ticks = ticks, Path = path };
    }
}

/// <summary>What the shared chart partial shows: the chart and its texts, already translated.</summary>
public sealed record WeightChartView(
    WeightChart Chart,
    string Id,
    string Heading,
    string Summary,
    string ChangeText,
    string TimeColumn,
    string Empty);
