using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WenChat5.Models;

namespace WenChat5.Controls;

public class BrainCanvas : FrameworkElement
{
    public static readonly DependencyProperty ConnectionsProperty = DependencyProperty.Register(
        nameof(Connections), typeof(ObservableCollection<BrainConnection>), typeof(BrainCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty NodesProperty = DependencyProperty.Register(
        nameof(Nodes), typeof(ObservableCollection<BrainNode>), typeof(BrainCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(
        nameof(ShowGrid), typeof(bool), typeof(BrainCanvas),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public ObservableCollection<BrainConnection>? Connections
    {
        get => (ObservableCollection<BrainConnection>?)GetValue(ConnectionsProperty);
        set => SetValue(ConnectionsProperty, value);
    }

    public ObservableCollection<BrainNode>? Nodes
    {
        get => (ObservableCollection<BrainNode>?)GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public bool ShowGrid
    {
        get => (bool)GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    private readonly DispatcherTimer _renderTimer;
    private readonly Dictionary<string, BrainNode> _nodeMap = new();

    public BrainCanvas()
    {
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _renderTimer.Tick += (_, _) => InvalidateVisual();
        _renderTimer.Start();
        Loaded += (_, _) => _renderTimer.Start();
        Unloaded += (_, _) => _renderTimer.Stop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        if (ShowGrid)
            DrawBackground(dc, width, height);

        _nodeMap.Clear();
        if (Nodes != null)
            foreach (var node in Nodes)
                _nodeMap[node.Id] = node;

        if (Connections != null)
        {
            foreach (var conn in Connections)
                DrawConnection(dc, conn);

            foreach (var conn in Connections)
                DrawFlowParticle(dc, conn);
        }

        DrawPhaseLabels(dc, width, height);
    }

    private void DrawBackground(DrawingContext dc, double width, double height)
    {
        var bgBrush = new LinearGradientBrush(
            Color.FromRgb(255, 255, 255),
            Color.FromRgb(247, 249, 252),
            new Point(0, 0), new Point(1, 1));
        dc.DrawRectangle(bgBrush, null, new Rect(0, 0, width, height));

        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(60, 150, 170, 200)), 0.5);
        var gridSize = 40;
        for (int x = 0; x < width; x += gridSize)
            dc.DrawLine(gridPen, new Point(x, 0), new Point(x, height));
        for (int y = 0; y < height; y += gridSize)
            dc.DrawLine(gridPen, new Point(0, y), new Point(width, y));

        var glowBrush = new RadialGradientBrush(
            Color.FromArgb(20, 21, 101, 192),
            Color.FromArgb(0, 21, 101, 192))
        {
            Center = new Point(0.25, 0.5),
            RadiusX = 0.35,
            RadiusY = 0.6
        };
        dc.DrawRectangle(glowBrush, null, new Rect(0, 0, width * 0.5, height));

        var glowBrush2 = new RadialGradientBrush(
            Color.FromArgb(18, 106, 27, 154),
            Color.FromArgb(0, 106, 27, 154))
        {
            Center = new Point(0.65, 0.5),
            RadiusX = 0.3,
            RadiusY = 0.6
        };
        dc.DrawRectangle(glowBrush2, null, new Rect(width * 0.35, 0, width * 0.65, height));
    }

    private void DrawConnection(DrawingContext dc, BrainConnection conn)
    {
        if (!_nodeMap.TryGetValue(conn.SourceId, out var source)) return;
        if (!_nodeMap.TryGetValue(conn.TargetId, out var target)) return;

        var start = new Point(source.X, source.Y);
        var end = new Point(target.X, target.Y);
        var activation = conn.Activation;

        if (activation < 0.03) return;

        // 按关系类型区分颜色：同义=蓝紫醒目，语义相近=橙色，其他=深蓝
        var alpha = (byte)(110 + activation * 140);
        var (r, g, b, width) = conn.Kind switch
        {
            "同义关系" => ((byte)106, (byte)27, (byte)154, 2.0 + activation * 1.5),
            "语义相近" => ((byte)198, (byte)83, (byte)0, 1.8 + activation * 1.2),
            "同类关系" => ((byte)46, (byte)125, (byte)50, 1.5 + activation * 1.0),
            _ => ((byte)70, (byte)100, (byte)160, 1.2 + activation * 1.0)
        };
        var brush = new SolidColorBrush(Color.FromArgb(alpha, r, g, b));
        var pen = new Pen(brush, width);

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var controlX = start.X + dx * 0.45;
        var controlY = start.Y + dy * 0.15 + Math.Sin(conn.FlowPosition * Math.PI * 2) * 8;
        var control = new Point(controlX, controlY);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.QuadraticBezierTo(control, end, true, true);
        }

        dc.DrawGeometry(null, pen, geometry);
    }

    private void DrawFlowParticle(DrawingContext dc, BrainConnection conn)
    {
        if (conn.Activation < 0.35) return;
        if (!_nodeMap.TryGetValue(conn.SourceId, out var source)) return;
        if (!_nodeMap.TryGetValue(conn.TargetId, out var target)) return;

        var start = new Point(source.X, source.Y);
        var end = new Point(target.X, target.Y);
        var control = new Point(
            start.X + (end.X - start.X) * 0.45,
            start.Y + (end.Y - start.Y) * 0.15);

        var t = conn.FlowPosition;
        var pos = QuadraticBezier(start, control, end, t);

        var radius = 2 + conn.Activation * 2.5;
        var color = conn.Activation > 0.7
            ? Color.FromArgb(255, 198, 83, 0)
            : Color.FromArgb(230, 21, 101, 192);

        var glow = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B));
        dc.DrawEllipse(glow, null, pos, radius * 2.5, radius * 2.5);
        dc.DrawEllipse(new SolidColorBrush(color), null, pos, radius, radius);
    }

    private static Point QuadraticBezier(Point p0, Point p1, Point p2, double t)
    {
        var u = 1 - t;
        return new Point(
            u * u * p0.X + 2 * u * t * p1.X + t * t * p2.X,
            u * u * p0.Y + 2 * u * t * p1.Y + t * t * p2.Y);
    }

    private void DrawPhaseLabels(DrawingContext dc, double width, double height)
    {
        var labels = new[]
        {
            ("输入层", width * 0.09, "#1565C0"),
            ("联想层", width * 0.5, "#6A1B9A"),
            ("输出层", width * 0.91, "#C65300")
        };

        var typeface = new Typeface("Microsoft YaHei");
        foreach (var (text, x, colorHex) in labels)
        {
            var textBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
            textBrush.Opacity = 0.75;

            var formatted = new FormattedText(
                text,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                13,
                textBrush,
                1.0);

            dc.DrawText(formatted, new Point(x - formatted.Width / 2, height - 28));

            var lineY = height - 10;
            var lineBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
            lineBrush.Opacity = 0.15;
            var pen = new Pen(lineBrush, 1);
            dc.DrawLine(pen, new Point(x - 35, lineY), new Point(x + 35, lineY));
        }
    }
}
