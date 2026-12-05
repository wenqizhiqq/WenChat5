using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WenChat5.Models;

namespace WenChat5.Services;

/// <summary>
/// 脑海画面的程序化渲染器：不是循环播放已有图片，而是每一帧都根据
/// 演化中的参数（色相漂移、日月位置、山脊起伏、水面波纹、剪影、粒子）
/// 重新绘制一张全新的画面；画面内容由大脑当前正在想的词决定
/// （开会 → 会议室，写代码 → 编辑器，数据 → 图表，家 → 房屋……）。
/// </summary>
public sealed class MindSceneRenderer
{
    private enum SceneKind
    {
        Landscape, Water, Forest, City, Home, People, Cosmos,
        Code, Meeting, Office, Data
    }

    private Random _rng;
    private readonly int? _seed;
    private double _phase;
    private double _hue;
    private int _frame;

    private static readonly Color[] CodePalette =
    {
        Color.FromRgb(122, 196, 255),
        Color.FromRgb(126, 226, 172),
        Color.FromRgb(255, 198, 116),
        Color.FromRgb(198, 158, 255),
        Color.FromRgb(148, 168, 200)
    };

    public int Frame => _frame;

    /// <summary>传入固定种子时渲染结果可复现（供后台测试使用）。</summary>
    public MindSceneRenderer(int? seed = null)
    {
        _seed = seed;
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    /// <summary>把演化参数复位，便于重复测试同一时刻的画面。</summary>
    public void Reset()
    {
        _phase = 0;
        _hue = 0;
        _frame = 0;
        _rng = _seed.HasValue ? new Random(_seed.Value) : new Random();
    }

    public BitmapSource Render(int width, int height, string concept, string context,
                               IReadOnlyList<ImaginedObject>? objects = null)
    {
        width = Math.Max(120, width);
        height = Math.Max(80, height);
        _phase += 0.09;
        _frame++;

        // 先按当前最强的思绪决定画面，识别不出来再看最近几个想法
        var kind = Classify(concept);
        if (kind == SceneKind.Landscape) kind = Classify(context);
        // 色相只做缓慢漂移，随机扰动极小，避免整幅画面突然变色（闪烁感）
        _hue = BaseHue(kind)
               + Math.Sin(_phase * 0.10) * 10
               + (_rng.NextDouble() - 0.5) * 1.2;

        var w = (double)width;
        var h = (double)height;

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            switch (kind)
            {
                case SceneKind.Code:
                    DrawCode(dc, w, h);
                    break;
                case SceneKind.Meeting:
                    DrawMeeting(dc, w, h);
                    break;
                case SceneKind.Office:
                    DrawOffice(dc, w, h);
                    break;
                case SceneKind.Data:
                    DrawData(dc, w, h);
                    break;
                default:
                    DrawNature(dc, w, h, kind);
                    break;
            }

            // 大脑自己想象出来、放进画面的物体
            DrawImaginedObjects(dc, w, h, objects);

            DrawParticles(dc, w, h, kind);

            var vignette = new RadialGradientBrush();
            vignette.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55));
            vignette.GradientStops.Add(new GradientStop(Color.FromArgb(90, 0, 0, 0), 1));
            dc.DrawRectangle(vignette, null, new Rect(0, 0, w, h));
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    // ---------- 场景分类 ----------

    private static SceneKind Classify(string concept)
    {
        if (string.IsNullOrWhiteSpace(concept)) return SceneKind.Landscape;

        if (Contains(concept, "会议", "开会", "汇报", "讨论", "评审", "客户", "团队", "沟通", "领导", "面试"))
            return SceneKind.Meeting;

        if (Contains(concept, "代码", "程序", "编程", "开发", "调试", "接口", "缺陷", "bug", "Bug", "BUG",
                     "系统", "技术", "算法", "学习", "工作", "需求", "功能", "实现"))
            return SceneKind.Code;

        if (Contains(concept, "数据", "统计", "分析", "报表", "报告", "指标", "测试", "结果", "性能", "增长"))
            return SceneKind.Data;

        if (Contains(concept, "邮件", "文档", "日报", "计划", "任务", "表格", "笔记", "整理", "日程", "通勤"))
            return SceneKind.Office;

        if (Contains(concept, "海", "水", "河", "湖", "雨", "浪", "船")) return SceneKind.Water;
        if (Contains(concept, "城", "楼", "街", "车", "路")) return SceneKind.City;
        if (Contains(concept, "树", "森林", "自然", "花", "草", "叶", "山")) return SceneKind.Forest;
        if (Contains(concept, "家", "房", "亲人", "温暖", "幸福", "回忆", "妈", "爸", "孩子")) return SceneKind.Home;
        if (Contains(concept, "人", "朋友", "同学", "老师", "爱", "快乐")) return SceneKind.People;
        if (Contains(concept, "宇宙", "星", "梦", "思考", "天空", "夜", "未来", "无限")) return SceneKind.Cosmos;

        return SceneKind.Landscape;
    }

