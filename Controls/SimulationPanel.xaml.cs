using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using WenChat5.Models;
using WenChat5.Services;

namespace WenChat5.Controls;

public partial class SimulationPanel : UserControl
{
    private SimulationService? _service;
    private ImaginationService? _imagination;

    private readonly MindSceneRenderer _renderer = new();

    // 图像：约每 0.9 秒生成一张新画面（帧间隔大于淡入时长，避免闪烁）
    private readonly DispatcherTimer _sceneTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    // 时间轴：5 次/秒增量更新（只移动指针、光带、进度，不重建元素）
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    // 3D：25fps 旋转
    private readonly DispatcherTimer _spinTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    // 3D：每 6 秒检查一次是否需要换形态
    private readonly DispatcherTimer _morphTimer = new() { Interval = TimeSpan.FromSeconds(6) };

    private readonly AxisAngleRotation3D _rotY = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D _rotX = new(new Vector3D(1, 0, 0), -14);

    private int _frame;
    private bool _frontIsA = true;
    private double _spin;
    private string _lastConcept = string.Empty;
    private DateTime _lastMorph = DateTime.MinValue;
    private DateTime _lastSceneRender = DateTime.MinValue;
    private ObjectKind _lastKind;
    private bool _hasKind;

    // 思绪标签缓存：一个 tick 里会问好几次，不必每次都排序
    private DateTime _labelsAt = DateTime.MinValue;
    private List<string>? _labelsCache;

    // 两次重绘之间的最小间隔，防止思绪频繁变化导致画面闪
    private const int SceneMinIntervalMs = 800;

    // ---------- 时间轴缓存元素（避免每次重建 UI 元素） ----------

    private const double TimelinePad = 14;
    private bool _timelineBuilt;
    private double _timelineWidth;
    private double _timelineHeight;

    private Rectangle? _progressRect;
    private Rectangle? _elapsedRect;
    private Rectangle? _sweepRect;
    private Line? _pointerLine;
    private Ellipse? _halo;
    private TextBlock? _clockText;
    private TextBlock? _headText;
    private TextBlock? _pctText;
    private TextBlock? _linkText;

    private readonly List<Ellipse> _taskDots = new();
    private readonly List<Ellipse> _taskRings = new();
    private readonly List<TextBlock> _taskLabels = new();
    private readonly List<double> _taskX = new();

    private static readonly Brush DotBrush = Frozen(Color.FromRgb(21, 101, 192));
    private static readonly Brush NowBrush = Frozen(Color.FromRgb(198, 83, 0));
    private static readonly Brush RelatedBrush = Frozen(Color.FromRgb(106, 27, 154));
    private static readonly Brush HaloBrush = Frozen(Color.FromArgb(48, 198, 83, 0));
    private static readonly Brush ElapsedBrush = Frozen(Color.FromArgb(70, 198, 83, 0));
    private static readonly Brush RingBrush = Frozen(Color.FromArgb(40, 106, 27, 154));
    private static readonly Brush MutedBrush = Frozen(Color.FromRgb(140, 154, 178));
    private static readonly Brush TextBrush = Frozen(Color.FromRgb(26, 35, 50));
    private static readonly Brush TickBrush = Frozen(Color.FromRgb(168, 183, 205));
    private static readonly Brush TickTextBrush = Frozen(Color.FromRgb(140, 154, 178));
    private static readonly Brush TrackBrush = Frozen(Color.FromRgb(226, 233, 243));

