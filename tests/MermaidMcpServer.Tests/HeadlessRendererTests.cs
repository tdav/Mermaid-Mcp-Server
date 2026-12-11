using System.Buffers.Binary;
using System.Xml.Linq;
using MermaidMcpServer.Options;
using MermaidMcpServer.Rendering;
using Microsoft.Extensions.Options;

namespace MermaidMcpServer.Tests;

public class HeadlessRendererTests
{
    private static HeadlessRenderer CreateRenderer() =>
        new(Microsoft.Extensions.Options.Options.Create(new RenderingOptions { EnableServerRender = true }));

    [Test]
    public async Task Stock_chart_uses_separate_price_and_volume_panels_in_both_formats()
    {
        const string code = """
            stockchart
            date,open,high,low,close,volume
            2026-07-07,105,109,99,101,1600000
            2026-07-06,100,108,97,105,1200000
            """;

        await using var renderer = CreateRenderer();
        var svg = XElement.Parse(await renderer.RenderSvgAsync(code));
        var groups = svg.Descendants(svg.Name.Namespace + "g").ToArray();
        var price = groups.Single(group => (string?)group.Attribute("class") == "stock-price");
        var volume = groups.Single(group => (string?)group.Attribute("class") == "stock-volume");
        await Assert.That(price.Value).Contains("Price");
        await Assert.That(volume.Value).Contains("Volume");
        await Assert.That((string?)volume.Attribute("transform")).IsNotNull();
        await Assert.That(volume.Value.IndexOf("2026-07-06", StringComparison.Ordinal))
            .IsLessThan(volume.Value.IndexOf("2026-07-07", StringComparison.Ordinal));

        var png = await renderer.RenderPngAsync(code);
        await Assert.That(Convert.ToHexString(png[..8])).IsEqualTo("89504E470D0A1A0A");
        await Assert.That(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)))
            .IsEqualTo((int)double.Parse(svg.Attribute("width")!.Value, System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)))
            .IsEqualTo((int)double.Parse(svg.Attribute("height")!.Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Stock_chart_rejects_duplicate_dates()
    {
        const string code = """
            stockchart
            date,open,high,low,close,volume
            2026-07-06,100,108,97,105,1200000
            2026-07-06,105,109,99,101,1600000
            """;
        await using var renderer = CreateRenderer();
        var (ok, error) = await renderer.ValidateAsync(code);
        await Assert.That(ok).IsFalse();
        await Assert.That(error!).Contains("Duplicate date");
    }

    [Test]
    public async Task Xy_chart_gives_equal_bars_in_each_category_distinct_positions()
    {
        const string code = """
            xychart-beta
                x-axis [Mon, Tue]
                bar "First" [10, 20]
                bar "Second" [10, 20]
            """;
        await using var renderer = CreateRenderer();
        var svg = XElement.Parse(await renderer.RenderSvgAsync(code));
        var bars = svg.Descendants(svg.Name.Namespace + "g")
            .Where(group => ((string?)group.Attribute("class"))?.StartsWith("bar-plot-", StringComparison.Ordinal) == true)
            .Select(group => group.Descendants(svg.Name.Namespace + "rect").ToArray())
            .ToArray();

        await Assert.That(bars.Length).IsEqualTo(2);
        await Assert.That(bars[0].Length).IsEqualTo(2);
        await Assert.That(bars[1].Length).IsEqualTo(2);
        for (var index = 0; index < bars[0].Length; index++)
        {
            var first = bars[0][index];
            var second = bars[1][index];
            var firstEnd = ReadCoordinate(first, "x") + ReadCoordinate(first, "width");
            await Assert.That(firstEnd).IsLessThan(ReadCoordinate(second, "x"));
            await Assert.That(ReadCoordinate(first, "height")).IsEqualTo(ReadCoordinate(second, "height"));
        }
    }

    private static double ReadCoordinate(XElement element, string name) =>
        double.Parse(element.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);

    [Test]
    public async Task IsEnabled_reflects_options()
    {
        // Fully qualified: "Options" here is ambiguous between the Microsoft.Extensions.Options.Options
        // factory class and the sibling MermaidMcpServer.Options namespace.
        var on = new HeadlessRenderer(Microsoft.Extensions.Options.Options.Create(new RenderingOptions { EnableServerRender = true }));
        var off = new HeadlessRenderer(Microsoft.Extensions.Options.Options.Create(new RenderingOptions { EnableServerRender = false }));
        await Assert.That(on.IsEnabled).IsTrue();
        await Assert.That(off.IsEnabled).IsFalse();
    }

    [Test]
    public async Task Constructor_does_not_throw_or_launch()
    {
        // Must be safe to construct without Chromium present.
        var renderer = new HeadlessRenderer(Microsoft.Extensions.Options.Options.Create(new RenderingOptions { EnableServerRender = false }));
        await renderer.DisposeAsync();
        await Assert.That(renderer.IsEnabled).IsFalse();
    }
}
