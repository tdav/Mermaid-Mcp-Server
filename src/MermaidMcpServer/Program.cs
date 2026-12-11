using System.Text;
using System.Text.RegularExpressions;
using Meziantou.Framework.Mermaid;
using MermaidMcpServer.Mcp;
using MermaidMcpServer.Mermaid;
using MermaidMcpServer.Options;
using MermaidMcpServer.Rendering;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RenderingOptions>(builder.Configuration.GetSection(RenderingOptions.SectionName));
builder.Services.Configure<ServerOptions>(builder.Configuration.GetSection(ServerOptions.SectionName));
builder.Services.AddSingleton<HeadlessRenderer>();
builder.Services.AddMemoryCache();

// Streamable HTTP без сессий (по умолчанию Stateless = true) — ревизия протокола 2026-07-28.
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = "mermaid", Version = "1.0.0" };
    })
    .WithHttpTransport()
    .WithTools<MermaidTools>()
    .WithTools<MermaidFileTools>()
    .WithTools<DiagramBuilderTools>();

var app = builder.Build();

const string SvgContentSecurityPolicy = "sandbox; default-src 'none'; style-src 'unsafe-inline'; font-src data:";

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapMcp("/mcp");

// Файлы generate_mermaid_file: первый час — из кэша, дальше — с диска.
app.MapGet("/files/{name}", async (string name, HttpResponse response, IMemoryCache cache, IOptions<RenderingOptions> rendering) =>
{
    // Только имена вида {GUID}.png|svg: никаких "../" и чужих файлов из каталога.
    if (!Regex.IsMatch(name, "^[0-9A-F]{32}\\.(png|svg)$"))
        return Results.NotFound();

    if (!cache.TryGetValue(name, out byte[]? bytes))
    {
        var path = Path.Combine(rendering.Value.OutputDirectory, name);
        if (!File.Exists(path))
            return Results.NotFound();
        bytes = await File.ReadAllBytesAsync(path);
    }

    // Содержимое по GUID не меняется — браузер может не перезапрашивать файл.
    response.Headers.CacheControl = "public, max-age=31536000, immutable";
    var isPng = name.EndsWith(".png", StringComparison.Ordinal);
    if (!isPng)
        // SVG, открытый по прямой ссылке, — документ: запрещаем в нём скрипты.
        response.Headers.ContentSecurityPolicy = SvgContentSecurityPolicy;

    return Results.File(bytes!, isPng ? "image/png" : "image/svg+xml");
});

app.MapPost("/render/{format?}", async (HttpRequest request, HeadlessRenderer renderer, string? format, CancellationToken cancellationToken) =>
{
    if (format is not (null or "svg" or "png"))
        return Results.NotFound();
    if (!request.HasFormContentType)
        return Results.Text("Expected diagram source as form data.", statusCode: 400);

    var form = await request.ReadFormAsync(cancellationToken);
    var code = form["code"].ToString();
    if (string.IsNullOrWhiteSpace(code))
        return Results.Text("Enter diagram source to preview it.", statusCode: 400);

    var dark = form["theme"] == "dark";
    request.HttpContext.Response.Headers.CacheControl = "no-store";
    try
    {
        if (format == "png")
            return Results.File(await renderer.RenderPngAsync(code, dark), "image/png", "diagram.png");

        var svg = await renderer.RenderSvgAsync(code, dark);
        request.HttpContext.Response.Headers.ContentSecurityPolicy = SvgContentSecurityPolicy;
        return format == "svg"
            ? Results.File(Encoding.UTF8.GetBytes(svg), "image/svg+xml", "diagram.svg")
            : Results.Text(svg, "image/svg+xml", Encoding.UTF8);
    }
    catch (Exception exception) when (exception is MermaidParseException or FormatException or ArgumentException)
    {
        return Results.Text(exception.Message, statusCode: 400);
    }
});

app.MapGet("/examples/{type}", (string type) =>
{
    var code = ExampleCatalog.Get(type);
    return code is null ? Results.NotFound() : Results.Text(code, "text/plain");
});

app.Run();

public partial class Program;
