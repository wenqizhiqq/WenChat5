using System.Text;
using System.Text.RegularExpressions;
using WenChat5.Models;

namespace WenChat5.Services;

public class ChatService
{
    private readonly KnowledgeGraphService _graph;
    private readonly AssociationEngine _engine = new();
    private static readonly Random Random = new();
    private readonly Dictionary<string, int> _lastPick = new();

    public ChatService(KnowledgeGraphService graph)
    {
        _graph = graph;
    }

    public List<ThinkingStep> BuildThinkingSteps(string input)
    {
        var steps = new List<ThinkingStep>();
        var intent = DetectIntent(input);
        var keywords = ExtractKeywords(input);

        steps.Add(new ThinkingStep
        {
            Icon = "1",
            Title = "先看看你说了什么",
            Content = $"嗯，你提到的是「{Truncate(input, 24)}」，看起来是想{GetIntentLabel(intent)}。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "2",
            Title = "想想相关的词",
            Content = keywords.Count > 0
                ? $"脑子里冒出几个相关的词：{string.Join("、", keywords)}。"
                : "这句话比较口语化，我按语气来理解。"
        });

        var assoc = keywords.Count > 0 ? GetAssociations(keywords[0]) : new List<string>();
        steps.Add(new ThinkingStep
        {
            Icon = "3",
            Title = "顺着联想往下走",
            Content = assoc.Count > 0
                ? $"又联想到{string.Join("、", assoc.Take(4))}，感觉能串起来。"
                : "再往深想想它背后的意思。"
        });

        steps.Add(new ThinkingStep
        {
            Icon = "4",
            Title = "准备回答",
            Content = $"大致有思路了，用简单的话回应你关于{keywords.FirstOrDefault() ?? "这件事"}的问题。"
        });

        return steps;
    }

    public string BuildAnswer(string input)
    {
        var text = input.Trim();
        var intent = DetectIntent(text);
        var keywords = ExtractKeywords(text);

        return intent switch
        {
            "问候" => GreetingReply(),
            "感谢" => Pick(new[] { "不客气呀，有事随时找我～", "别客气，能帮到你就好。", "嘿嘿，你太客气啦。" }),
            "告别" => Pick(new[] { "好嘞，回头聊～", "拜拜，随时来找我呀。", "晚安，好好休息！" }),
            "情绪" => EmotionReply(text, keywords),
            "提问" => QuestionReply(text, keywords),
            "求助" => HelpReply(text, keywords),
            "闲聊" => ChitchatReply(text),
            _ => StatementReply(text, keywords)
        };
    }

    // ---------- 意图识别 ----------
    private string DetectIntent(string text)
    {
        if (Regex.IsMatch(text, @"^(你好|您好|hi|hello|嗨|哈喽|早上好|晚上好)[！!。~\s]*$", RegexOptions.IgnoreCase))
            return "问候";
        if (Regex.IsMatch(text, @"(谢谢|感谢|多谢|thanks)", RegexOptions.IgnoreCase))
            return "感谢";
        if (Regex.IsMatch(text, @"(再见|拜拜|bye|晚安|走了|下次聊)", RegexOptions.IgnoreCase))
            return "告别";
        if (Regex.IsMatch(text, @"(失恋|分手|暗恋|被甩)"))
            return "情绪";
        if (Regex.IsMatch(text, @"(讲讲|说说|聊聊|介绍一下)"))
            return "求助";
        if (Regex.IsMatch(text, @"(难过|不开心|心情不好|焦虑|累|烦|沮丧|失落|压力|失眠|痛苦|哭|emo|开心|高兴|愉快|兴奋|心情好)"))
            return "情绪";
        if (Regex.IsMatch(text, @"(帮|推荐|告诉我|给我|能不能|可以吗|我想|帮我|请问)"))
            return "求助";
        if (text.EndsWith("?") || text.EndsWith("？") || Regex.IsMatch(text, @"^(什么|为什么|怎么|如何|哪|谁|吗|呢|是不是)"))
            return "提问";
        if (Regex.IsMatch(text, @"^(哈哈|呵呵|嘿嘿|嗯|哦|好|ok|随便|无聊)", RegexOptions.IgnoreCase))
            return "闲聊";
        return "陈述";
    }

    private string GetIntentLabel(string intent) => intent switch
    {
        "问候" => "打个招呼",
        "感谢" => "表示感谢",
        "告别" => "说再见",
        "情绪" => "聊聊心情",
        "提问" => "问个问题",
        "求助" => "让我帮忙",
        "闲聊" => "随便聊聊",
        _ => "说件事"
    };

