using System.Collections.ObjectModel;
using System.Windows.Threading;
using WenChat5.Models;

namespace WenChat5.Services;

/// <summary>
/// 想象服务：大脑会自己往脑海画面里"添加物体"（水杯、笔记本、台灯……），
/// 这些物体和当前思绪相关，并且会随记忆一起保存，重启后仍在画面里。
/// </summary>
public class ImaginationService
{
    private static readonly (ObjectKind Kind, string Name, string[] Concepts)[] Templates =
    {
        (ObjectKind.Laptop, "笔记本电脑", new[] { "代码", "工作", "开发", "编程", "实现", "算法" }),
        (ObjectKind.Phone, "手机", new[] { "消息", "沟通", "客户", "电话", "邮件" }),
        (ObjectKind.Clock, "时钟", new[] { "时间", "计划", "日报", "进度", "日程" }),
        (ObjectKind.Book, "书", new[] { "学习", "阅读", "知识", "文档" }),
        (ObjectKind.Cup, "水杯", new[] { "会议", "午餐", "咖啡", "喝", "休息" }),
        (ObjectKind.Plant, "盆栽", new[] { "家", "自然", "办公室", "花" }),
        (ObjectKind.Lamp, "台灯", new[] { "家", "夜", "灯", "阅读" }),
        (ObjectKind.Chair, "椅子", new[] { "会议", "办公室", "休息", "坐" })
    };

    private readonly Random _random = new();
    private DispatcherTimer? _timer;

    public ObservableCollection<ImaginedObject> Objects { get; } = new();

    /// <summary>画面里最多保留多少个想象物体（太旧的会被新的替换）。</summary>
    public int MaxObjects { get; set; } = 10;

    public event EventHandler<ImaginedObject>? ObjectImagined;

    public void Start(TimeSpan? interval = null)
    {
        if (_timer != null) return;

        _timer = new DispatcherTimer { Interval = interval ?? TimeSpan.FromSeconds(4.5) };
        _timer.Tick += (_, _) => Imagine(null);
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
    }

    /// <summary>凭空想出一个物体并放进脑海画面。</summary>
    public ImaginedObject Imagine(string? concept)
    {
        var (kind, name) = Pick(concept);

        var obj = new ImaginedObject
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Kind = kind,
            Name = name,
            X = 0.12 + _random.NextDouble() * 0.76,
            Y = 0.48 + _random.NextDouble() * 0.40,
            Scale = 0.75 + _random.NextDouble() * 0.55,
            Rotation = (_random.NextDouble() - 0.5) * 8,
            Phase = _random.NextDouble() * Math.PI * 2,
            Concept = concept ?? string.Empty,
            CreatedAt = DateTime.Now
        };

        Objects.Add(obj);
        while (Objects.Count > MaxObjects) Objects.RemoveAt(0);

        ObjectImagined?.Invoke(this, obj);
        return obj;
    }

    /// <summary>从记忆里恢复上次想象出的物体。</summary>
    public void Restore(IEnumerable<ImaginedObject> objects)
    {
        Objects.Clear();
        foreach (var obj in objects)
        {
            if (obj == null || string.IsNullOrWhiteSpace(obj.Name)) continue;
            Objects.Add(obj);
        }
        while (Objects.Count > MaxObjects) Objects.RemoveAt(0);
    }

    public IReadOnlyList<ImaginedObject> Snapshot() => Objects.ToList();

    private (ObjectKind Kind, string Name) Pick(string? concept)
    {
        if (!string.IsNullOrWhiteSpace(concept))
        {
            var matches = new List<(ObjectKind Kind, string Name)>();
            foreach (var (kind, name, concepts) in Templates)
            {
                foreach (var key in concepts)
                {
                    if (!concept.Contains(key, StringComparison.Ordinal)) continue;
                    matches.Add((kind, name));
                    break;
                }
            }

            if (matches.Count > 0)
                return matches[_random.Next(matches.Count)];
        }

        var t = Templates[_random.Next(Templates.Length)];
        return (t.Kind, t.Name);
    }
}
