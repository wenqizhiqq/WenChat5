using System.Text.RegularExpressions;
using WenChat5.Models;

namespace WenChat5.Services;

public class AssociationEngine
{
    private static readonly Dictionary<string, string[]> AssociationDict = new()
    {
        ["天气"] = new[] { "晴朗", "下雨", "温度", "预报", "云层", "风", "季节", "气候" },
        ["心情"] = new[] { "开心", "难过", "平静", "激动", "焦虑", "放松", "喜悦", "忧郁" },
        ["人工智能"] = new[] { "机器学习", "神经网络", "算法", "未来", "机器人", "智能", "数据", "模型" },
        ["学习"] = new[] { "知识", "进步", "成长", "教育", "理解", "记忆", "思考", "探索" },
        ["大脑"] = new[] { "思考", "记忆", "神经元", "记忆", "意识", "逻辑", "联想", "认知" },
        ["思考"] = new[] { "分析", "推理", "联想", "判断", "逻辑", "创意", "理解", "反思" },
        ["朋友"] = new[] { "陪伴", "交流", "信任", "快乐", "支持", "理解", "分享", "时光" },
        ["时间"] = new[] { "过去", "未来", "现在", "流逝", "珍惜", "回忆", "计划", "等待" },
        ["生活"] = new[] { "日常", "经历", "感受", "成长", "美好", "挑战", "节奏", "意义" },
        ["工作"] = new[] { "任务", "目标", "效率", "团队", "压力", "成就", "计划", "协作" },
        ["爱"] = new[] { "温暖", "关怀", "陪伴", "情感", "珍惜", "守护", "甜蜜", "牵挂" },
        ["梦"] = new[] { "幻想", "希望", "理想", "未来", "睡眠", "愿望", "追逐", "现实" },
        ["自然"] = new[] { "树木", "山川", "河流", "天空", "花草", "阳光", "空气", "生态" },
        ["科技"] = new[] { "创新", "发展", "互联网", "数字", "智能", "进步", "未来", "连接" },
        ["音乐"] = new[] { "旋律", "节奏", "声音", "情感", "乐器", "歌唱", "愉悦", "宁静" },
        ["书"] = new[] { "知识", "阅读", "故事", "智慧", "文字", "想象", "学习", "世界" },
        ["旅行"] = new[] { "远方", "风景", "探索", "自由", "回忆", "文化", "脚步", "遇见" },
        ["家"] = new[] { "温暖", "亲人", "归属", "安宁", "回忆", "港湾", "陪伴", "牵挂" },
        ["食物"] = new[] { "味道", "美味", "饥饿", "健康", "烹饪", "分享", "满足", "文化" },
        ["运动"] = new[] { "健康", "活力", "坚持", "挑战", "汗水", "快乐", "身体", "超越" },
        ["春天"] = new[] { "花开", "温暖", "新生", "希望", "微风", "绿意", "生机", "季节" },
        ["夏天"] = new[] { "炎热", "阳光", "海滩", "冰饮", "蝉鸣", "假期", "成长", "活力" },
        ["秋天"] = new[] { "落叶", "凉爽", "收获", "金黄", "思念", "丰收", "秋风", "宁静" },
        ["冬天"] = new[] { "寒冷", "雪花", "温暖", "炉火", "寂静", "回忆", "等待", "纯洁" },
        ["阳光"] = new[] { "温暖", "明亮", "希望", "能量", "阴影", "清晨", "活力", "自然" },
        ["雨"] = new[] { "湿润", "清新", "阴霾", "雨滴", "伞", "雷声", "洗涤", "宁静" },
        ["风"] = new[] { "流动", "自由", "轻柔", "力量", "方向", "变化", "清新", "远方" },
        ["星"] = new[] { "夜空", "闪耀", "梦想", "遥远", "宇宙", "希望", "浪漫", "指引" },
        ["月"] = new[] { "夜晚", "思念", "皎洁", "圆满", "孤独", "宁静", "光影", "时间" },
        ["海"] = new[] { "广阔", "深邃", "波涛", "自由", "宁静", "远方", "蓝色", "梦想" },
        ["山"] = new[] { "高大", "稳固", "攀登", "风景", "宁静", "自然", "挑战", "胸怀" },
        ["路"] = new[] { "方向", "远方", "选择", "行走", "旅程", "未来", "坚持", "相遇" },
        ["光"] = new[] { "明亮", "温暖", "希望", "阴影", "速度", "能量", "清晰", "指引" },
        ["声音"] = new[] { "听觉", "音乐", "噪音", "安静", "回响", "表达", "传达", "振动" },
        ["颜色"] = new[] { "红色", "蓝色", "绿色", "视觉", "多彩", "情感", "艺术", "感知" },
        ["记忆"] = new[] { "过去", "回忆", "遗忘", "储存", "痕迹", "时间", "情感", "印记" },
        ["语言"] = new[] { "表达", "沟通", "文字", "意义", "理解", "交流", "符号", "思维" },
        ["城市"] = new[] { "建筑", "人群", "喧嚣", "机会", "生活", "节奏", "繁华", "孤独" },
        ["孤独"] = new[] { "安静", "思考", "陪伴", "渴望", "自我", "内省", "空虚", "自由" },
        ["幸福"] = new[] { "快乐", "满足", "温暖", "珍惜", "笑容", "平安", "陪伴", "感恩" }
    };

    private static readonly string[] GeneralAssociations =
    {
        "相关概念", "语义网络", "上下文", "特征提取", "注意力", "语义空间",
        "知识图谱", "向量表示", "上下文关联", "模式识别"
    };

    private static readonly string[] OutputTemplates =
    {
        "理解", "分析完成", "生成回应", "语义整合", "推理结果", "综合判断"
    };

    private readonly Random _random = new();

    public List<string> Segment(string input)
    {
        var segments = new List<string>();

        foreach (var key in AssociationDict.Keys.OrderByDescending(k => k.Length))
        {
            var regex = new Regex(Regex.Escape(key));
            var matches = regex.Matches(input);
            foreach (Match match in matches)
            {
                if (!segments.Contains(key))
                    segments.Add(key);
            }
        }

        if (segments.Count == 0)
        {
            var chars = input.Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c)).Select(c => c.ToString()).ToList();
            segments.AddRange(chars.Take(4));
        }

        if (segments.Count == 0)
            segments.Add("输入内容");

        return segments.Take(5).ToList();
    }

    public List<string> GetAssociations(string word, int count = 6)
    {
        if (AssociationDict.TryGetValue(word, out var associations))
            return associations.OrderBy(_ => _random.Next()).Take(count).ToList();

        return GeneralAssociations.OrderBy(_ => _random.Next()).Take(count).ToList();
    }

    public string GetOutputLabel(string input)
    {
        var template = OutputTemplates[_random.Next(OutputTemplates.Length)];
        return $"{template}: \"{Truncate(input, 8)}\"";
    }

    private static string Truncate(string s, int maxLen)
        => s.Length <= maxLen ? s : s[..maxLen] + "...";
}