    // ---------- 关键词提取（只用完整词，不拆单字） ----------
    private List<string> ExtractKeywords(string text)
    {
        var result = new List<string>();

        var stopWords = new[] { "你能", "我能", "我们", "你们", "他们", "什么", "为什么", "怎么", "如何", "这个", "那个", "可以", "一下", "现在", "已经", "会下", "会不", "是不是", "有没有" };

        // 内置分词优先（能识别"人工智能"这类完整概念）
        foreach (var w in _engine.Segment(text))
            if (w.Length >= 2 && !result.Contains(w) && !stopWords.Contains(w))
                result.Add(w);

        // 兜底：从图谱中找任意完整词命中（2字以上，且未被已有词覆盖）
        var graphWords = _graph.Graph.Nodes
            .Where(n => n.Word.Length >= 2 && text.Contains(n.Word) && !result.Any(r => r.Contains(n.Word) || n.Word.Contains(r)))
            .OrderByDescending(n => n.Word.Length)
            .Take(5)
            .Select(n => n.Word);
        foreach (var w in graphWords)
            if (!result.Contains(w))
                result.Add(w);

        // 最后兜底：去掉问句套话后，取2字中文词组
        if (result.Count == 0)
        {
            var cleaned = Regex.Replace(text, @"(为什么|是什么|什么是|怎么|如何|可以|这个|那个|我想|你是|我的|你的|帮我|请问|一下|的|了|吗|呢|啊|呀|吧|我|你|他|她|今天|明天|昨天|会下|会不会|真的|really)", " ");
            var chunks = Regex.Matches(cleaned, @"[\u4e00-\u9fa5]{2}")
                .Select(m => m.Value)
                .Where(w => !new[] { "什么", "为什", "怎么", "如何", "可以", "这个", "那个", "我想", "你是", "你能", "我能", "我的", "你的", "帮我" }.Contains(w))
                .Take(2);
            result.AddRange(chunks);
        }

        return result.Take(3).ToList();
    }

    private List<string> GetAssociations(string word)
    {
        if (_graph.IsLoaded)
        {
            // 在图谱中精确找到该词节点，取真实邻居
            var idx = _graph.Graph.Nodes.FindIndex(n => n.Word == word);
            if (idx >= 0)
            {
                var neighbors = _graph.GetNeighbors(idx, 12)
                    .Where(r => r.Node.Word.Length >= 2 && r.Node.Word != word && r.Score >= 0.3)
                    .Where(r => r.Relation != "共享语素")  // 过滤掉仅因共享字而关联的噪声
                    .Select(r => r.Node.Word)
                    .Distinct()
                    .Take(5)
                    .ToList();
                if (neighbors.Count >= 2) return neighbors;
            }
        }
        // 图谱里没好邻居时返回空，让回复更自然（不硬塞通用概念）
        return new List<string>();
    }

    // ---------- 各种意图的回复 ----------
    private string GreetingReply()
    {
        var replies = new[]
        {
            "你好呀～今天怎么样？",
            "嗨！有什么想聊的尽管说。",
            "你好，我在这儿呢，想问什么？"
        };
        return Pick(replies);
    }

    private string EmotionReply(string text, List<string> keywords)
    {
        var negative = Regex.IsMatch(text, @"(难过|不开心|心情不好|焦虑|累|烦|沮丧|失落|压力|失眠|痛苦|哭|emo|失恋|分手|被甩)");
        if (negative)
        {
            var replies = new[]
            {
                "听起来你现在状态不太好。能说说是遇到什么事了吗？我听着呢。",
                "抱抱你。心情不好的时候确实难受，想聊聊是什么让你这样吗？",
                "嗯，这种感觉挺熬人的。别憋着，跟我说说？"
            };
            return Pick(replies);
        }

        var positive = new[]
        {
            "哈哈，听你这么说我也挺开心的！是遇到什么好事了？",
            "哎哟，这听起来心情不错呀，分享分享？",
            "真好，这种时候最值得记下来。发生什么了？"
        };
        return Pick(positive);
    }

