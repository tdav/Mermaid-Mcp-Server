using Microsoft.AspNetCore.Mvc.Testing;

namespace MermaidMcpServer.Tests;

public class EndpointsTests
{
    [Test]
    public async Task Post_render_returns_an_svg_preview()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        var form = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", "flowchart TD\nA-->B"),
        });
        var response = await client.PostAsync("/render", form);
        var svg = await response.Content.ReadAsStringAsync();

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/svg+xml");
        await Assert.That(response.Headers.GetValues("Content-Security-Policy").Single()).Contains("sandbox");
        await Assert.That(svg).Contains("<svg");
    }

    [Test]
    public async Task Post_render_png_exports_the_stock_example()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        var code = await client.GetStringAsync("/examples/stockchart");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["code"] = code, ["theme"] = "dark" });
        using var response = await client.PostAsync("/render/png", form);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/png");
        await Assert.That(response.Content.Headers.ContentDisposition?.FileName).IsEqualTo("diagram.png");
        await Assert.That(Convert.ToHexString(bytes[..8])).IsEqualTo("89504E470D0A1A0A");
    }

    [Test]
    public async Task Get_examples_flowchart_returns_code()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        var response = await client.GetAsync("/examples/flowchart");
        var body = await response.Content.ReadAsStringAsync();

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(body).Contains("-->");
    }

    [Test]
    public async Task Get_examples_unknown_returns_404()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        var response = await client.GetAsync("/examples/does-not-exist");
        await Assert.That((int)response.StatusCode).IsEqualTo(404);
    }
}
