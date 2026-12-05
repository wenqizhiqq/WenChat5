using System.IO;
using System.Windows.Threading;

namespace WenChat5.Services;

/// <summary>
/// 脑海画面服务：把思考的概念映射到大量真实生活图片和3D模型，
/// 并像人眼一样随时间不断流动切换画面。
/// </summary>
public class MindImageService
{
    private readonly string _imageDir;
    private readonly string _modelDir;
    private readonly Dictionary<string, List<string>> _imagesByTopic = new();
    private readonly List<string> _allImages = new();
    private readonly List<string> _allModels = new();
    private readonly Random _random = new();
    private readonly DispatcherTimer _flowTimer;
    private int _flowIndex;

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

    public bool HasImages => _allImages.Count > 0;
    public bool HasModels => _allModels.Count > 0;
    public int ImageCount => _allImages.Count;
    public int ModelCount => _allModels.Count;

    public event EventHandler? FlowChanged;

    public MindImageService()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        _imageDir = Path.Combine(baseDir, "Assets", "Images");
        _modelDir = Path.Combine(baseDir, "Assets", "Models");

        LoadImages();
        LoadModels();

        // 人眼流动：每1.2秒自动切换画面，像思考时脑海不断闪过不同景象
        _flowTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _flowTimer.Tick += (_, _) =>
        {
            if (_allImages.Count > 1)
            {
                _flowIndex = (_flowIndex + 1) % _allImages.Count;
                FlowChanged?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    private void LoadImages()
    {
        if (!Directory.Exists(_imageDir)) return;
        foreach (var file in Directory.GetFiles(_imageDir, "*.jpg"))
        {
            _allImages.Add(file);
            var name = Path.GetFileNameWithoutExtension(file);
            var topic = name.Split('_')[0];
            if (!_imagesByTopic.TryGetValue(topic, out var list))
                _imagesByTopic[topic] = list = new List<string>();
            list.Add(file);
        }
    }

    private void LoadModels()
    {
        if (!Directory.Exists(_modelDir)) return;
        _allModels.AddRange(Directory.GetFiles(_modelDir, "*.obj"));
    }

    public void StartFlow() => _flowTimer.Start();

    /// <summary>当前流动到的画面（自动不断变化）</summary>
    public string? CurrentFlowImage => _allImages.Count > 0 ? _allImages[_flowIndex] : null;

    /// <summary>根据概念词获取一张匹配的真实图片（同主题多张随机）</summary>
    public string? GetImageFor(string word)
    {
        if (_allImages.Count == 0) return null;

        foreach (var (key, topics) in TopicMap)
        {
            if (!word.Contains(key)) continue;
            foreach (var topic in topics)
            {
                if (_imagesByTopic.TryGetValue(topic, out var list) && list.Count > 0)
                    return list[_random.Next(list.Count)];
            }
        }
        return _allImages[_random.Next(_allImages.Count)];
    }

    /// <summary>获取3D模型（自动轮换）</summary>
    public string? GetModelFor(string word)
    {
        if (_allModels.Count == 0) return null;
        if (word.Contains("人") || word.Contains("家") || word.Contains("朋友") || word.Contains("心情"))
        {
            // 人物类优先人物模型
            var humans = _allModels.Where(m => m.Contains("male") || m.Contains("female")).ToList();
            if (humans.Count > 0) return humans[_random.Next(humans.Count)];
        }
        return _allModels[_random.Next(_allModels.Count)];
    }

    public string? GetNextModel()
    {
        if (_allModels.Count == 0) return null;
        return _allModels[_random.Next(_allModels.Count)];
    }
}