    private string QuestionReply(string text, List<string> keywords)
    {
        if (keywords.Count == 0)
        {
            var generic = new[]
            {
                "这个问题挺有意思的，不过我手头这本语料里没直接对上。你能再具体说说你想知道哪方面吗？",
                "嗯，我想再确认一下——你具体想问的是哪一块？说细点我好帮你捋捋。"
            };
            return Pick(generic);
        }

        var topic = keywords[0];
        var assoc = GetAssociations(topic);

        if (assoc.Count == 0)
        {
            var plain = new[]
            {
                $"你问的是「{topic}」对吧？这块我手头资料不多，你能说具体点想了解哪方面吗？",
                $"嗯，关于{topic}我还真得想想。你可以先说说你已经知道的部分，我帮你往下捋。"
            };
            return Pick(plain);
        }

        var pairs = ViewGraphPairs(topic, assoc);
        var replies = new[]
        {
            $"你是想问「{topic}」吧？简单说，它跟{pairs}这些概念挨得比较近。你更想了解哪一块？",
            $"关于{topic}，我的理解是它和{pairs}关系挺紧密的。你是从哪个角度想起这个问题的？",
            $"嗯，{topic}这个话题可以从{pairs}几个方向看。你想先聊哪个？"
        };
        return Pick(replies);
    }

    private string HelpReply(string text, List<string> keywords)
    {
        var topic = keywords.FirstOrDefault();
        if (topic == null || Regex.IsMatch(text, @"^(讲讲|说说|聊聊|介绍一下)"))
        {
            var generic = new[]
            {
                $"好呀，{topic ?? "这个"}你想听哪方面？我从我知道的给你说说。",
                $"行，这块我知道一些，你想先听哪部分？"
            };
            return Pick(generic);
        }

        var assoc = GetAssociations(topic);
        if (assoc.Count == 0)
            return Pick(new[]
            {
                $"好，关于{topic}我先听听你的想法，你目前是怎么考虑的？",
                $"嗯，{topic}这块我们可以一起捋捋，你先说说是碰到什么情况了？"
            });

        var pairs = ViewGraphPairs(topic, assoc);
        var replies = new[]
        {
            $"关于{topic}，我可以从{pairs}这些角度帮你理一理。你先说说现在是什么情况？",
            $"好，{topic}这块我大概能帮上忙。它和{pairs}都沾边，你想从哪开始？"
        };
        return Pick(replies);
    }

    private string ChitchatReply(string text)
    {
        if (Regex.IsMatch(text, @"^(哈哈|呵呵|嘿嘿|haha)", RegexOptions.IgnoreCase))
            return Pick(new[] { "笑什么这么开心，带我一个呗～", "哈哈，什么好事？", "看你挺高兴的，说说？" });
        return Pick(new[]
        {
            "嗯，我在呢。想聊点什么？",
            "不急，慢慢说，我听着。",
            "好呀，你想聊啥？"
        });
    }

    private string StatementReply(string text, List<string> keywords)
    {
        if (keywords.Count == 0)
            return Pick(new[]
            {
                "嗯，我听懂了。然后呢？",
                "是这样啊，我还挺想知道你为什么这么想。",
                "明白，你继续说。"
            });

        var topic = keywords[0];
        var assoc = GetAssociations(topic);
        if (assoc.Count == 0)
            return Pick(new[]
            {
                $"嗯，说到{topic}，你是怎么看待它的？",
                $"我get到了，关于{topic}你有什么想法？",
                $"{topic}这个挺有意思的，你继续说？"
            });

        var pairs = ViewGraphPairs(topic, assoc);
        var replies = new[]
        {
            $"说到{topic}，我会想到{pairs}这些。你是怎么看待它的？",
            $"嗯，{topic}确实挺值得聊的，它和{pairs}都有联系。你的想法呢？",
            $"我get到了，关于{topic}我还联想到{pairs}。你想往深了聊吗？"
        };
        return Pick(replies);
    }

    private string ViewGraphPairs(string topic, List<string> assoc)
    {
        if (assoc.Count == 0) return "不少相关的东西";
        if (assoc.Count == 1) return assoc[0];
        if (assoc.Count == 2) return $"{assoc[0]}、{assoc[1]}";
        return $"{assoc[0]}、{assoc[1]}，还有{assoc[2]}";
    }

    private string Pick(string[] options)
    {
        if (options.Length == 1) return options[0];
        var key = string.Join("|", options);
        var idx = Random.Next(options.Length);
        if (_lastPick.TryGetValue(key, out var last) && last == idx)
            idx = (idx + 1) % options.Length;  // 不和上次一样
        _lastPick[key] = idx;
        return options[idx];
    }

    private static string Truncate(string s, int maxLen)
        => s.Length <= maxLen ? s : s[..maxLen] + "...";
}
