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
    // 时间轴：高频刷新，指针连续推进，同时检测思绪变化
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromMilliseconds(160) };
    // 3D：持续旋转
    private readonly DispatcherTimer _spinTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    // 3D：每 6 秒换一个程序化生成的新形体
    private readonly DispatcherTimer _morphTimer = new() { Interval = TimeSpan.FromSeconds(6) };

    private readonly AxisAngleRotation3D _rotY = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D _rotX = new(new Vector3D(1, 0, 0), -14);

    private int _frame;
    private bool _frontIsA = true;
    private int _morphCount;
    private double _spin;
    private string _lastConcept = string.Empty;
    private DateTime _lastMorph = DateTime.MinValue;
    private DateTime _lastSceneRender = DateTime.MinValue;
    private ObjectKind _lastKind;
    private bool _hasKind;

    // 两次重绘之间的最小间隔，防止思绪频繁变化导致画面闪
    private const int SceneMinIntervalMs = 800;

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
    }

    public void Bind(SimulationService service, ImaginationService imagination)
    {
        _service = service;

        if (_imagination != null)
            _imagination.ObjectImagined -= OnObjectImagined;
        _imagination = imagination;
        _imagination.ObjectImagined += OnObjectImagined;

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

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RenderScene();
        MorphModel(force: true);
        DrawTimeLine();

        _sceneTimer.Start();
        _clockTimer.Start();
        _spinTimer.Start();
        _morphTimer.Start();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _sceneTimer.Stop();
        _clockTimer.Stop();
        _spinTimer.Stop();
        _morphTimer.Stop();
    }

    // ---------- 思绪（与中间大脑画布同源） ----------

    private List<string> TopLabels()
    {
        var nodes = _service?.SimNodes;
        if (nodes == null || nodes.Count == 0) return new List<string>();

        return nodes
            .OrderByDescending(n => n.Activation)
            .Select(n => n.Label)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Take(3)
            .ToList();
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

        var model = Object3DFactory.Create(kind, concept, out var shapeName);
        ModelVisual.Content = model;
        _morphCount++;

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

        TimeCanvas.Children.Clear();

        const double padL = 14;
        const double padR = 14;
        var usable = Math.Max(20, w - padL - padR);
        var axisY = h * 0.50;
        var span = WorkDayPlanner.DayEnd - WorkDayPlanner.DayStart;

        var now = DateTime.Now;
        var hourNow = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        var clampedHour = Math.Clamp(hourNow, WorkDayPlanner.DayStart, WorkDayPlanner.DayEnd);
        var curX = padL + (clampedHour - WorkDayPlanner.DayStart) / span * usable;

        var concept = CurrentConcept();
        var related = WorkDayPlanner.RelatedTask(concept) ?? WorkDayPlanner.RelatedTask(ThoughtContext());
        var current = WorkDayPlanner.CurrentTask(now);

        // 轨道
        var track = new Rectangle
        {
            Width = usable,
            Height = 4,
            RadiusX = 2,
            RadiusY = 2,
            Fill = new SolidColorBrush(Color.FromRgb(226, 233, 243))
        };
        Canvas.SetLeft(track, padL);
        Canvas.SetTop(track, axisY - 2);
        TimeCanvas.Children.Add(track);

        // 已过进度
        var progress = new Rectangle
        {
            Width = Math.Max(2, curX - padL),
            Height = 4,
            RadiusX = 2,
            RadiusY = 2,
            Fill = new LinearGradientBrush(
                Color.FromRgb(21, 101, 192), Color.FromRgb(106, 27, 154), 0)
        };
        Canvas.SetLeft(progress, padL);
        Canvas.SetTop(progress, axisY - 2);
        TimeCanvas.Children.Add(progress);

        // 当前任务已经过的时间（橙色进度，随分钟增长）
        if (current.HasValue)
        {
            var startX = padL + (current.Value.Hour - WorkDayPlanner.DayStart) / span * usable;
            var elapsedWidth = curX - startX;
            if (elapsedWidth > 1)
            {
                var elapsedFill = new Rectangle
                {
                    Width = elapsedWidth,
                    Height = 9,
                    RadiusX = 4.5,
                    RadiusY = 4.5,
                    Fill = new SolidColorBrush(Color.FromArgb(70, 198, 83, 0))
                };
                Canvas.SetLeft(elapsedFill, startX);
                Canvas.SetTop(elapsedFill, axisY - 4.5);
                TimeCanvas.Children.Add(elapsedFill);
            }
        }

        // 整点刻度（偶数小时标数字）
        for (var hour = (int)WorkDayPlanner.DayStart; hour <= (int)WorkDayPlanner.DayEnd; hour++)
        {
            var x = padL + (hour - WorkDayPlanner.DayStart) / span * usable;
            TimeCanvas.Children.Add(new Line
            {
                X1 = x, Y1 = axisY - 5, X2 = x, Y2 = axisY + 5,
                Stroke = new SolidColorBrush(Color.FromRgb(168, 183, 205)),
                StrokeThickness = 1
            });

            if (hour % 2 != 0) continue;

            var tick = new TextBlock
            {
                Text = hour.ToString(),
                FontSize = 9,
                Foreground = new SolidColorBrush(Color.FromRgb(140, 154, 178))
            };
            Canvas.SetLeft(tick, x - 5);
            Canvas.SetTop(tick, axisY - 22);
            TimeCanvas.Children.Add(tick);
        }

        // 任务节点（两行交替标签）
        var tasks = WorkDayPlanner.Tasks;
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            var label = task.Label;
            var x = padL + (task.Hour - WorkDayPlanner.DayStart) / span * usable;

            var isNow = current.HasValue && current.Value.Hour == task.Hour;
            var isRelated = related.HasValue && related.Value.Label == label;

            var r = isRelated ? 5.6 : isNow ? 4.8 + 0.8 * Math.Abs(Math.Sin(_spin * 0.08)) : 3.4;
            var fill = isRelated
                ? Color.FromRgb(106, 27, 154)
                : isNow ? Color.FromRgb(198, 83, 0) : Color.FromRgb(21, 101, 192);

            if (isRelated)
            {
                var ring = new Ellipse
                {
                    Width = r * 4,
                    Height = r * 4,
                    Fill = new SolidColorBrush(Color.FromArgb(40, 106, 27, 154))
                };
                Canvas.SetLeft(ring, x - r * 2);
                Canvas.SetTop(ring, axisY - r * 2);
                TimeCanvas.Children.Add(ring);
            }

            var dot = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Fill = new SolidColorBrush(fill)
            };
            Canvas.SetLeft(dot, x - r);
            Canvas.SetTop(dot, axisY - r);
            TimeCanvas.Children.Add(dot);

            var text = new TextBlock
            {
                Text = label,
                FontSize = 9.5,
                FontWeight = isNow || isRelated ? FontWeights.Bold : FontWeights.Normal,
                Foreground = new SolidColorBrush(fill)
            };
            Canvas.SetLeft(text, Math.Min(x - 14, w - padR - 30));
            Canvas.SetTop(text, axisY + 10 + i % 2 * 21);
            TimeCanvas.Children.Add(text);
        }

        // 流动光带：沿时间轴不断扫过，让时间轴一直在动
        var sweepPhase = DateTime.Now.TimeOfDay.TotalSeconds % 5.0 / 5.0;
        var sweepWidth = Math.Max(40, usable * 0.22);
        var sweepBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5)
        };
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 0));
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120, 120, 180, 255), 0.5));
        sweepBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 180, 255), 1));

        var sweep = new Rectangle
        {
            Width = sweepWidth,
            Height = 12,
            RadiusX = 6,
            RadiusY = 6,
            Fill = sweepBrush
        };
        Canvas.SetLeft(sweep, padL + (usable + sweepWidth) * sweepPhase - sweepWidth);
        Canvas.SetTop(sweep, axisY - 6);
        TimeCanvas.Children.Add(sweep);

        // 当前时间指针（脉冲光晕）
        var pulse = 3.5 + 1.6 * Math.Abs(Math.Sin(_spin * 0.06));
        var halo = new Ellipse
        {
            Width = pulse * 4,
            Height = pulse * 4,
            Fill = new SolidColorBrush(Color.FromArgb(48, 198, 83, 0))
        };
        Canvas.SetLeft(halo, curX - pulse * 2);
        Canvas.SetTop(halo, axisY - pulse * 2);
        TimeCanvas.Children.Add(halo);

        TimeCanvas.Children.Add(new Line
        {
            X1 = curX, Y1 = 22, X2 = curX, Y2 = axisY - 3,
            Stroke = new SolidColorBrush(Color.FromRgb(198, 83, 0)),
            StrokeThickness = 2
        });

        // 顶部：此刻在做什么
        var status = WorkDayPlanner.StatusText(now);
        var headline = status switch
        {
            "未上班" => "未上班 · 还没开始今天的工作",
            "已下班" => "已下班 · 今天的工作结束了",
            _ => "此刻 · " + status
        };

        var head = new TextBlock
        {
            Text = headline,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 50)),
            MaxWidth = Math.Max(60, w * 0.62),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(head, padL);
        Canvas.SetTop(head, 3);
        TimeCanvas.Children.Add(head);

        // 右上：真实时间
        var clock = new TextBlock
        {
            Text = now.ToString("HH:mm:ss"),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(198, 83, 0)),
            Width = 52,
            TextAlignment = TextAlignment.Right
        };
        Canvas.SetLeft(clock, w - padR - 52);
        Canvas.SetTop(clock, 3);
        TimeCanvas.Children.Add(clock);

        // 第二行：工作进度
        var percent = Math.Round(WorkDayPlanner.Progress(now));
        var pct = new TextBlock
        {
            Text = $"工作进度 {percent}%",
            FontSize = 9.5,
            Foreground = new SolidColorBrush(Color.FromRgb(138, 148, 168))
        };
        Canvas.SetLeft(pct, padL);
        Canvas.SetTop(pct, 21);
        TimeCanvas.Children.Add(pct);

        // 底部：思绪 → 任务的关联
        var linkText = related.HasValue
            ? $"在想「{concept}」→ 关联任务：{related.Value.Label} {related.Value.Hour:00}:00"
            : $"在想「{concept}」→ 暂时没有对应的今日任务";
        var link = new TextBlock
        {
            Text = linkText,
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(related.HasValue
                ? Color.FromRgb(106, 27, 154)
                : Color.FromRgb(140, 154, 178)),
            MaxWidth = usable,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Canvas.SetLeft(link, padL);
        Canvas.SetTop(link, h - 16);
        TimeCanvas.Children.Add(link);

        TimeCaption.Text = $"{now:HH:mm} · {status}";
    }
}
