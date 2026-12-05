using System.IO;
using System.Text.Json;
using WenChat5.Models;

namespace WenChat5.Services;

/// <summary>一个记忆节点（可序列化，不含画刷等界面对象）。</summary>
public class BrainNodeRecord
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public NodeType Type { get; set; }
    public double BaseX { get; set; }
    public double BaseY { get; set; }
    public double Radius { get; set; } = 18;
    public double Activation { get; set; }
    public double PhaseOffset { get; set; }
    public double WaveAmplitude { get; set; } = 8;
    public double WaveSpeed { get; set; } = 1;
    public DateTime CreatedAt { get; set; }
    public DateTime LastActivated { get; set; }

    public static BrainNodeRecord From(BrainNode node) => new()
    {
        Id = node.Id,
        Label = node.Label,
        Type = node.Type,
        BaseX = node.BaseX,
        BaseY = node.BaseY,
        Radius = node.Radius,
        Activation = node.Activation,
        PhaseOffset = node.PhaseOffset,
        WaveAmplitude = node.WaveAmplitude,
        WaveSpeed = node.WaveSpeed,
        CreatedAt = node.CreatedAt,
        LastActivated = node.LastActivated
    };

    public BrainNode ToNode() => new()
    {
        Id = string.IsNullOrWhiteSpace(Id) ? Guid.NewGuid().ToString("N")[..8] : Id,
        Label = Label,
        Type = Type,
        X = BaseX,
        Y = BaseY,
        BaseX = BaseX,
        BaseY = BaseY,
        Radius = Radius <= 0 ? 18 : Radius,
        Activation = Activation,
        PhaseOffset = PhaseOffset,
        WaveAmplitude = WaveAmplitude <= 0 ? 8 : WaveAmplitude,
        WaveSpeed = WaveSpeed <= 0 ? 1 : WaveSpeed,
        CreatedAt = CreatedAt == default ? DateTime.Now : CreatedAt,
        LastActivated = LastActivated == default ? DateTime.Now : LastActivated
    };
}

/// <summary>一条记忆连线。</summary>
public class BrainConnectionRecord
{
    public string SourceId { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public double Weight { get; set; } = 0.5;
    public string Kind { get; set; } = "关联";
    public double Activation { get; set; } = 0.1;

    public static BrainConnectionRecord From(BrainConnection connection) => new()
    {
        SourceId = connection.SourceId,
        TargetId = connection.TargetId,
        Weight = connection.Weight,
        Kind = connection.Kind,
        Activation = connection.Activation
    };

    public BrainConnection ToConnection() => new()
    {
        SourceId = SourceId,
        TargetId = TargetId,
        Weight = Weight,
        Kind = Kind,
        Activation = Activation
    };
}

/// <summary>一次完整的大脑记忆快照。</summary>
public class BrainMemorySnapshot
{
    public DateTime SavedAt { get; set; } = DateTime.Now;
    public string LastInput { get; set; } = string.Empty;
    public List<BrainNodeRecord> Nodes { get; set; } = new();
    public List<BrainConnectionRecord> Connections { get; set; } = new();
    public List<ImaginedObject> Objects { get; set; } = new();
}

/// <summary>
/// 长期记忆：把大脑的节点、连线、想象出的物体写到本地 JSON，
/// 重启软件后读回来，实现"回忆上次想过的东西"。
/// </summary>
public class BrainMemoryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string FilePath { get; }

    public BrainMemoryStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WenChat5", "brain_memory.json");
    }

    public bool Exists => File.Exists(FilePath);

    /// <summary>读取记忆；没有记忆或文件损坏时返回 null。</summary>
    public BrainMemorySnapshot? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;

            var json = File.ReadAllText(FilePath);
            if (string.IsNullOrWhiteSpace(json)) return null;

            var snapshot = JsonSerializer.Deserialize<BrainMemorySnapshot>(json, Options);
            if (snapshot == null || snapshot.Nodes.Count == 0) return null;

            snapshot.Objects ??= new List<ImaginedObject>();
            snapshot.Connections ??= new List<BrainConnectionRecord>();
            return snapshot;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>写入记忆（先写临时文件再替换，避免写一半损坏）。</summary>
    public bool Save(BrainMemorySnapshot snapshot)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(snapshot, Options);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch
        {
            // 删除失败不影响运行
        }
    }
}
