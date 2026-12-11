namespace MermaidMcpServer.Options;

public sealed class RenderingOptions
{
    public const string SectionName = "Rendering";

    // Enables SVG, PNG and validation through the MCP tools.
    public bool EnableServerRender { get; set; }

    // Каталог для файлов generate_mermaid_file ({GUID}.png|svg), отдаются через GET /files/{name}.
    // На сервере должен лежать вне каталога приложения: деплой подменяет его целиком.
    public string OutputDirectory { get; set; } = ".";
}
