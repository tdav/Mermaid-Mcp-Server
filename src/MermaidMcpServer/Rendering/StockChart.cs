using System.Globalization;
using Meziantou.Framework.Charts;
using Meziantou.Framework.VectorGraphics;

namespace MermaidMcpServer.Rendering;

internal static class StockChart
{
    private const string Keyword = "stockchart";
    private const string Header = "date,open,high,low,close,volume";
    private const int PriceHeight = 360;
    private const int VolumeHeight = 190;
    private const int PanelGap = 16;

    public static bool IsStockChart(string code)
    {
        var source = code.AsSpan().TrimStart();
        var end = source.IndexOfAny('\r', '\n');
        return (end < 0 ? source : source[..end]).TrimEnd().Equals(Keyword, StringComparison.OrdinalIgnoreCase);
    }

    public static Scene CreateScene(string code, bool dark, ITextMeasurer measurer)
    {
        var rows = Parse(code);
        var width = Math.Clamp(144 + rows.Count * 8, 780, 4096);
        var dates = rows.Select(row => row.Date).ToArray();
        var theme = dark ? ChartTheme.Dark : ChartTheme.Light;
        var scale = new BandScale { Domain = dates, PaddingInner = 0.25 };
        var price = new Plot
        {
            Width = width, Height = PriceHeight, Theme = theme, Title = "Price (OHLC)",
            XScale = scale, YScale = new LinearScale { Zero = false },
            Margin = new ChartMargin(52, 42, 18, 106), Clip = true,
        };
        price.XAxis.Visible = false;
        price.Add(new CandlestickMark<Quote>(
            rows, row => row.Date, row => row.Open, row => row.High, row => row.Low, row => row.Close)
        {
            CandleWidth = 0.5,
            CssClass = "candles",
        });

        var volume = new Plot
        {
            Width = width, Height = VolumeHeight, Theme = theme, Title = "Volume",
            XScale = scale, YScale = new LinearScale { Zero = true },
            Margin = new ChartMargin(52, 42, 72, 106), Clip = true,
        };
        volume.XAxis.TickRotation = 0;
        volume.Add(new BarMark<Quote>(rows, row => row.Date, row => row.Volume)
        {
            BarWidth = 0.72,
            FillColor = theme.NeutralColor,
            CssClass = "volume-bars",
        });

        var priceScene = price.CreateScene(measurer);
        var volumeScene = volume.CreateScene(measurer);
        var scene = new Scene(width, PriceHeight + PanelGap + VolumeHeight, priceScene.FontFamily)
        {
            Title = "Stock price and trading volume",
            Fonts = priceScene.Fonts,
            Background = theme.Background,
        };
        priceScene.Root.CssClass = "stock-price";
        volumeScene.Root.CssClass = "stock-volume";
        volumeScene.Root.Transform = SceneTransform.Translate(0, PriceHeight + PanelGap);
        scene.Root.Add(priceScene.Root);
        scene.Root.Add(volumeScene.Root);
        return scene;
    }

    private static List<Quote> Parse(string code)
    {
        using var reader = new StringReader(code.TrimStart());
        reader.ReadLine(); // stockchart
        if (!string.Equals(reader.ReadLine()?.Trim(), Header, StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"Expected the stockchart header '{Header}' on line 2.");

        var rows = new List<Quote>();
        var dates = new HashSet<DateOnly>();
        for (var lineNumber = 3; reader.ReadLine() is { } line; lineNumber++)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var fields = line.Split(',', StringSplitOptions.TrimEntries);
            if (fields.Length != 6 ||
                !DateOnly.TryParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                !TryNumber(fields[1], out var open) || !TryNumber(fields[2], out var high) ||
                !TryNumber(fields[3], out var low) || !TryNumber(fields[4], out var close) ||
                !TryNumber(fields[5], out var volume))
            {
                throw new FormatException($"Invalid stock data on line {lineNumber}. Expected an ISO date and five numbers.");
            }

            if (low > Math.Min(open, close) || high < Math.Max(open, close) || volume < 0)
                throw new FormatException($"Invalid OHLC range or negative volume on line {lineNumber}.");
            if (!dates.Add(date))
                throw new FormatException($"Duplicate date '{fields[0]}' on line {lineNumber}.");

            rows.Add(new Quote(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), open, high, low, close, volume));
        }

        if (rows.Count == 0)
            throw new FormatException("A stockchart requires at least one trading session.");

        rows.Sort((left, right) => StringComparer.Ordinal.Compare(left.Date, right.Date));
        return rows;
    }

    private static bool TryNumber(string field, out decimal value) =>
        decimal.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private sealed record Quote(string Date, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);
}
