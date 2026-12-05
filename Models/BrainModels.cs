using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace WenChat5.Models;

public enum NodeType
{
    Input,
    Association,
    Output,
    Memory,
    Sentence
}

public class BrainNode : INotifyPropertyChanged
{
    private string _label = string.Empty;
    private double _x;
    private double _y;
    private double _activation;
    private double _radius = 18;
    private NodeType _type;
    private bool _isPulsing;
    private double _phaseOffset;
    private double _baseX;
    private double _baseY;
    private double _waveAmplitude = 8;
    private double _waveSpeed = 1.0;
    private DateTime _createdAt;
    private DateTime _lastActivated;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    public string Label
    {
        get => _label;
        set { _label = value; OnPropertyChanged(); }
    }

    public double X
    {
        get => _x;
        set { _x = value; OnPropertyChanged(); }
    }

    public double Y
    {
        get => _y;
        set { _y = value; OnPropertyChanged(); }
    }

    public double BaseX
    {
        get => _baseX;
        set => _baseX = value;
    }

    public double BaseY
    {
        get => _baseY;
        set => _baseY = value;
    }

    public double WaveAmplitude
    {
        get => _waveAmplitude;
        set => _waveAmplitude = value;
    }

    public double WaveSpeed
    {
        get => _waveSpeed;
        set => _waveSpeed = value;
    }

    public double Activation
    {
        get => _activation;
        set
        {
            _activation = Math.Clamp(value, 0, 1);
            OnPropertyChanged();
            OnPropertyChanged(nameof(NodeColor));
            OnPropertyChanged(nameof(Scale));
            OnPropertyChanged(nameof(Opacity));
        }
    }

    public double Radius
    {
        get => _radius;
        set { _radius = value; OnPropertyChanged(); }
    }

    public NodeType Type
    {
        get => _type;
        set
        {
            _type = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NodeColor));
            OnPropertyChanged(nameof(GlowColor));
        }
    }

    public bool IsPulsing
    {
        get => _isPulsing;
        set { _isPulsing = value; OnPropertyChanged(); }
    }

    public double PhaseOffset
    {
        get => _phaseOffset;
        set { _phaseOffset = value; OnPropertyChanged(); }
    }

    public DateTime CreatedAt
    {
        get => _createdAt;
        set => _createdAt = value;
    }

    public DateTime LastActivated
    {
        get => _lastActivated;
        set => _lastActivated = value;
    }

    public Brush NodeColor
    {
        get
        {
            var baseColor = Type switch
            {
                NodeType.Input => Color.FromRgb(21, 101, 192),
                NodeType.Association => Color.FromRgb(106, 27, 154),
                NodeType.Output => Color.FromRgb(198, 83, 0),
                NodeType.Memory => Color.FromRgb(46, 125, 50),
                NodeType.Sentence => Color.FromRgb(21, 101, 192),
                _ => Color.FromRgb(120, 120, 120)
            };

            var intensity = (byte)(150 + Activation * 105);
            var r = (byte)(baseColor.R * intensity / 255);
            var g = (byte)(baseColor.G * intensity / 255);
            var b = (byte)(baseColor.B * intensity / 255);
            return new SolidColorBrush(Color.FromArgb(255, r, g, b));
        }
    }

    public Color GlowColor => Type switch
    {
        NodeType.Input => Color.FromRgb(21, 101, 192),
        NodeType.Association => Color.FromRgb(106, 27, 154),
        NodeType.Output => Color.FromRgb(198, 83, 0),
        NodeType.Memory => Color.FromRgb(46, 125, 50),
        NodeType.Sentence => Color.FromRgb(21, 101, 192),
        _ => Colors.Gray
    };

    public double Scale => 0.9 + Activation * 0.25;

    public double Opacity => 0.75 + Activation * 0.25;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class BrainConnection : INotifyPropertyChanged
{
    private double _activation;
    private double _flowPosition;

    public string SourceId { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public double Weight { get; set; } = 0.5;
    public string Kind { get; set; } = "关联";

    public double Activation
    {
        get => _activation;
        set
        {
            _activation = Math.Clamp(value, 0, 1);
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineColor));
            OnPropertyChanged(nameof(LineOpacity));
        }
    }

    public double FlowPosition
    {
        get => _flowPosition;
        set { _flowPosition = value; OnPropertyChanged(); }
    }

    public Brush LineColor
    {
        get
        {
            var alpha = (byte)(60 + Activation * 180);
            if (Activation > 0.6)
                return new SolidColorBrush(Color.FromArgb(alpha, 198, 83, 0));
            return new SolidColorBrush(Color.FromArgb(alpha, 100, 130, 180));
        }
    }

    public double LineOpacity => 0.15 + Activation * 0.85;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class ThoughtStep
{
    public DateTime Time { get; set; }
    public string Phase { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Color { get; set; } = "#1565C0";
}
