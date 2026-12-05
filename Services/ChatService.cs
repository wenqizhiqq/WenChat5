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
            Title = "先看看你说了什么",
            Content = $"嗯，你提到的是「{Truncate(input, 24)}」，我先抓一下重点。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "2",
            Title = "想想相关的词",
            Content = $"脑子里冒出几个相关的词：{string.Join("、", keywords)}。"
        });

        var expanded = new List<string>();
        if (concepts.Count > 0)
        {
            var neighbors = _graph.GetNeighbors(concepts[0].Index, 5);
            expanded = neighbors.Select(n => n.Node.Word).ToList();
        }
        steps.Add(new ThinkingStep
        {
            Icon = "3",
            Title = "顺着联想往下走",
            Content = expanded.Count > 0
                ? $"又联想到{string.Join("、", expanded.Take(4))}，感觉能串起来。"
                : "再往深想想它们之间有什么联系。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "4",
            Title = "准备回答",
            Content = $"大致有思路了，围绕「{keywords[0]}」用简单的话说一下。"
        });

        return steps;
    }

    public string BuildAnswer(string input)
    {
        var concepts = _graph.Retrieve(input, 6);
        if (concepts.Count == 0)
            return BuildFallbackAnswer(input);

        var primary = concepts[0];
        var related = concepts.Skip(1).Take(3).Select(c => c.Node.Word).ToList();
        var word = primary.Node.Word;

        // 取释义里最核心的一小段，口语化转述
        var desc = FormatDescription(primary.Node.Description, 50);
        var core = ExtractCore(desc);

        var openers = new[]
        {
            $"嗯，说到{word}，",
            $"我觉得{word}挺有意思的，",
            $"关于{word}，",
            $"你提到{word}啊，"
        };
        var opener = openers[Random.Next(openers.Length)];

        var sb = new StringBuilder();
        sb.Append(opener);

        if (!string.IsNullOrEmpty(core))
            sb.Append($"简单说就是{core}。");
        else
            sb.Append($"我的理解是，它和{string.Join("、", related)}这些都有点关系。");

        if (related.Count > 0)
            sb.Append($" 顺带想到了{string.Join("、", related)}，其实挺有关联的。");

        var tails = new[]
        {
            "你是怎么想到这个的？",
            "你想具体聊聊哪一块？",
            "还有别的想问的吗？",
            "",
            ""
        };
        sb.Append(tails[Random.Next(tails.Length)]);

        return sb.ToString();
    }

    private string BuildFallbackAnswer(string input)
    {
        var words = _engine.Segment(input);
        var keyword = words.FirstOrDefault() ?? "这个";
        var assocs = _engine.GetAssociations(keyword, 3);

        var replies = new[]
        {
            $"哈哈，我大概懂你的意思。说到{keyword}，我会想到{string.Join("、", assocs)}这些。你想往哪个方向聊？",
            $"嗯，{keyword}这个挺有意思的，一下子能联想到{string.Join("、", assocs)}。你具体想问什么？",
            $"我理解了，是关于{keyword}吧？感觉可以从{string.Join("、", assocs)}几个角度想想。你怎么看？"
        };
        return replies[Random.Next(replies.Length)];
    }

    private static string ExtractCore(string desc)
    {
        if (string.IsNullOrWhiteSpace(desc)) return string.Empty;
        var parts = desc.Split(new[] { '，', '。', '；', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 && parts[0].Length >= 2 && parts[0].Length <= 24 ? parts[0] : string.Empty;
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
