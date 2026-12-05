using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using WenChat5.Services;

namespace WenChat5.Controls;

public partial class SimulationPanel : UserControl
{
    private SimulationService? _service;
    private MindImageService? _mind;
    private readonly DispatcherTimer _renderTimer;
    private string? _lastImageWord;

    // 家庭一天作息时间线
    private static readonly (int hour, string label)[] FamilySchedule =
    {
        (7, "起床"), (8, "早餐"), (9, "工作"), (12, "午餐"),
        (14, "学习"), (18, "晚餐"), (20, "陪伴"), (22, "休息")
    };

    public SimulationPanel()
    {
        InitializeComponent();
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _renderTimer.Tick += (_, _) => RenderAll();
        Loaded += (_, _) => _renderTimer.Start();
        Unloaded += (_, _) => _renderTimer.Stop();
    }

    public void Bind(SimulationService service, MindImageService mind)
    {
        _service = service;
        _mind = mind;
        Load3DModel();
    }

    private void RenderAll()
    {
        UpdateMindImage();
        DrawTimeLine();
    }

    private void UpdateMindImage()
    {
        if (_mind == null || !_mind.HasImages) return;
        var nodes = _service?.SimNodes;
        if (nodes == null || nodes.Count == 0) return;

        // 取当前激活度最高的概念作为"脑海浮现的画面"
        var top = nodes.OrderByDescending(n => n.Activation).FirstOrDefault();
        if (top == null) return;

        var word = top.Label;
        if (_lastImageWord == word) return;
        _lastImageWord = word;

        var imagePath = _mind.GetImageFor(word);
        if (imagePath == null) return;

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(imagePath);
            bitmap.EndInit();
            MindImage.Source = bitmap;
            ImageCaption.Text = $"想到「{word}」时浮现的画面";
        }
        catch { }
    }

    private void Load3DModel()
    {
        if (_mind == null || !_mind.HasModels) return;
        var path = _mind.GetModelFor("人");
        if (path == null) return;

        try
        {
            var material = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(106, 27, 154)));
            var model = ObjModelLoader.Load(path, material, scale: 0.012);
            if (model != null)
                ModelVisual.Content = model;
        }
        catch { }
    }

    private void DrawTimeLine()
    {
        var w = TimeCanvas.ActualWidth;
        var h = TimeCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        TimeCanvas.Children.Clear();

        var padL = 10.0;
        var padR = 10.0;
        var axisY = h * 0.55;
        var usable = w - padL - padR;

        // 时间轴线
        TimeCanvas.Children.Add(new System.Windows.Shapes.Line
        {
            X1 = padL, Y1 = axisY, X2 = w - padR, Y2 = axisY,
            Stroke = new SolidColorBrush(Color.FromRgb(180, 195, 215)), StrokeThickness = 2
        });

        // 作息节点
        foreach (var (hour, label) in FamilySchedule)
        {
            var x = padL + (hour / 24.0) * usable;
            var dot = new Ellipse
            {
                Width = 8, Height = 8,
                Fill = new SolidColorBrush(Color.FromRgb(21, 101, 192))
            };
            Canvas.SetLeft(dot, x - 4);
            Canvas.SetTop(dot, axisY - 4);
            TimeCanvas.Children.Add(dot);

            var text = new TextBlock
            {
                Text = $"{hour}时 {label}",
                FontSize = 9,
                Foreground = new SolidColorBrush(Color.FromRgb(91, 103, 128))
            };
            Canvas.SetLeft(text, x - 16);
            Canvas.SetTop(text, axisY + 8);
            TimeCanvas.Children.Add(text);
        }

        // 当前时间指针（真实时间）
        var now = DateTime.Now;
        var curHour = now.Hour + now.Minute / 60.0;
        var curX = padL + (curHour / 24.0) * usable;
        TimeCanvas.Children.Add(new System.Windows.Shapes.Line
        {
            X1 = curX, Y1 = 6, X2 = curX, Y2 = axisY - 6,
            Stroke = new SolidColorBrush(Color.FromRgb(198, 83, 0)), StrokeThickness = 2
        });
        var nowText = new TextBlock
        {
            Text = now.ToString("HH:mm"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(198, 83, 0))
        };
        Canvas.SetLeft(nowText, curX - 14);
        Canvas.SetTop(nowText, 0);
        TimeCanvas.Children.Add(nowText);
    }
}