    public SimulationPanel()
    {
        InitializeComponent();

        ModelVisual.Transform = new Transform3DGroup
        {
            Children =
            {
                new RotateTransform3D(_rotX),
                new RotateTransform3D(_rotY)
            }
        };

        _sceneTimer.Tick += (_, _) => RenderScene();
        _clockTimer.Tick += (_, _) => OnClockTick();
        _spinTimer.Tick += (_, _) => Spin();
        _morphTimer.Tick += (_, _) => MorphModel();

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) StartTimers();
            else StopTimers();
        };
    }

    public void Bind(SimulationService service, ImaginationService imagination)
    {
        _service = service;

        if (_imagination != null)
        {
            _imagination.ObjectImagined -= OnObjectImagined;
            _imagination.ObjectForgotten -= OnObjectForgotten;
        }
        _imagination = imagination;
        _imagination.ObjectImagined += OnObjectImagined;
        _imagination.ObjectForgotten += OnObjectForgotten;

        // 记忆里没有物体时，先让大脑自己想象一个
        if (_imagination.Objects.Count == 0)
            _imagination.Imagine(CurrentConcept());

        _lastMorph = DateTime.MinValue;
        RenderScene();
        MorphModel(force: true);
    }

    private void OnObjectImagined(object? sender, ImaginedObject obj)
    {
        // 新物体出现：画面更新，3D 换成这个真实物体
        RenderScene();
        MorphModel(force: true);
    }

    private void OnObjectForgotten(object? sender, ImaginedObject obj)
    {
        // 想不起来的东西就不该再画在画面里，3D 也回落到当前思绪的形态
        RenderScene();
        MorphModel(force: true);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RenderScene();
        MorphModel(force: true);
        DrawTimeLine();
        StartTimers();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => StopTimers();

    private void StartTimers()
    {
        if (!IsLoaded) return;
        _sceneTimer.Start();
        _clockTimer.Start();
        _spinTimer.Start();
        _morphTimer.Start();
    }

    private void StopTimers()
    {
        _sceneTimer.Stop();
        _clockTimer.Stop();
        _spinTimer.Stop();
        _morphTimer.Stop();
    }

    // ---------- 思绪（与中间大脑画布同源） ----------

    private List<string> TopLabels()
    {
        // 250ms 内复用同一份结果：思绪本身不会比这更快地变
        var now = DateTime.Now;
        if (_labelsCache != null && (now - _labelsAt).TotalMilliseconds < 250) return _labelsCache;
        _labelsAt = now;

        var nodes = _service?.SimNodes;
        _labelsCache = nodes == null || nodes.Count == 0
            ? new List<string>()
            : nodes.OrderByDescending(n => n.Activation)
                   .Select(n => n.Label)
                   .Where(l => !string.IsNullOrWhiteSpace(l))
                   .Take(3)
                   .ToList();

        return _labelsCache;
    }

    private string CurrentConcept()
    {
        var labels = TopLabels();
        return labels.Count > 0 ? labels[0] : "工作";
    }

    private string ThoughtContext()
    {
        var labels = TopLabels();
        return labels.Count > 0 ? string.Join(" ", labels) : "工作";
    }

    private void OnClockTick()
    {
        DrawTimeLine();

        var concept = CurrentConcept();
        if (concept == _lastConcept) return;

        _lastConcept = concept;
        ConceptText.Text = $"当前思绪 · 「{concept}」";

        // 想到什么，画面和 3D 跟上（重绘受最小间隔保护，避免闪烁）
        RenderScene();
        MorphModel();
    }

    // ---------- 图像仿真 ----------

    private void RenderScene()
    {
        // 思绪变化比画面刷新快得多，这里限流：间隔太近就跳过，防止一闪一闪
        var now = DateTime.Now;
        if ((now - _lastSceneRender).TotalMilliseconds < SceneMinIntervalMs) return;
        _lastSceneRender = now;

        var w = (int)Math.Round(ImageHost.ActualWidth);
        var h = (int)Math.Round(ImageHost.ActualHeight);
        if (w < 80 || h < 60)
        {
            w = 420;
            h = 260;
        }

        var concept = CurrentConcept();
        var bitmap = _renderer.Render(w, h, concept, ThoughtContext(), _imagination?.Objects);
        _frame++;

        var incoming = _frontIsA ? ImageB : ImageA;
        var outgoing = _frontIsA ? ImageA : ImageB;
        _frontIsA = !_frontIsA;

        incoming.BeginAnimation(OpacityProperty, null);
        incoming.Opacity = 0;
        incoming.Source = bitmap;

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(600))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        fade.Completed += (_, _) =>
        {
            outgoing.BeginAnimation(OpacityProperty, null);
            outgoing.Opacity = 0;
            outgoing.Source = null;
        };
        incoming.BeginAnimation(OpacityProperty, fade);

        FrameText.Text = $"LIVE · 第 {_frame} 帧";

        var objectCount = _imagination?.Objects.Count ?? 0;
        ImageCaption.Text = objectCount > 0
            ? $"眼见 · 想到「{concept}」· 脑内物体 {objectCount}"
            : $"眼见 · 想到「{concept}」";
    }

    // ---------- 3D 仿真 ----------

    private void Spin()
    {
        _spin += 1.1;
        _rotY.Angle = _spin % 360;
        _rotX.Angle = -14 + 10 * Math.Sin(_spin * 0.017);
    }

    private void MorphModel(bool force = false)
    {
        var concept = CurrentConcept();

        // 优先显示大脑刚刚想象出的那个真实物体（水杯/椅子/笔记本…）
        var imagined = _imagination?.Objects.LastOrDefault();
        var kind = imagined?.Kind ?? Object3DFactory.KindFor(concept);

        // 形态没变就不重建，避免 3D 频繁跳变
        if (!force && _hasKind && kind == _lastKind) return;
        if (force && (DateTime.Now - _lastMorph).TotalSeconds < 4) return;
        if (!force && (DateTime.Now - _lastMorph).TotalSeconds < 8) return;

        _lastMorph = DateTime.Now;
        _lastKind = kind;
        _hasKind = true;

        var model = Object3DFactory.CreateCached(kind, concept, out var shapeName);
        ModelVisual.Content = model;

        ModelCaption.Text = imagined != null
            ? $"3D · {shapeName} · 想到「{concept}」"
            : $"3D · {shapeName}";
    }

    // ---------- 时间仿真 ----------

    private void DrawTimeLine()
    {
        var w = TimeCanvas.ActualWidth;
        var h = TimeCanvas.ActualHeight;
        if (w < 60 || h < 60) return;

        if (!_timelineBuilt || Math.Abs(w - _timelineWidth) > 0.5 || Math.Abs(h - _timelineHeight) > 0.5)
            BuildTimeLine(w, h);

        UpdateTimeLine(w, h);
    }

    /// <summary>只在尺寸变化时构建一次静态元素，之后只更新位置与文字。</summary>
    private void BuildTimeLine(double w, double h)
    {
        TimeCanvas.Children.Clear();
        _taskDots.Clear();
        _taskRings.Clear();
        _taskLabels.Clear();
        _taskX.Clear();

        _timelineBuilt = true;
        _timelineWidth = w;
        _timelineHeight = h;

        var usable = Math.Max(20, w - TimelinePad * 2);
        var axisY = h * 0.50;
        var span = WorkDayPlanner.DayEnd - WorkDayPlanner.DayStart;

        var track = new Rectangle
        {
            Width = usable,
            Height = 4,
            RadiusX = 2,
            RadiusY = 2,
            Fill = TrackBrush
        };
        Canvas.SetLeft(track, TimelinePad);
        Canvas.SetTop(track, axisY - 2);
        TimeCanvas.Children.Add(track);

        var progressFill = new LinearGradientBrush(
            Color.FromRgb(21, 101, 192), Color.FromRgb(106, 27, 154), 0);
        progressFill.Freeze();

        _progressRect = new Rectangle
        {
            Width = 2,
            Height = 4,
            RadiusX = 2,
            RadiusY = 2,
            Fill = progressFill
        };
        Canvas.SetLeft(_progressRect, TimelinePad);
        Canvas.SetTop(_progressRect, axisY - 2);
        TimeCanvas.Children.Add(_progressRect);

        _elapsedRect = new Rectangle
        {
            Width = 0,
            Height = 9,
            RadiusX = 4.5,
            RadiusY = 4.5,
            Fill = ElapsedBrush,
            Visibility = Visibility.Collapsed
        };
        Canvas.SetTop(_elapsedRect, axisY - 4.5);
        TimeCanvas.Children.Add(_elapsedRect);

        // 整点刻度（偶数小时标数字）
        for (var hour = (int)WorkDayPlanner.DayStart; hour <= (int)WorkDayPlanner.DayEnd; hour++)
        {
            var x = TimelinePad + (hour - WorkDayPlanner.DayStart) / span * usable;

            TimeCanvas.Children.Add(new Line
            {
                X1 = x,
                Y1 = axisY - 5,
                X2 = x,
                Y2 = axisY + 5,
                Stroke = TickBrush,
                StrokeThickness = 1
            });

            if (hour % 2 != 0) continue;

            var tick = new TextBlock
            {
                Text = hour.ToString(),
                FontSize = 9,
                Foreground = TickTextBrush
            };
            Canvas.SetLeft(tick, x - 5);
            Canvas.SetTop(tick, axisY - 22);
            TimeCanvas.Children.Add(tick);
        }

        // 任务点与标签（元素复用，不重建）
        var tasks = WorkDayPlanner.Tasks;
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            var x = TimelinePad + (task.Hour - WorkDayPlanner.DayStart) / span * usable;
            _taskX.Add(x);

            var ring = new Ellipse
            {
                Width = 0,
                Height = 0,
                Fill = RingBrush,
                Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(ring, x);
            Canvas.SetTop(ring, axisY);
            TimeCanvas.Children.Add(ring);
            _taskRings.Add(ring);

            var dot = new Ellipse { Width = 7, Height = 7, Fill = DotBrush };
            Canvas.SetLeft(dot, x - 3.5);
            Canvas.SetTop(dot, axisY - 3.5);
            TimeCanvas.Children.Add(dot);
            _taskDots.Add(dot);

            var label = new TextBlock
            {
                Text = task.Label,
                FontSize = 9.5,
                Foreground = DotBrush
            };
            Canvas.SetLeft(label, Math.Min(x - 14, w - TimelinePad - 30));
            Canvas.SetTop(label, axisY + 10 + i % 2 * 21);
            TimeCanvas.Children.Add(label);
            _taskLabels.Add(label);
        }

        // 流动光带
        var sweepBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5)
        };
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 0));
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120, 120, 180, 255), 0.5));
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 1));
        sweepBrush.Freeze();

        _sweepRect = new Rectangle
        {
            Width = Math.Max(40, usable * 0.22),
            Height = 12,
            RadiusX = 6,
            RadiusY = 6,
            Fill = sweepBrush
        };
        Canvas.SetTop(_sweepRect, axisY - 6);
        TimeCanvas.Children.Add(_sweepRect);

        _halo = new Ellipse { Width = 0, Height = 0, Fill = HaloBrush };
        TimeCanvas.Children.Add(_halo);

        _pointerLine = new Line
        {
            Y1 = 22,
            Y2 = axisY - 3,
            Stroke = NowBrush,
            StrokeThickness = 2
        };
        TimeCanvas.Children.Add(_pointerLine);

        _headText = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextBrush,
            MaxWidth = Math.Max(60, w * 0.62),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(_headText, TimelinePad);
        Canvas.SetTop(_headText, 3);
        TimeCanvas.Children.Add(_headText);

        _clockText = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = NowBrush,
            Width = 52,
            TextAlignment = TextAlignment.Right
        };
        Canvas.SetLeft(_clockText, w - TimelinePad - 52);
        Canvas.SetTop(_clockText, 3);
        TimeCanvas.Children.Add(_clockText);

        _pctText = new TextBlock
        {
            FontSize = 9.5,
            Foreground = MutedBrush
        };
        Canvas.SetLeft(_pctText, TimelinePad);
        Canvas.SetTop(_pctText, 21);
        TimeCanvas.Children.Add(_pctText);

        _linkText = new TextBlock
        {
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = RelatedBrush,
            MaxWidth = usable,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(_linkText, TimelinePad);
        Canvas.SetTop(_linkText, h - 16);
        TimeCanvas.Children.Add(_linkText);
    }

    private void UpdateTimeLine(double w, double h)
    {
        var usable = Math.Max(20, w - TimelinePad * 2);
        var axisY = h * 0.50;
        var span = WorkDayPlanner.DayEnd - WorkDayPlanner.DayStart;

        var now = DateTime.Now;
        var hourNow = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        var clampedHour = Math.Clamp(hourNow, WorkDayPlanner.DayStart, WorkDayPlanner.DayEnd);
        var curX = TimelinePad + (clampedHour - WorkDayPlanner.DayStart) / span * usable;

        var concept = CurrentConcept();
        var related = WorkDayPlanner.RelatedTask(concept) ?? WorkDayPlanner.RelatedTask(ThoughtContext());
        var current = WorkDayPlanner.CurrentTask(now);

        if (_progressRect != null)
            _progressRect.Width = Math.Max(2, curX - TimelinePad);

        if (_elapsedRect != null)
        {
            if (current.HasValue)
            {
                var startX = TimelinePad + (current.Value.Hour - WorkDayPlanner.DayStart) / span * usable;
                var width = curX - startX;
                _elapsedRect.Visibility = width > 1 ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(_elapsedRect, startX);
                _elapsedRect.Width = Math.Max(0, width);
            }
            else
            {
                _elapsedRect.Visibility = Visibility.Collapsed;
            }
        }

        var tasks = WorkDayPlanner.Tasks;
        var pulse = 4.8 + 0.8 * Math.Abs(Math.Sin(_spin * 0.08));
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            var isNow = current.HasValue && current.Value.Hour == task.Hour;
            var isRelated = related.HasValue && related.Value.Label == task.Label;

            var r = isRelated ? 5.6 : isNow ? pulse : 3.4;
            var x = _taskX[i];

            var dot = _taskDots[i];
            dot.Width = r * 2;
            dot.Height = r * 2;
            Canvas.SetLeft(dot, x - r);
            Canvas.SetTop(dot, axisY - r);
            dot.Fill = isRelated ? RelatedBrush : isNow ? NowBrush : DotBrush;

            var ring = _taskRings[i];
            if (isRelated)
            {
                ring.Visibility = Visibility.Visible;
                ring.Width = r * 4;
                ring.Height = r * 4;
                Canvas.SetLeft(ring, x - r * 2);
                Canvas.SetTop(ring, axisY - r * 2);
            }
            else if (ring.Visibility != Visibility.Collapsed)
            {
                ring.Visibility = Visibility.Collapsed;
            }

            var label = _taskLabels[i];
            label.Foreground = isRelated ? RelatedBrush : isNow ? NowBrush : DotBrush;
            var weight = isNow || isRelated ? FontWeights.Bold : FontWeights.Normal;
            if (label.FontWeight != weight) label.FontWeight = weight;
        }

        // 光带扫过
        if (_sweepRect != null)
        {
            var sweepPhase = DateTime.Now.TimeOfDay.TotalSeconds % 5.0 / 5.0;
            var sweepWidth = _sweepRect.Width;
            Canvas.SetLeft(_sweepRect, TimelinePad + (usable + sweepWidth) * sweepPhase - sweepWidth);
        }

        // 指针光晕
        var haloSize = 3.5 + 1.6 * Math.Abs(Math.Sin(_spin * 0.06));
        if (_halo != null)
        {
            _halo.Width = haloSize * 4;
            _halo.Height = haloSize * 4;
            Canvas.SetLeft(_halo, curX - haloSize * 2);
            Canvas.SetTop(_halo, axisY - haloSize * 2);
        }

        if (_pointerLine != null)
        {
            _pointerLine.X1 = curX;
            _pointerLine.X2 = curX;
        }

        var status = WorkDayPlanner.StatusText(now);
        var headline = status switch
        {
            "未上班" => "未上班 · 还没开始今天的工作",
            "已下班" => "已下班 · 今天的工作结束了",
            _ => "此刻 · " + status
        };

        SetText(_clockText, now.ToString("HH:mm:ss"));
        SetText(_headText, headline);
        SetText(_pctText, $"工作进度 {Math.Round(WorkDayPlanner.Progress(now))}%");

        if (_linkText != null)
        {
            SetText(_linkText, related.HasValue
                ? $"在想「{concept}」→ 关联任务：{related.Value.Label} {related.Value.Hour:00}:00"
                : $"在想「{concept}」→ 暂时没有对应的今日任务");
            _linkText.Foreground = related.HasValue ? RelatedBrush : MutedBrush;
        }

        SetText(TimeCaption, $"{now:HH:mm} · {status}");
    }

    /// <summary>文字没变就不要重新排版（200ms 一次，无效重排攒起来也会卡）。</summary>
    private static void SetText(TextBlock? block, string text)
    {
        if (block != null && !string.Equals(block.Text, text, StringComparison.Ordinal))
            block.Text = text;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
