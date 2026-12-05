using System.IO;

namespace WenChat5.Services;

/// <summary>
/// 脑海画面服务：把思考的概念映射到真实生活图片和3D模型。
/// </summary>
public class MindImageService
{
    private readonly string _imageDir;
    private readonly string _modelDir;
    private readonly string[] _allImages;
    private readonly string[] _allModels;
    private readonly Random _random = new();

    // 概念关键词 → 图片主题映射
    private static readonly Dictionary<string, string[]> TopicMap = new()
    {
        ["家庭"] = new[] { "family", "home" },
        ["家"] = new[] { "home", "family" },
        ["亲人"] = new[] { "family", "friend" },
        ["朋友"] = new[] { "friend", "family" },
        ["吃"] = new[] { "food" },
        ["食物"] = new[] { "food" },
        ["饭"] = new[] { "food" },
        ["自然"] = new[] { "nature", "tree", "flower" },
        ["天气"] = new[] { "sunset", "nature" },
        ["天空"] = new[] { "sunset" },
        ["海"] = new[] { "ocean" },
        ["树"] = new[] { "tree", "nature" },
        ["花"] = new[] { "flower" },
        ["猫"] = new[] { "cat" },
        ["城市"] = new[] { "city" },
        ["书"] = new[] { "book" },
        ["学习"] = new[] { "book" },
        ["阅读"] = new[] { "book" },
        ["太阳"] = new[] { "sunset" },
        ["阳光"] = new[] { "sunset" },
        ["心情"] = new[] { "sunset", "nature", "family" },
        ["快乐"] = new[] { "family", "friend", "sunset" },
        ["幸福"] = new[] { "family", "home" },
        ["回忆"] = new[] { "home", "family", "book" },
        ["人"] = new[] { "family", "friend" },
    };

    public MindImageService()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        _imageDir = Path.Combine(baseDir, "Assets", "Images");
        _modelDir = Path.Combine(baseDir, "Assets", "Models");
        _allImages = Directory.Exists(_imageDir)
            ? Directory.GetFiles(_imageDir, "*.jpg")
            : Array.Empty<string>();
        _allModels = Directory.Exists(_modelDir)
            ? Directory.GetFiles(_modelDir, "*.obj")
            : Array.Empty<string>();
    }

    public bool HasImages => _allImages.Length > 0;
    public bool HasModels => _allModels.Length > 0;

    /// <summary>根据概念词获取脑海浮现的真实图片路径</summary>
    public string? GetImageFor(string word)
    {
        if (_allImages.Length == 0) return null;

        foreach (var (key, topics) in TopicMap)
        {
            if (!word.Contains(key)) continue;
            foreach (var topic in topics)
            {
                var match = _allImages.FirstOrDefault(p =>
                    string.Equals(Path.GetFileNameWithoutExtension(p), topic, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match;
            }
        }
        // 没匹配就随机给一张真实生活照
        return _allImages[_random.Next(_allImages.Length)];
    }

    /// <summary>获取3D模型路径（人物模型代表思考中的人）</summary>
    public string? GetModelFor(string word)
    {
        if (_allModels.Length == 0) return null;
        // 情感/人物类概念用人物模型
        if (word.Contains("人") || word.Contains("家") || word.Contains("朋友") || word.Contains("心情"))
            return _allModels[_random.Next(_allModels.Length)];
        return _allModels[0];
    }
}
