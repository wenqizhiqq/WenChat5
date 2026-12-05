using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WenChat5.Services;

namespace WenChat5.Controls;

public partial class SimulationPanel : UserControl
{
    private SimulationService? _service;
    private readonly DispatcherTimer _renderTimer;

    public SimulationPanel()
    {
        InitializeComponent();
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _renderTimer.Tick += (_, _) => RenderAll();
        Loaded += (_, _) => _renderTimer.Start();
        Unloaded += (_, _) => _renderTimer.Stop();
    }

    public void Bind(SimulationService service) => _service = service;

    private void RenderAll()
    {
        DrawImageSimulation();
        Draw3DSimulation();
        DrawTimeSimulation();
    }

    private static Color TypeColor(Models.NodeType type) => type switch
    {
        Models.NodeType.Input => Color.FromRgb(21, 101, 192),
        Models.NodeType.Association => Color.FromRgb(106, 27, 154),
        Models.NodeType.Output => Color.FromRgb(198, 83, 0),
        Models.NodeType.Sentence => Color.FromRgb(21, 101, 192),
        _ => Color.FromRgb(46, 125, 50)
    };

    // ---------- 图像仿真：神经元激活热力图 ----------
    private void DrawImageSimulation()
    {
        var w = ImageCanvas.ActualWidth;
        var h = ImageCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        ImageCanvas.Children.Clear();

        var nodes = _service?.SimNodes;
        if (nodes == null) return;

        foreach (var node in nodes.Take(30))
        {
            var x = (node.X / 1500.0) * w;
            var y = (node.Y / 800.0) * h;
            var a = Math.Max(0.1, node.Activation);
            var color = TypeColor(node.Type);
            var radius = 3 + a * 8;

            var brush = new RadialGradientBrush(
                Color.FromArgb((byte)(200 * a + 30), color.R, color.G, color.B),
                Color.FromArgb(0, color.R, color.G, color.B));
            var dot = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = brush };
            Canvas.SetLeft(dot, x - radius);
            Canvas.SetTop(dot, y - radius);
            ImageCanvas.Children.Add(dot);
        }
    }

    // ---------- 3D仿真：三维节点投影 ----------
    private void Draw3DSimulation()
    {
        var w = Canvas3D.ActualWidth;
        var h = Canvas3D.ActualHeight;
        if (w <= 0 || h <= 0) return;
        Canvas3D.Children.Clear();

        var nodes = _service?.SimNodes;
        if (nodes == null) return;

        var angle = System.Environment.TickCount / 2000.0;
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        var points = new List<(double x, double y, double depth, double act, Models.NodeType type)>();

        foreach (var node in nodes.Take(30))
        {
            var px = node.X - 750;
            var pz = node.Z;
            var rx = px * cos - pz * sin;
            var rz = px * sin + pz * cos;
            var sx = w / 2 + rx * 0.22;
            var sy = h / 2 + (node.Y - 400) * 0.18;
            points.Add((sx, sy, rz, node.Activation, node.Type));
        }

        foreach (var p in points.OrderBy(p => p.depth))
        {
            var r = 2 + p.act * 5 + (p.depth + 250) / 250.0;
            var color = TypeColor(p.type);
            var dot = new Ellipse
            {
                Width = r * 2, Height = r * 2,
                Fill = new SolidColorBrush(Color.FromArgb((byte)(180 * p.act + 40), color.R, color.G, color.B))
            };
            Canvas.SetLeft(dot, p.x - r);
            Canvas.SetTop(dot, p.y - r);
            Canvas3D.Children.Add(dot);
        }
    }

    // ---------- 时间仿真：激活度时间序列波形 ----------
    private void DrawTimeSimulation()
    {
        var w = TimeCanvas.ActualWidth;
        var h = TimeCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        TimeCanvas.Children.Clear();

        // 网格线
        for (int i = 1; i < 4; i++)
        {
            var y = h * i / 4;
            TimeCanvas.Children.Add(new Line
            {
                X1 = 0, Y1 = y, X2 = w, Y2 = y,
                Stroke = new SolidColorBrush(Color.FromRgb(220, 228, 240)), StrokeThickness = 0.5
            });
        }

        var history = _service?.ActivationHistory;
        if (history == null || history.Count < 2) return;

        var points = new PointCollection();
        for (int i = 0; i < history.Count; i++)
        {
            var x = (double)i / 120 * w;
            var y = h - history[i] * h * 0.85 - 4;
            points.Add(new Point(x, y));
        }
        TimeCanvas.Children.Add(new Polyline
        {
            Points = points,
            Stroke = new SolidColorBrush(Color.FromRgb(21, 101, 192)),
            StrokeThickness = 2
        });
    }
}
