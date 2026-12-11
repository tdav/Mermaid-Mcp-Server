using Meziantou.Framework.Diagrams;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using Meziantou.Framework.Imaging.VectorGraphics;
using Meziantou.Framework.Mermaid;
using Meziantou.Framework.VectorGraphics;
using MermaidMcpServer.Options;
using Microsoft.Extensions.Options;

namespace MermaidMcpServer.Rendering;

public sealed class HeadlessRenderer(IOptions<RenderingOptions> options) : IAsyncDisposable
{
    private static readonly MermaidParseOptions Light = MermaidParseOptions.Default;
    private static readonly MermaidParseOptions Dark = new() { DefaultTheme = DiagramTheme.Dark };
    private static readonly ImageTextMeasurer TextMeasurer = new(LoadFonts());

    public bool IsEnabled => options.Value.EnableServerRender;

    public Task<string> RenderSvgAsync(string code, bool dark = false) =>
        Task.FromResult(SvgSceneRenderer.Render(CreateScene(code, dark), new SvgRenderOptions { EmbedFonts = true }));

    public Task<byte[]> RenderPngAsync(string code, bool dark = false)
    {
        var scene = CreateScene(code, dark);
        using var image = scene.ToImage();
        using var output = new MemoryStream();
        image.Save(output, new PngEncoder());
        return Task.FromResult(output.ToArray());
    }

    public Task<(bool ok, string? error)> ValidateAsync(string code)
    {
        try
        {
            CreateScene(code, dark: false);
            return Task.FromResult<(bool, string?)>((true, null));
        }
        catch (Exception exception) when (exception is MermaidParseException or ArgumentException or FormatException)
        {
            return Task.FromResult<(bool, string?)>((false, exception.Message));
        }
    }

    private static Scene CreateScene(string code, bool dark)
    {
        if (code.Length > Light.MaxTextSize)
            throw new ArgumentException($"Chart source must be at most {Light.MaxTextSize} characters.");

        Scene scene;
        if (StockChart.IsStockChart(code))
        {
            scene = StockChart.CreateScene(code, dark, TextMeasurer);
        }
        else
        {
            var document = MermaidDocument.Parse(code, dark ? Dark : Light);
            scene = document.Content is XyChart chart
                ? XyChartLayout.CreateScene(chart, TextMeasurer)
                : document.Content.CreateScene(TextMeasurer);
        }

        // Bound the output before allocating the raster buffer.
        if (!(scene.Width > 0 && scene.Height > 0 &&
              scene.Width <= 8192 && scene.Height <= 8192 &&
              Math.Ceiling(scene.Width) * Math.Ceiling(scene.Height) <= 16_000_000))
        {
            throw new ArgumentException("The diagram exceeds the 8192 px edge or 16 megapixel export limit.");
        }

        scene.Background ??= dark ? SceneColor.Parse("#191919") : SceneColor.Parse("#ffffff");
        return scene;
    }

    private static SceneFontCollection LoadFonts()
    {
        // The imaging package embeds a Latin-only subset. Use the full font in both
        // formats so Cyrillic labels are measured and drawn with the same glyphs.
        var assembly = typeof(HeadlessRenderer).Assembly;
        var faces = new List<SceneFontFace>();
        foreach (var style in new[] { "Regular", "Bold", "Italic", "BoldItalic" })
        {
            var name = $"MermaidMcpServer.Rendering.Fonts.LiberationSans-{style}.woff2";
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Embedded font {name} was not found.");
            faces.AddRange(SceneFontFace.Load(stream));
        }
        return new SceneFontCollection(faces);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
