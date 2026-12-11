using System.Globalization;
using Meziantou.Framework.Mermaid;
using Meziantou.Framework.VectorGraphics;

namespace MermaidMcpServer.Rendering;

internal static class XyChartLayout
{
    public static Scene CreateScene(XyChart chart, ITextMeasurer measurer)
    {
        if (chart.Series.Count(series => series is XyChartBarSeries) < 2)
            return chart.CreateScene(measurer);

        // Lay out the axes, lines and legend with the library. Only the bars in each shared
        // category or numeric position need to be moved into separate slots.
        var showLabels = chart.ShowDataLabels;
        chart.ShowDataLabels = false;
        var plot = chart.ToPlot();
        plot.Clip = true;
        var scene = plot.CreateScene(measurer);
        var marks = scene.Root.Children.OfType<SceneGroup>().Single(group => group.CssClass == "marks");
        var horizontal = chart.Orientation == XyChartOrientation.Horizontal;
        var barsByPosition = new SortedDictionary<double, List<Bar>>();
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++)
        {
            if (chart.Series[seriesIndex] is not XyChartBarSeries series)
                continue;

            var name = "bar-plot-" + seriesIndex.ToString(CultureInfo.InvariantCulture);
            var group = marks.Children.OfType<SceneGroup>().FirstOrDefault(group => group.CssClass == name);
            if (group is null)
                continue;

            var values = chart.XAxis.Categories.Count > 0
                ? series.Values.Take(chart.XAxis.Categories.Count)
                : series.Values;
            using var finiteValues = values.Where(double.IsFinite).GetEnumerator();
            for (var index = 0; index < group.Children.Count; index++)
            {
                if (group.Children[index] is not SceneRectangle rectangle || !finiteValues.MoveNext())
                    continue;

                var center = horizontal ? rectangle.Y + rectangle.Height / 2 : rectangle.X + rectangle.Width / 2;
                var key = Math.Round(center, 6);
                if (!barsByPosition.TryGetValue(key, out var bars))
                    barsByPosition.Add(key, bars = []);
                bars.Add(new Bar(group, index, rectangle, finiteValues.Current));
            }
        }

        var labels = new SceneGroup { CssClass = "data-labels" };
        var positions = barsByPosition.Keys.ToArray();
        for (var index = 0; index < positions.Length; index++)
        {
            var center = positions[index];
            var bars = barsByPosition[center];
            var span = bars.Min(bar => horizontal ? bar.Shape.Height : bar.Shape.Width);
            if (index > 0)
                span = Math.Min(span, (center - positions[index - 1]) * 0.9);
            if (index + 1 < positions.Length)
                span = Math.Min(span, (positions[index + 1] - center) * 0.9);

            var step = span / bars.Count;
            for (var slot = 0; slot < bars.Count; slot++)
            {
                var bar = bars[slot];
                var start = center - span / 2 + step * (slot + 0.05);
                var width = step * 0.9;
                var shape = horizontal
                    ? new SceneRectangle(bar.Shape.X, start, bar.Shape.Width, width)
                    : new SceneRectangle(start, bar.Shape.Y, width, bar.Shape.Height);
                shape.Fill = bar.Shape.Fill;
                shape.Tooltip = bar.Value.ToString("G", CultureInfo.InvariantCulture);
                bar.Group.Children[bar.Index] = shape;
                if (showLabels)
                {
                    var font = new SceneFont(plot.Theme.TickFontSize);
                    var color = chart.DataLabelColor ?? plot.Theme.Foreground;
                    AddLabel(labels, marks.Clip, shape, chart, bar.Value, font, color, measurer, horizontal);
                }
            }
        }

        if (labels.Children.Count > 0)
            marks.Add(labels);
        return scene;
    }

    private static void AddLabel(
        SceneGroup labels, SceneBounds? clip, SceneRectangle bar, XyChart chart, double value,
        SceneFont font, SceneColor color, ITextMeasurer measurer, bool horizontal)
    {
        var text = bar.Tooltip!;
        var size = measurer.Measure(text, font);
        const double gap = 4;
        var outside = chart.DataLabelsOutsideBars;
        var range = chart.YAxis.Range;
        var baseline = range is { } bounds ? Math.Clamp(0, Math.Min(bounds.Start, bounds.End), Math.Max(bounds.Start, bounds.End)) : 0;
        var forward = (value >= baseline) != (range is { } reversed && reversed.Start > reversed.End);
        if (horizontal && (size.Height > bar.Height || (!outside && size.Width + 2 * gap > bar.Width)) ||
            !horizontal && (size.Width + 2 > bar.Width || (!outside && size.Height + 2 * gap > bar.Height)))
            return;

        var x = horizontal
            ? (forward ? bar.X + bar.Width : bar.X) + (forward == outside ? gap : -size.Width - gap)
            : bar.X + (bar.Width - size.Width) / 2;
        var y = horizontal
            ? bar.Y + (bar.Height - size.Height) / 2
            : (forward ? bar.Y : bar.Y + bar.Height) + (forward == outside ? -size.Height - gap : gap);
        if (clip is { } area && (x < area.X || x + size.Width > area.Right || y < area.Y || y + size.Height > area.Bottom))
            return;

        labels.Add(new SceneText(x, y + size.Ascent, text, font, color) { MeasuredWidth = size.Width });
    }

    private sealed record Bar(SceneGroup Group, int Index, SceneRectangle Shape, double Value);
}
