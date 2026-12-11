using Microsoft.AspNetCore.Mvc.Testing;

namespace MermaidMcpServer.Tests;

public class ShellTests
{
    [Test]
    public async Task Root_serves_editor_preview_and_export_controls()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        var html = await client.GetStringAsync("/");

        await Assert.That(html).Contains("id=\"code\"");
        await Assert.That(html).Contains("id=\"export-svg\"");
        await Assert.That(html).Contains("id=\"export-png\"");
        await Assert.That(html).Contains("id=\"canvas\"");
    }
}
