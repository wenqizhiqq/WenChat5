namespace WenChat5.Models;

/// <summary>大脑自己想象出来的物体种类。</summary>
public enum ObjectKind
{
    Cup,
    Laptop,
    Lamp,
    Plant,
    Book,
    Phone,
    Clock,
    Chair
}

/// <summary>
/// 大脑自发想象并"放进"脑海画面的物体。这些物体像记忆一样会被保存，
/// 重启软件后仍然出现在画面里。
/// </summary>
public class ImaginedObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public ObjectKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>画面中的相对位置（0~1）。</summary>
    public double X { get; set; } = 0.5;
    public double Y { get; set; } = 0.7;

    /// <summary>相对大小。</summary>
    public double Scale { get; set; } = 1.0;
    public double Rotation { get; set; }
    public double Phase { get; set; }

    /// <summary>想象出这个物体时正在想的概念。</summary>
    public string Concept { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
