using System.ComponentModel;
using System.Globalization;
using Meziantou.Framework.Diagrams;
using Meziantou.Framework.Mermaid;
using ModelContextProtocol.Server;
using DiagramNode = Meziantou.Framework.Diagrams.FlowchartNode;

namespace MermaidMcpServer.Mcp;

public sealed record FlowchartNode(string Id, string Label);
public sealed record FlowchartEdge(string From, string To, string? Label);

[McpServerToolType]
public sealed class DiagramBuilderTools
{
    [McpServerTool(Name = "create_flowchart")]
    [Description("Build a Mermaid flowchart from nodes and edges. Returns Mermaid source code.")]
    public string CreateFlowchart(
        [Description("Nodes: each has an Id (referenced by edges) and a display Label.")] FlowchartNode[] nodes,
        [Description("Edges: From/To reference node Ids; optional Label on the link.")] FlowchartEdge[] edges)
    {
        var diagram = new FlowchartDiagram { Direction = DiagramDirection.TopToBottom };
        var map = new Dictionary<string, DiagramNode>(StringComparer.Ordinal);

        for (var index = 0; index < nodes.Length; index++)
        {
            var node = nodes[index];
            var id = "n" + index.ToString(CultureInfo.InvariantCulture);
            map[node.Id] = diagram.AddNode(id, node.Label);
        }

        foreach (var e in edges)
        {
            if (!map.TryGetValue(e.From, out var from) || !map.TryGetValue(e.To, out var to))
                throw new ArgumentException($"Edge references unknown node id: {e.From} -> {e.To}");

            diagram.AddEdge(from, to, string.IsNullOrEmpty(e.Label) ? null : e.Label);
        }

        return MermaidWriter.Write(diagram);
    }
}
