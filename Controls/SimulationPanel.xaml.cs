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
    private readonly DispatcherTimer _modelTimer;
    private string? _lastImagePath;
    private int _modelIndex;

    // 全天家庭时间计划（详细日程）
    private static readonly (int hour, string label)[] FamilySchedule =
    {
        (6, "起床"), (7, "洗漱"), (8, "早餐"), (9, "送孩子"),
        (10, "家务"), (11, "买菜"), (12, "午餐"), (13, "午休"),
        (14, "工作"), (15, "学习"), (16, "接孩子"), (17, "辅导作业"),
        (18, "晚餐"), (19, "散步"), (20, "陪伴"), (21, "阅读"),
        (22, "洗漱"), (23, "休息")
    };

    public SimulationPanel()
    {
        InitializeComponent();
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _renderTimer.Tick += (_, _) => RenderAll();
        _modelTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _modelTimer.Tick += (_, _) => LoadNextModel();
        Loaded += (_, _) => { _renderTimer.Start(); _modelTimer.Start(); };
        Unloaded += (_, _) => { _renderTimer.Stop(); _modelTimer.Stop(); };
    }

    public void Bind(SimulationService service, MindImageService mind)
    {
        _service = service;
        _mind = mind;
        mind.FlowChanged += (_, _) => ShowFlowImage();
        mind.StartFlow();
        LoadNextModel();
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

        var top = nodes.OrderByDescending(n => n.Activation).FirstOrDefault();
        if (top == null) return;

        var path = _mind.GetImageFor(top.Label);
        if (path == null || path == _lastImagePath) return;
        _lastImagePath = path;
        ShowImage(path, $"想到「{top.Label}」· 脑海浮现的画面");
    }

    private void ShowFlowImage()
    {
        if (_mind == null) return;
        var path = _mind.CurrentFlowImage;
        if (path == null || path == _lastImagePath) return;
        _lastImagePath = path;
        var nodes = _service?.SimNodes;
        var word = nodes?.OrderByDescending(n => n.Activation).FirstOrDefault()?.Label ?? "生活";
        ShowImage(path, $"眼见流动 · 「{word}」引发联想");
    }

    private void ShowImage(string path, string caption)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            MindImage.Source = bitmap;
            ImageCaption.Text = caption;
        }
        catch { }
    }

    private void LoadNextModel()
    {
        if (_mind == null || !_mind.HasModels) return;
        var path = _mind.GetNextModel();
        if (path == null) return;

        try
        {
            var color = (_modelIndex % 3) switch
            {
                0 => Color.FromRgb(106, 27, 154),
                1 => Color.FromRgb(21, 101, 192),
                _ => Color.FromRgb(198, 83, 0)
            };
            var material = new DiffuseMaterial(new SolidColorBrush(color));
            var model = ObjModelLoader.Load(path, material, scale: 0.008);
            if (model != null)
                ModelVisual.Content = model;
            _modelIndex++;
        }
        catch { }
    }

    private void DrawTimeLine()
    {
        var w = TimeCanvas.ActualWidth;
        var h = TimeCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        TimeCanvas.Children.Clear();

        var padL = 14.0;
        var padR = 14.0;
        var axisY = h * 0.35;
        var usable = w - padL - padR;

        // 时间轴线
        TimeCanvas.Children.Add(new Line
        {
            X1 = padL, Y1 = axisY, X2 = w - padR, Y2 = axisY,
            Stroke = new SolidColorBrush(Color.FromRgb(180, 195, 215)), StrokeThickness = 2
        });

        // 刻度
        for (int hour = 0; hour <= 24; hour += 2)
        {
            var x = padL + (hour / 24.0) * usable;
            TimeCanvas.Children.Add(new Line
            {
                X1 = x, Y1 = axisY - 4, X2 = x, Y2 = axisY + 4,
                Stroke = new SolidColorBrush(Color.FromRgb(150, 170, 195)), StrokeThickness = 1
            });
            var tick = new TextBlock { Text = hour.ToString(), FontSize = 9, Foreground = new SolidColorBrush(Color.FromRgb(130, 145, 170)) };
            Canvas.SetLeft(tick, x - 6);
            Canvas.SetTop(tick, axisY - 20);
            TimeCanvas.Children.Add(tick);
        }

        // 日程节点（两行交替避免重叠）
        for (int i = 0; i < FamilySchedule.Length; i++)
        {
            var (hour, label) = FamilySchedule[i];
            var x = padL + (hour / 24.0) * usable;
            var dot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(21, 101, 192)) };
            Canvas.SetLeft(dot, x - 4);
            Canvas.SetTop(dot, axisY - 4);
            TimeCanvas.Children.Add(dot);

            var text = new TextBlock { Text = label, FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(91, 103, 128)) };
            Canvas.SetLeft(text, x - 16);
            Canvas.SetTop(text, axisY + 10 + (i % 2) * 24);
            TimeCanvas.Children.Add(text);
        }

        // 当前时间指针（真实时间）
        var now = DateTime.Now;
        var curHour = now.Hour + now.Minute / 60.0;
        var curX = padL + (curHour / 24.0) * usable;
        TimeCanvas.Children.Add(new Line
        {
            X1 = curX, Y1 = 4, X2 = curX, Y2 = axisY - 4,
            Stroke = new SolidColorBrush(Color.FromRgb(198, 83, 0)), StrokeThickness = 3
        });
        var nowText = new TextBlock
        {
            Text = now.ToString("HH:mm"),
            FontSize = 11, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(198, 83, 0))
        };
        Canvas.SetLeft(nowText, curX - 18);
        Canvas.SetTop(nowText, 0);
        TimeCanvas.Children.Add(nowText);
    }
}
