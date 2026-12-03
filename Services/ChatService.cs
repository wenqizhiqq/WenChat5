using System.Text;
using WenChat5.Models;

namespace WenChat5.Services;

public class ChatService
{
    private readonly AssociationEngine _engine = new();
    private readonly Random _random = new();

    public List<ThinkingStep> BuildThinkingSteps(string input)
    {
        var steps = new List<ThinkingStep>();
        var words = _engine.Segment(input);
        var keyword = words.FirstOrDefault() ?? input;
        var associations = _engine.GetAssociations(keyword, 5);

        steps.Add(new ThinkingStep
        {
            Icon = "1",
            Title = "解析输入",
            Content = $"接收问题：\"{Truncate(input, 40)}\"\n识别到 {words.Count} 个关键语义单元：{string.Join("、", words)}"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "2",
            Title = "理解意图",
            Content = $"判断问题类型为「{DetectIntent(input)}」，核心主题聚焦于「{keyword}」，需要围绕该主题展开阐述。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "3",
            Title = "联想检索",
            Content = $"从语义网络中检索与「{keyword}」相关的概念节点：\n{string.Join(" → ", associations)}"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "4",
            Title = "构建逻辑",
            Content = $"基于关联概念建立推理路径：先定义「{keyword}」的核心含义，再结合 {associations[0]}、{associations[1]} 等维度展开分析，最后综合得出结论。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "5",
            Title = "生成回答",
            Content = "整合以上思考，组织语言生成最终回复，确保逻辑连贯、表达清晰。"
        });

        return steps;
    }

    public string BuildAnswer(string input)
    {
        var words = _engine.Segment(input);
        var keyword = words.FirstOrDefault() ?? input;
        var associations = _engine.GetAssociations(keyword, 4);
        var intent = DetectIntent(input);

        var sb = new StringBuilder();
        sb.AppendLine($"关于「{keyword}」，我的理解是这样的：");
        sb.AppendLine();

        switch (intent)
        {
            case "疑问":
                sb.AppendLine($"这是一个很好的问题。从事实层面看，{keyword}涉及{associations[0]}、{associations[1]}等多个方面；");
                sb.AppendLine($"从深层意义看，它与{associations[2]}和{associations[3]}也密切相关。");
                break;
            case "请求":
                sb.AppendLine($"我来帮你分析一下。围绕{keyword}，可以从几个角度入手：首先是{associations[0]}，其次是{associations[1]}；");
                sb.AppendLine($"如果进一步深入，还可以关联到{associations[2]}和{associations[3]}。");
                break;
            case "情感":
                sb.AppendLine($"我能感受到你提到的「{keyword}」。这种感受往往与{associations[0]}、{associations[1]}紧密相连；");
                sb.AppendLine($"也许换个角度看{associations[2]}，会给你带来新的启发。");
                break;
            default:
                sb.AppendLine($"{keyword}是一个内涵丰富的主题。它可以从{associations[0]}、{associations[1]}等角度来理解；");
                sb.AppendLine($"同时，{associations[2]}和{associations[3]}也为我们提供了不同的观察视角。");
                break;
        }

        sb.AppendLine();
        sb.AppendLine("总结来说，理解一个事物需要多维度的联想与思考。希望这个回答对你有所帮助。");

        return sb.ToString();
    }

    private string DetectIntent(string input)
    {
        if (input.Contains('?') || input.Contains('？') || input.Contains("吗") || input.Contains("为什么") || input.Contains("怎么"))
            return "疑问";
        if (input.Contains("请") || input.Contains("帮") || input.Contains("推荐") || input.Contains("告诉我"))
            return "请求";
        if (input.Contains("开心") || input.Contains("难过") || input.Contains("焦虑") || input.Contains("累") || input.Contains("心情"))
            return "情感";
        return "陈述";
    }

    private static string Truncate(string s, int maxLen)
        => s.Length <= maxLen ? s : s[..maxLen] + "...";
}