    private static bool Contains(string text, params string[] keys)
    {
        foreach (var k in keys)
            if (text.Contains(k, StringComparison.Ordinal)) return true;
        return false;
    }

    private static double BaseHue(SceneKind kind) => kind switch
    {
        SceneKind.Water => 196,
        SceneKind.Forest => 118,
        SceneKind.City => 232,
        SceneKind.Home => 28,
        SceneKind.People => 14,
        SceneKind.Cosmos => 268,
        SceneKind.Code => 210,
        SceneKind.Meeting => 258,
        SceneKind.Office => 32,
        SceneKind.Data => 192,
        _ => 208
    };

    // ---------- 工作场景：写代码 ----------

    private void DrawCode(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromRgb(11, 17, 29), Color.FromRgb(22, 33, 54), 90), null, new Rect(0, 0, w, h));

        var m = Math.Min(w, h) * 0.05;
        var win = new Rect(m, m, w - 2 * m, h - 2 * m);
        var border = new Pen(new SolidColorBrush(Color.FromRgb(56, 76, 108)), 1);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(24, 35, 58)), border, win, 6, 6);

        var barH = Math.Max(10, win.Height * 0.10);
        var bar = new Rect(win.Left, win.Top, win.Width, barH);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(33, 47, 76)), null, bar, 6, 6);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(33, 47, 76)), null,
            new Rect(bar.Left, bar.Bottom - 4, bar.Width, 4));

        var dots = new[]
        {
            Color.FromRgb(240, 110, 100),
            Color.FromRgb(240, 190, 90),
            Color.FromRgb(110, 200, 130)
        };
        for (var i = 0; i < 3; i++)
        {
            dc.DrawEllipse(new SolidColorBrush(dots[i]), null,
                new Point(win.Left + 8 + i * 8, bar.Top + barH / 2), 2.2, 2.2);
        }

        var areaTop = bar.Bottom + 6;
        var areaH = Math.Max(10, win.Bottom - areaTop - 6);
        var lineH = Math.Max(6.0, areaH / 13.0);
        var scroll = _phase * 1.7 % lineH;
        var first = (int)(_phase * 0.28);

        for (var i = 0; i < 15; i++)
        {
            var li = first + i;
            var y = areaTop + i * lineH - scroll;
            if (y < areaTop - lineH || y > win.Bottom - 3) continue;

            var indent = win.Left + 10 + 12 * Hash(li * 5 + 3);
            var kwLen = win.Width * (0.05 + 0.06 * Hash(li * 11 + 7));
            var restLen = win.Width * (0.10 + 0.36 * Hash(li * 13 + 2));
            var color = CodePalette[li % CodePalette.Length];

            dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(indent, y, kwLen, 2.6));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(190, 150, 170, 200)), null,
                new Rect(indent + kwLen + 3, y, restLen, 2.6));
        }

        // 闪烁光标
        if (Math.Sin(_phase * 4) > 0)
        {
            var cy = areaTop + (int)(Hash((int)(_phase * 0.28) * 7 + 3) * 11) * lineH;
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(140, 205, 255)), null,
                new Rect(win.Left + win.Width * 0.42, cy, 2.2, lineH * 0.75));
        }

        // 屏幕底部辉光
        var glow = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 1),
            Center = new Point(0.5, 1),
            RadiusX = 0.6,
            RadiusY = 0.4
        };
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(70, 90, 170, 255), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 90, 170, 255), 1));
        dc.DrawRectangle(glow, null, new Rect(0, 0, w, h));
    }

    // ---------- 工作场景：会议室 ----------

    private void DrawMeeting(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromRgb(40, 34, 52), Color.FromRgb(17, 15, 25), 90), null, new Rect(0, 0, w, h));

        // 顶灯
        for (var i = 0; i < 2; i++)
        {
            var cx = w * (0.30 + 0.40 * i);
            var cy = h * 0.10;
            var light = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5
            };
            light.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 244, 214), 0));
            light.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 244, 214), 1));
            dc.DrawEllipse(light, null, new Point(cx, cy), w * 0.20, h * 0.16);
        }

        // 大屏
        var screen = new Rect(w * 0.20, h * 0.13, w * 0.60, h * 0.34);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(13, 21, 36)),
            new Pen(new SolidColorBrush(Color.FromRgb(96, 128, 180)), 1.2), screen, 4, 4);

        for (var i = 0; i < 6; i++)
        {
            var bh = screen.Height * (0.18 + 0.48 * Hash(i * 7 + 3) + 0.08 * Math.Sin(_phase * 0.9 + i));
            var bx = screen.Left + screen.Width * (0.09 + i * 0.142);
            var bw = screen.Width * 0.075;
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(92, 172, 240)), null,
                new Rect(bx, screen.Bottom - 8 - bh, bw, bh));
        }
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(120, 150, 195)), 1),
            new Point(screen.Left + 6, screen.Bottom - 8), new Point(screen.Right - 6, screen.Bottom - 8));

        // 会议桌
        var tableCenter = new Point(w * 0.5, h * 0.76);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(48, 41, 60)),
            new Pen(new SolidColorBrush(Color.FromRgb(92, 80, 112)), 1),
            tableCenter, w * 0.40, h * 0.13);

        // 桌上笔记本
        for (var i = 0; i < 3; i++)
        {
            var lx = w * (0.30 + i * 0.20);
            var ly = h * (0.72 + 0.02 * Hash(i * 5 + 2));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 30, 44)), null,
                new Rect(lx - 9, ly, 18, 7));
        }

        // 围坐的人（剪影）
        var seats = new[]
        {
            (0.22, 0.66), (0.40, 0.61), (0.60, 0.61), (0.78, 0.66),
            (0.12, 0.78), (0.88, 0.78)
        };
        foreach (var (sx, sy) in seats)
        {
            var size = h * 0.20;
            DrawSeatedFigure(dc, w * sx, h * sy, size,
                Color.FromRgb(14, 13, 20));
        }
    }

    private static void DrawSeatedFigure(DrawingContext dc, double x, double baseY, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawEllipse(brush, null, new Point(x, baseY - size * 0.72), size * 0.16, size * 0.16);
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x - size * 0.24, baseY - size * 0.56, size * 0.48, size * 0.56),
            size * 0.16, size * 0.16);
    }

    // ---------- 工作场景：办公桌 ----------

    private void DrawOffice(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromRgb(238, 244, 252), Color.FromRgb(210, 224, 242), 90), null, new Rect(0, 0, w, h));

        // 窗
        var winRect = new Rect(w * 0.56, h * 0.10, w * 0.36, h * 0.42);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(196, 226, 250)),
            new Pen(new SolidColorBrush(Color.FromRgb(160, 180, 206)), 1.4), winRect);

        var blindPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), 1);
        for (var i = 1; i < 8; i++)
        {
            var y = winRect.Top + winRect.Height * i / 8.0;
            dc.DrawLine(blindPen, new Point(winRect.Left, y), new Point(winRect.Right, y));
        }

        // 桌面
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(230, 222, 208)), null,
            new Rect(0, h * 0.74, w, h * 0.26));

        // 显示器
        var mon = new Rect(w * 0.12, h * 0.28, w * 0.38, h * 0.34);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(34, 40, 52)), null, mon, 4, 4);
        var inner = new Rect(mon.Left + 3, mon.Top + 3, mon.Width - 6, mon.Height - 6);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 240, 255)), null, inner);

        for (var i = 0; i < 7; i++)
        {
            var y = inner.Top + 6 + i * (inner.Height - 12) / 7.0;
            var len = inner.Width * (0.2 + 0.55 * Hash(i * 9 + 4));
            var c = CodePalette[i % CodePalette.Length];
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(210, c.R, c.G, c.B)), null,
                new Rect(inner.Left + 6 + 8 * Hash(i * 3 + 1), y, len, 2.4));
        }

        // 支架与底座
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(48, 54, 66)), null,
            new Rect(mon.Left + mon.Width / 2 - 3, mon.Bottom, 6, h * 0.06));
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(48, 54, 66)), null,
            new Rect(mon.Left + mon.Width / 2 - 18, mon.Bottom + h * 0.055, 36, 4), 2, 2);

        // 咖啡杯
        var cupX = w * 0.62;
        var cupY = h * 0.70;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(250, 250, 252)),
            new Pen(new SolidColorBrush(Color.FromRgb(176, 186, 202)), 1),
            new Rect(cupX, cupY, w * 0.07, h * 0.10), 3, 3);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(96, 66, 46)), null,
            new Point(cupX + w * 0.035, cupY + 3), w * 0.028, 2.2);

        // 热气
        var steamPen = new Pen(new SolidColorBrush(Color.FromArgb(90, 120, 130, 150)), 1);
        for (var i = 0; i < 2; i++)
        {
            var sx = cupX + w * (0.022 + i * 0.026);
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(sx, cupY - 2), false, false);
                ctx.QuadraticBezierTo(
                    new Point(sx + 4 * Math.Sin(_phase + i), cupY - h * 0.05),
                    new Point(sx, cupY - h * 0.09), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, steamPen, geo);
        }

        // 文件堆
        for (var i = 0; i < 3; i++)
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(252, 252, 254)),
                new Pen(new SolidColorBrush(Color.FromRgb(198, 206, 220)), 0.8),
                new Rect(w * 0.72, h * (0.66 - i * 0.035), w * 0.18, h * 0.028));
        }
    }

    // ---------- 工作场景：数据图表 ----------

    private void DrawData(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromRgb(14, 22, 38), Color.FromRgb(28, 42, 64), 90), null, new Rect(0, 0, w, h));

        var plot = new Rect(w * 0.10, h * 0.16, w * 0.82, h * 0.62);

        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(60, 160, 190, 225)), 0.8);
        for (var i = 0; i <= 4; i++)
        {
            var y = plot.Top + plot.Height * i / 4.0;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        // 柱状
        var bars = 8;
        var barW = plot.Width / bars * 0.55;
        for (var i = 0; i < bars; i++)
        {
            var ratio = 0.25 + 0.65 * Hash(i * 7 + 3) + 0.06 * Math.Sin(_phase * 0.9 + i * 0.8);
            ratio = Math.Clamp(ratio, 0.08, 0.95);
            var bh = plot.Height * ratio;
            var bx = plot.Left + plot.Width * (i + 0.5) / bars - barW / 2;
            var brush = new LinearGradientBrush(
                Color.FromRgb(96, 190, 255),
                Color.FromArgb(90, 60, 140, 220), 90);
            dc.DrawRoundedRectangle(brush, null, new Rect(bx, plot.Bottom - bh, barW, bh), 2, 2);
        }

        // 折线
        var lineGeo = new StreamGeometry();
        using (var ctx = lineGeo.Open())
        {
            ctx.BeginFigure(new Point(plot.Left, plot.Bottom - plot.Height * (0.30 + 0.30 * Hash(3))), false, false);
            for (var i = 1; i < bars; i++)
            {
                var ratio = 0.30 + 0.45 * Hash(i * 11 + 5) + 0.05 * Math.Sin(_phase * 1.1 + i);
                var x = plot.Left + plot.Width * (i + 0.5) / bars;
                ctx.LineTo(new Point(x, plot.Bottom - plot.Height * ratio), true, false);
            }
        }
        lineGeo.Freeze();
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(255, 196, 92)), 2), lineGeo);

        // 高亮点
        var lastRatio = 0.30 + 0.45 * Hash((bars - 1) * 11 + 5) + 0.05 * Math.Sin(_phase * 1.1 + bars - 1);
        var lastX = plot.Left + plot.Width * (bars - 0.5) / bars;
        var lastY = plot.Bottom - plot.Height * lastRatio;
        var pulse = 3.5 + 1.6 * Math.Abs(Math.Sin(_phase * 2));
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 196, 92)), null,
            new Point(lastX, lastY), pulse * 2, pulse * 2);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 214, 130)), null,
            new Point(lastX, lastY), pulse, pulse);
    }

    // ---------- 自然/生活场景 ----------

    private void DrawNature(DrawingContext dc, double w, double h, SceneKind kind)
    {
        var skyTop = FromHsl(_hue, 0.50, 0.19);
        var skyBottom = FromHsl(_hue + 26, 0.60, 0.70);
        dc.DrawRectangle(new LinearGradientBrush(skyTop, skyBottom, 90), null, new Rect(0, 0, w, h));

        if (kind == SceneKind.Cosmos) DrawNebula(dc, w, h);

        DrawStars(dc, w, h, kind == SceneKind.Cosmos ? 110 : 24);

        var sunX = w * (0.18 + 0.64 * (0.5 + 0.5 * Math.Sin(_phase * 0.23)));
        var sunY = h * (0.20 + 0.12 * (0.5 + 0.5 * Math.Sin(_phase * 0.17 + 1.1)));
        DrawSun(dc, sunX, sunY, Math.Min(w, h));

        var layerCount = kind == SceneKind.Cosmos ? 0 : 3;
        for (var i = 0; i < layerCount; i++)
        {
            var baseY = h * (0.50 + i * 0.115);
            var amp = h * (0.11 - i * 0.026);
            var col = Blend(FromHsl(_hue + i * 8, 0.42, 0.16 + i * 0.10), skyBottom, 0.22 + i * 0.14);
            dc.DrawGeometry(new SolidColorBrush(col), null, BuildRidge(w, h, baseY, amp, i));
        }

        DrawGround(dc, w, h, kind);

        if (kind != SceneKind.Cosmos) DrawSilhouettes(dc, w, h, kind);

        if (kind != SceneKind.Cosmos) DrawBirds(dc, w, h);
    }

    private void DrawStars(DrawingContext dc, double w, double h, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var x = w * Hash(i * 3 + 1);
            var y = h * 0.72 * Hash(i * 7 + 5);
            var twinkle = 0.55 + 0.45 * Math.Abs(Math.Sin(_phase * 0.45 + i * 0.7));
            var r = 0.6 + 1.3 * Hash(i * 11 + 3);
            var a = (byte)(90 + 150 * twinkle);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null, new Point(x, y), r, r);
        }
    }

    private void DrawNebula(DrawingContext dc, double w, double h)
    {
        for (var i = 0; i < 4; i++)
        {
            var cx = w * (0.2 + 0.6 * Hash(i * 13 + 2));
            var cy = h * (0.15 + 0.5 * Hash(i * 17 + 6));
            var rx = w * (0.18 + 0.14 * Math.Abs(Math.Sin(_phase * 0.3 + i)));
            var ry = rx * 0.55;
            var c = FromHsl(_hue + i * 26, 0.75, 0.55);
            var brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(70, c.R, c.G, c.B), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
            dc.PushTransform(new RotateTransform(20 * Math.Sin(_phase * 0.2 + i), cx, cy));
            dc.DrawEllipse(brush, null, new Point(cx, cy), rx, ry);
            dc.Pop();
        }
    }

    private void DrawSun(DrawingContext dc, double x, double y, double size)
    {
        var warm = FromHsl(40, 0.95, 0.68);
        var r = size * (0.045 + 0.012 * Math.Sin(_phase * 0.6));
        var glow = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(200, warm.R, warm.G, warm.B), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(60, warm.R, warm.G, warm.B), 0.45));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, warm.R, warm.G, warm.B), 1));
        dc.DrawEllipse(glow, null, new Point(x, y), r * 7, r * 7);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(240, warm.R, warm.G, warm.B)), null, new Point(x, y), r, r);
    }

    private StreamGeometry BuildRidge(double w, double h, double baseY, double amp, int layer)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(0, h), true, true);
            const int steps = 44;
            var f1 = 0.0055 + layer * 0.0022;
            var f2 = 0.016 + layer * 0.005;
            var p1 = _phase * (0.45 + layer * 0.28) + layer * 1.7;
            for (var i = 0; i <= steps; i++)
            {
                var x = w * i / steps;
                var y = baseY - amp * (Math.Sin(x * f1 + p1) * 0.66 + Math.Sin(x * f2 - p1 * 1.4) * 0.34);
                ctx.LineTo(new Point(x, y), true, false);
            }
            ctx.LineTo(new Point(w, h), true, false);
        }
        geo.Freeze();
        return geo;
    }

    private void DrawGround(DrawingContext dc, double w, double h, SceneKind kind)
    {
        var top = h * 0.74;
        if (kind == SceneKind.Water)
        {
            var water = new LinearGradientBrush(
                FromHsl(_hue + 175, 0.55, 0.42),
                FromHsl(_hue + 185, 0.60, 0.17), 90);
            dc.DrawRectangle(water, null, new Rect(0, top, w, h - top));

            for (var i = 0; i < 22; i++)
            {
                var y = top + (h - top) * (i / 22.0) + 2;
                var alpha = (byte)(28 + 70 * Math.Abs(Math.Sin(_phase * 0.8 + i * 0.55)));
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255)), 1);
                var x0 = w * (0.04 + 0.05 * Math.Sin(_phase + i));
                var x1 = w * (0.55 + 0.30 * Math.Sin(_phase * 0.9 + i * 0.4));
                dc.DrawLine(pen, new Point(x0, y), new Point(x1, y));
            }
        }
        else
        {
            var ground = new LinearGradientBrush(
                FromHsl(_hue + 12, 0.42, 0.30),
                FromHsl(_hue + 20, 0.40, 0.12), 90);
            dc.DrawRectangle(ground, null, new Rect(0, top, w, h - top));
        }
    }

    private void DrawSilhouettes(DrawingContext dc, double w, double h, SceneKind kind)
    {
        var groundY = h * 0.86;
        var dark = FromHsl(_hue + 6, 0.45, 0.10);

        switch (kind)
        {
            case SceneKind.City:
                for (var i = 0; i < 7; i++)
                {
                    var bw = w * (0.05 + 0.05 * Hash(i * 5 + 2));
                    var bh = h * (0.16 + 0.26 * Hash(i * 9 + 4) + 0.02 * Math.Sin(_phase * 0.4 + i));
                    DrawBuilding(dc, w * (0.03 + i * 0.135), groundY, bw, bh, dark);
                }
                break;

            case SceneKind.Home:
                for (var i = 0; i < 3; i++)
                {
                    var bw = w * (0.13 + 0.05 * Hash(i * 7 + 1));
                    var bh = h * (0.14 + 0.05 * Hash(i * 3 + 6));
                    DrawHouse(dc, w * (0.12 + i * 0.29), groundY, bw, bh, dark);
                }
                break;

            case SceneKind.Forest:
                for (var i = 0; i < 6; i++)
                {
                    var size = h * (0.16 + 0.12 * Hash(i * 11 + 5));
                    DrawTree(dc, w * (0.06 + i * 0.17), groundY, size, dark);
                }
                break;

            case SceneKind.People:
                for (var i = 0; i < 3; i++)
                {
                    var size = h * (0.16 + 0.04 * Hash(i * 13 + 2));
                    DrawFigure(dc, w * (0.30 + i * 0.17), groundY, size, dark);
                }
                break;

            default:
                for (var i = 0; i < 3; i++)
                {
                    var size = h * (0.10 + 0.06 * Hash(i * 17 + 9));
                    DrawTree(dc, w * (0.08 + i * 0.30), groundY, size, dark);
                }
                break;
        }
    }

    private static void DrawTree(DrawingContext dc, double x, double baseY, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawRectangle(brush, null, new Rect(x - size * 0.045, baseY - size * 0.45, size * 0.09, size * 0.45));
        for (var k = 0; k < 3; k++)
        {
            var top = baseY - size * (0.45 + k * 0.20);
            var half = size * (0.30 - k * 0.07);
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x, top - size * 0.22), true, true);
                ctx.LineTo(new Point(x - half, top + size * 0.10), true, false);
                ctx.LineTo(new Point(x + half, top + size * 0.10), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(brush, null, geo);
        }
    }

    private void DrawHouse(DrawingContext dc, double x, double baseY, double bw, double bh, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawRectangle(brush, null, new Rect(x, baseY - bh, bw, bh));

        var roof = new StreamGeometry();
        using (var ctx = roof.Open())
        {
            ctx.BeginFigure(new Point(x - bw * 0.12, baseY - bh), true, true);
            ctx.LineTo(new Point(x + bw * 0.5, baseY - bh - bh * 0.55), true, false);
            ctx.LineTo(new Point(x + bw * 1.12, baseY - bh), true, false);
        }
        roof.Freeze();
        dc.DrawGeometry(brush, null, roof);

        var lit = FromHsl(38, 0.92, 0.62);
        var glowA = (byte)(150 + 90 * Math.Abs(Math.Sin(_phase * 0.9 + x)));
        var winBrush = new SolidColorBrush(Color.FromArgb(glowA, lit.R, lit.G, lit.B));
        for (var r = 0; r < 2; r++)
        {
            for (var c = 0; c < 2; c++)
            {
                dc.DrawRectangle(winBrush, null,
                    new Rect(x + bw * (0.16 + c * 0.38), baseY - bh * (0.78 - r * 0.36), bw * 0.20, bh * 0.20));
            }
        }
    }

    private void DrawBuilding(DrawingContext dc, double x, double baseY, double bw, double bh, Color color)
    {
        dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(x, baseY - bh, bw, bh));

        var lit = FromHsl(48, 0.85, 0.62);
        var rows = Math.Max(3, (int)(bh / 12));
        var cols = Math.Max(2, (int)(bw / 12));
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < cols; c++)
            {
                var on = Hash(r * 31 + c * 7 + (int)x) > 0.45
                         && Math.Abs(Math.Sin(_phase * 0.25 + r * 0.9 + c * 1.7)) > 0.45;
                if (!on) continue;
                var a = (byte)(150 + 80 * Math.Abs(Math.Sin(_phase * 0.4 + r + c)));
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(a, lit.R, lit.G, lit.B)), null,
                    new Rect(x + bw * (0.14 + c * 0.80 / cols), baseY - bh * (0.90 - r * 0.80 / rows),
                        Math.Max(1.2, bw * 0.10), Math.Max(1.6, bh * 0.045)));
            }
        }
    }

    private static void DrawFigure(DrawingContext dc, double x, double baseY, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        var headR = size * 0.13;
        dc.DrawEllipse(brush, null, new Point(x, baseY - size * 0.82), headR, headR);
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x - size * 0.11, baseY - size * 0.68, size * 0.22, size * 0.42),
            size * 0.09, size * 0.09);
        dc.DrawRectangle(brush, null, new Rect(x - size * 0.10, baseY - size * 0.28, size * 0.07, size * 0.28));
        dc.DrawRectangle(brush, null, new Rect(x + size * 0.03, baseY - size * 0.28, size * 0.07, size * 0.28));
    }

    private void DrawBirds(DrawingContext dc, double w, double h)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(120, 30, 38, 52)), 1.4);
        for (var i = 0; i < 3; i++)
        {
            var x = w * ((0.12 + 0.72 * Hash(i * 19 + 3) + _phase * 0.012) % 1.05);
            var y = h * (0.16 + 0.18 * Hash(i * 23 + 7)) + 3 * Math.Sin(_phase * 0.9 + i);
            var s = 3.0 + 1.6 * Hash(i * 29 + 1);
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x - s, y), false, false);
                ctx.QuadraticBezierTo(new Point(x - s * 0.4, y - s * 0.7), new Point(x, y), true, false);
                ctx.QuadraticBezierTo(new Point(x + s * 0.4, y - s * 0.7), new Point(x + s, y), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }

    private void DrawParticles(DrawingContext dc, double w, double h, SceneKind kind)
    {
        var count = kind == SceneKind.Cosmos ? 60 : 36;
        for (var i = 0; i < count; i++)
        {
            var x = w * (0.5 + 0.5 * Math.Sin(Hash(i * 37 + 2) * 9.4 + _phase * 0.45 + i));
            var drift = (Hash(i * 41 + 5) + _phase * 0.02 * (0.4 + Hash(i))) % 1.0;
            var y = h * (1.0 - drift);
            var r = 0.7 + 1.5 * Hash(i * 43 + 8);
            var a = (byte)(30 + 90 * Math.Abs(Math.Sin(_phase * 0.45 + i * 0.6)));
            var c = kind is SceneKind.Cosmos or SceneKind.Code or SceneKind.Data or SceneKind.Meeting
                ? Color.FromArgb(a, 200, 220, 255)
                : Color.FromArgb(a, 255, 250, 235);
            dc.DrawEllipse(new SolidColorBrush(c), null, new Point(x, y), r, r);
        }
    }

    // ---------- 大脑想象出的物体 ----------

    /// <summary>画面上最多画几个想象物体，越旧的越淡（再多就该被遗忘了）。</summary>
    private const int MaxDrawnObjects = 4;

    private void DrawImaginedObjects(DrawingContext dc, double w, double h, IReadOnlyList<ImaginedObject>? objects)
    {
        if (objects == null || objects.Count == 0) return;

        var start = Math.Max(0, objects.Count - MaxDrawnObjects);
        var total = objects.Count - start;

        for (var i = start; i < objects.Count; i++)
        {
            var obj = objects[i];
            var size = Math.Min(w, h) * 0.11 * Math.Clamp(obj.Scale, 0.4, 2.0);
            var x = w * Math.Clamp(obj.X, 0.06, 0.94);
            var y = h * Math.Clamp(obj.Y, 0.10, 0.92) + Math.Sin(_phase * 1.1 + obj.Phase) * size * 0.05;
            var color = ObjectColor(obj);

            dc.PushOpacity(0.5 + 0.5 * (i - start + 1.0) / total);
            dc.PushTransform(new RotateTransform(obj.Rotation, x, y));

            // 投影
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), null,
                new Point(x, y + size * 0.74), size * 0.55, size * 0.13);

            switch (obj.Kind)
            {
                case ObjectKind.Cup:
                    DrawCup(dc, x, y, size, color);
                    break;
                case ObjectKind.Laptop:
                    DrawLaptop(dc, x, y, size, color);
                    break;
                case ObjectKind.Lamp:
                    DrawLamp(dc, x, y, size, color);
                    break;
                case ObjectKind.Plant:
                    DrawPlant(dc, x, y, size, color);
                    break;
                case ObjectKind.Book:
                    DrawBook(dc, x, y, size, color);
                    break;
                case ObjectKind.Phone:
                    DrawPhone(dc, x, y, size, color);
                    break;
                case ObjectKind.Clock:
                    DrawClock(dc, x, y, size, color);
                    break;
                default:
                    DrawChair(dc, x, y, size, color);
                    break;
            }

            dc.Pop();
            dc.Pop();
        }
    }

    private static void DrawCup(DrawingContext dc, double x, double y, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x - size * 0.26, y - size * 0.32, size * 0.52, size * 0.60), size * 0.12, size * 0.12);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(color), size * 0.09),
            new Point(x + size * 0.30, y - size * 0.02), size * 0.13, size * 0.13);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(130, 255, 255, 255)), null,
            new Point(x, y - size * 0.32), size * 0.24, size * 0.05);
    }

    private static void DrawLaptop(DrawingContext dc, double x, double y, double size, Color color)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(38, 44, 58)), null,
            new Rect(x - size * 0.38, y - size * 0.46, size * 0.76, size * 0.54), size * 0.05, size * 0.05);
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 190, 225, 255)), null,
            new Rect(x - size * 0.33, y - size * 0.41, size * 0.66, size * 0.44));
        dc.DrawRoundedRectangle(new SolidColorBrush(color), null,
            new Rect(x - size * 0.46, y + size * 0.08, size * 0.92, size * 0.09), size * 0.04, size * 0.04);
    }

    private static void DrawLamp(DrawingContext dc, double x, double y, double size, Color color)
    {
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, color.R, color.G, color.B)), null,
            new Point(x, y + size * 0.02), size * 0.55, size * 0.45);

        dc.DrawEllipse(new SolidColorBrush(color), null, new Point(x, y + size * 0.46), size * 0.26, size * 0.07);
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(225, 58, 64, 78)), null,
            new Rect(x - size * 0.03, y - size * 0.12, size * 0.06, size * 0.58));

        var shade = new StreamGeometry();
        using (var ctx = shade.Open())
        {
            ctx.BeginFigure(new Point(x - size * 0.28, y - size * 0.12), true, true);
            ctx.LineTo(new Point(x + size * 0.28, y - size * 0.12), true, false);
            ctx.LineTo(new Point(x + size * 0.14, y - size * 0.44), true, false);
            ctx.LineTo(new Point(x - size * 0.14, y - size * 0.44), true, false);
        }
        shade.Freeze();
        dc.DrawGeometry(new SolidColorBrush(color), null, shade);
    }

    private static void DrawPlant(DrawingContext dc, double x, double y, double size, Color color)
    {
        var pot = new StreamGeometry();
        using (var ctx = pot.Open())
        {
            ctx.BeginFigure(new Point(x - size * 0.22, y + size * 0.14), true, true);
            ctx.LineTo(new Point(x + size * 0.22, y + size * 0.14), true, false);
            ctx.LineTo(new Point(x + size * 0.15, y + size * 0.46), true, false);
            ctx.LineTo(new Point(x - size * 0.15, y + size * 0.46), true, false);
        }
        pot.Freeze();
        dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(196, 132, 92)), null, pot);

        var leaf = new SolidColorBrush(Color.FromRgb(64, 156, 96));
        dc.DrawEllipse(leaf, null, new Point(x - size * 0.16, y - size * 0.04), size * 0.17, size * 0.10);
        dc.DrawEllipse(leaf, null, new Point(x + size * 0.15, y - size * 0.12), size * 0.16, size * 0.10);
        dc.DrawEllipse(leaf, null, new Point(x, y - size * 0.26), size * 0.13, size * 0.11);
    }

    private static void DrawBook(DrawingContext dc, double x, double y, double size, Color color)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(color), null,
            new Rect(x - size * 0.32, y - size * 0.08, size * 0.64, size * 0.36), size * 0.03, size * 0.03);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, 252, 252, 255)), null,
            new Rect(x - size * 0.29, y - size * 0.04, size * 0.58, size * 0.28), size * 0.02, size * 0.02);
        dc.DrawRectangle(new SolidColorBrush(color), null,
            new Rect(x - size * 0.32, y - size * 0.22, size * 0.64, size * 0.10));
    }

    private static void DrawPhone(DrawingContext dc, double x, double y, double size, Color color)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(32, 38, 50)), null,
            new Rect(x - size * 0.18, y - size * 0.40, size * 0.36, size * 0.78), size * 0.06, size * 0.06);
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 150, 205, 255)), null,
            new Rect(x - size * 0.14, y - size * 0.34, size * 0.28, size * 0.60));
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(120, 130, 150)), null,
            new Point(x, y + size * 0.33), size * 0.035, size * 0.035);
        dc.DrawRectangle(new SolidColorBrush(color), null,
            new Rect(x - size * 0.18, y - size * 0.44, size * 0.36, size * 0.05));
    }

    private static void DrawClock(DrawingContext dc, double x, double y, double size, Color color)
    {
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(240, 250, 250, 252)),
            new Pen(new SolidColorBrush(color), size * 0.06), new Point(x, y), size * 0.38, size * 0.38);
        var hand = new Pen(new SolidColorBrush(Color.FromRgb(40, 48, 60)), size * 0.05);
        dc.DrawLine(hand, new Point(x, y), new Point(x, y - size * 0.24));
        dc.DrawLine(hand, new Point(x, y), new Point(x + size * 0.16, y + size * 0.06));
    }

    private static void DrawChair(DrawingContext dc, double x, double y, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x - size * 0.24, y - size * 0.04, size * 0.48, size * 0.10), size * 0.03, size * 0.03);
        dc.DrawRoundedRectangle(brush, null,
            new Rect(x - size * 0.24, y - size * 0.46, size * 0.48, size * 0.40), size * 0.05, size * 0.05);
        dc.DrawRectangle(brush, null, new Rect(x - size * 0.20, y + size * 0.06, size * 0.05, size * 0.30));
        dc.DrawRectangle(brush, null, new Rect(x + size * 0.15, y + size * 0.06, size * 0.05, size * 0.30));
    }

    private static Color ObjectColor(ImaginedObject obj)
    {
        var hash = 0;
        foreach (var ch in obj.Name)
            hash = unchecked(hash * 31 + ch) & 0x7FFFFFFF;
        return FromHsl(hash % 360, 0.62, 0.58);
    }

    // ---------- 工具 ----------

    private static double Hash(int i)
    {
        var v = Math.Sin(i * 12.9898) * 43758.5453;
        return v - Math.Floor(v);
    }

    private static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    private static Color FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);

        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        var m = l - c / 2;

        double r, g, b;
        if (h < 60) (r, g, b) = (c, x, 0);
        else if (h < 120) (r, g, b) = (x, c, 0);
        else if (h < 180) (r, g, b) = (0, c, x);
        else if (h < 240) (r, g, b) = (0, x, c);
        else if (h < 300) (r, g, b) = (x, 0, c);
        else (r, g, b) = (c, 0, x);

        return Color.FromRgb(
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }
}
