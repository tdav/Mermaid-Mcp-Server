namespace MermaidMcpServer.Mermaid;

public static class ExampleCatalog
{
    private static readonly Dictionary<string, string> Examples =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["flowchart"] = """
                flowchart TD
                    A[Start] --> B[Process] --> C[End]
                """,
            ["xychart"] = """
                xychart
                    title "Weekly trading volume"
                    x-axis [Mon, Tue, Wed, Thu, Fri]
                    y-axis "Millions of shares"
                    bar "Current week" [12, 16, 10, 17, 14]
                    bar "Previous week" [9, 12, 13, 11, 10]
                """,
            ["stockchart"] = """
                stockchart
                date,open,high,low,close,volume
                2026-07-06,100,108,97,105,1200000
                2026-07-07,105,109,99,101,1600000
                2026-07-08,101,110,100,108,1450000
                2026-07-09,108,113,106,111,1700000
                2026-07-10,111,112,104,106,1350000
                """,
        };

    public static IReadOnlyCollection<string> Types => Examples.Keys;

    public static string? Get(string type) => Examples.GetValueOrDefault(type);
}
