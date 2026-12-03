using System.Text.Json.Serialization;

namespace WenChat5.Models;

public class KnowledgeGraphData
{
    [JsonPropertyName("meta")]
    public GraphMeta Meta { get; set; } = new();

    [JsonPropertyName("nodes")]
    public List<KnowledgeNode> Nodes { get; set; } = new();

    [JsonPropertyName("edges")]
    public List<KnowledgeEdge> Edges { get; set; } = new();
}

public class GraphMeta
{
    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("nodeCount")]
    public int NodeCount { get; set; }

    [JsonPropertyName("edgeCount")]
    public int EdgeCount { get; set; }

    [JsonPropertyName("categories")]
    public List<string> Categories { get; set; } = new();
}

public class KnowledgeNode
{
    [JsonPropertyName("w")]
    public string Word { get; set; } = string.Empty;

    [JsonPropertyName("c")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("d")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("p")]
    public string Pinyin { get; set; } = string.Empty;

    [JsonPropertyName("e")]
    public string Example { get; set; } = string.Empty;

    [JsonPropertyName("t")]
    public string Type { get; set; } = string.Empty;
}

public class KnowledgeEdge
{
    [JsonPropertyName("s")]
    public int Source { get; set; }

    [JsonPropertyName("t")]
    public int Target { get; set; }

    [JsonPropertyName("k")]
    public string Kind { get; set; } = string.Empty;

    [JsonPropertyName("w")]
    public double Weight { get; set; }
}

public class RetrievedConcept
{
    public KnowledgeNode Node { get; set; } = new();
    public int Index { get; set; }
    public double Score { get; set; }
    public string Relation { get; set; } = string.Empty;
}
