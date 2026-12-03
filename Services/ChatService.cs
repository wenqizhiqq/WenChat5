using System.Text;
using WenChat5.Models;

namespace WenChat5.Services;

public class ChatService
{
    private readonly KnowledgeGraphService _graph;
    private readonly AssociationEngine _engine = new();
    private static readonly Random Random = new();

    public ChatService(KnowledgeGraphService graph)
    {
        _graph = graph;
    }

    public List<ThinkingStep> BuildThinkingSteps(string input)
    {
        var steps = new List<ThinkingStep>();
        var concepts = _graph.Retrieve(input, 8);
        var keywords = concepts.Take(3).Select(c => c.Node.Word).ToList();
        if (keywords.Count == 0) keywords = _engine.Segment(input).Take(3).ToList();

        steps.Add(new ThinkingStep
        {
            Icon = "1",
            Title = "解析输入",
            Content = $"接收问题：\"{Truncate(input, 36)}\"\n在知识图谱中定位相关概念节点。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "2",
            Title = "语料检索",
            Content = _graph.IsLoaded
                ? $"从 {_graph.NodeCount} 个概念、{_graph.EdgeCount} 条关联中检索，命中：{string.Join("、", keywords)}。"
                : $"识别关键词：{string.Join("、", keywords)}（语料库未加载）"
        });

        var expanded = new List<string>();
        if (concepts.Count > 0)
        {
            var neighbors = _graph.GetNeighbors(concepts[0].Index, 6);
            expanded = neighbors.Select(n => n.Node.Word).ToList();
        }
        steps.Add(new ThinkingStep
        {
            Icon = "3",
            Title = "联想扩散",
            Content = expanded.Count > 0
                ? $"沿知识连线扩散，激活关联概念：{string.Join(" → ", expanded)}。"
                : $"基于语义联想扩展：{string.Join(" → ", _engine.GetAssociations(keywords[0], 5))}。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "4",
            Title = "语义整合",
            Content = $"结合词条释义与例句，围绕「{keywords[0]}」组织回答逻辑，筛选最相关的语义片段。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "5",
            Title = "生成回答",
            Content = "基于检索到的真实语料生成最终回复。"
        });

        return steps;
    }

    public string BuildAnswer(string input)
    {
        var concepts = _graph.Retrieve(input, 6);
        var sb = new StringBuilder();

        if (concepts.Count == 0)
        {
            return BuildFallbackAnswer(input);
        }

        var primary = concepts[0];
        var related = concepts.Skip(1).Take(4).ToList();

        sb.AppendLine($"关于「{primary.Node.Word}」，根据语料库中的释义：");
        sb.AppendLine();
        sb.AppendLine(FormatDescription(primary.Node.Description));
        sb.AppendLine();

        if (!string.IsNullOrEmpty(primary.Node.Example))
        {
            sb.AppendLine($"例句：{primary.Node.Example}");
            sb.AppendLine();
        }

        if (related.Count > 0)
        {
            sb.AppendLine("相关的概念还有：");
            foreach (var r in related)
            {
                var shortDesc = FormatDescription(r.Node.Description, 60);
                sb.AppendLine($"· {r.Node.Word}（{_graph.GetCategoryDescription(r.Node.Category)}）：{shortDesc}");
            }
            sb.AppendLine();
        }

        // 加入知识图谱连线的说明
        var neighbors = _graph.GetNeighbors(primary.Index, 5);
        if (neighbors.Count > 0)
        {
            sb.AppendLine($"在知识网络中，「{primary.Node.Word}」通过{neighbors[0].Relation}等关系，与「{string.Join("、", neighbors.Take(3).Select(n => n.Node.Word))}」相连。");
            sb.AppendLine();
        }

        sb.AppendLine("以上回复基于本地百科语料检索生成。");

        return sb.ToString();
    }

    private string BuildFallbackAnswer(string input)
    {
        var words = _engine.Segment(input);
        var keyword = words.FirstOrDefault() ?? input;
        var assocs = _engine.GetAssociations(keyword, 4);

        var sb = new StringBuilder();
        sb.AppendLine($"我理解了你说的是「{keyword}」。目前语料库中直接匹配的概念较少，但从语义联想角度看：");
        sb.AppendLine();
        sb.AppendLine($"「{keyword}」与 {string.Join("、", assocs)} 等概念相关。这些概念在知识网络中通过语义关系相互连接。");
        sb.AppendLine();
        sb.AppendLine("你可以尝试换一种表述，或使用更常见的词语，我会从语料中检索到更精确的内容。");
        return sb.ToString();
    }

    private static string FormatDescription(string desc, int maxLen = 200)
    {
        if (string.IsNullOrWhiteSpace(desc)) return "（暂无释义）";
        desc = System.Text.RegularExpressions.Regex.Replace(desc, @"\s+", " ").Trim();
        return desc.Length <= maxLen ? desc : desc[..maxLen] + "……";
    }

    private static string Truncate(string s, int maxLen)
        => s.Length <= maxLen ? s : s[..maxLen] + "...";
}
