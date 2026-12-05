using System.Windows.Media;
using System.Windows.Media.Media3D;
using WenChat5.Models;

namespace WenChat5.Services;

/// <summary>
/// 用基本几何体（立方体 / 圆柱 / 球 / 圆环）拼出"看得懂的实物"：
/// 水杯、椅子、笔记本电脑、台灯、盆栽、书、手机、时钟。
/// 3D 仿真显示的就是大脑当前想到（或刚刚想象出）的那个物体。
/// </summary>
public static class Object3DFactory
{
    public static ObjectKind KindFor(string? concept)
    {
        if (string.IsNullOrWhiteSpace(concept)) return ObjectKind.Book;

        if (Has(concept, "代码", "程序", "编程", "开发", "实现", "算法", "工作", "需求", "接口"))
            return ObjectKind.Laptop;
        if (Has(concept, "消息", "沟通", "客户", "电话", "邮件"))
            return ObjectKind.Phone;
        if (Has(concept, "会议", "开会", "午餐", "咖啡", "喝", "水"))
            return ObjectKind.Cup;
        if (Has(concept, "家", "自然", "办公室", "花", "树", "草"))
            return ObjectKind.Plant;
        if (Has(concept, "夜", "灯", "亮", "光"))
            return ObjectKind.Lamp;
        if (Has(concept, "坐", "椅", "休息"))
            return ObjectKind.Chair;
        if (Has(concept, "时间", "计划", "日报", "进度", "日程", "钟"))
            return ObjectKind.Clock;
        if (Has(concept, "学习", "阅读", "知识", "文档", "书"))
            return ObjectKind.Book;

        return ObjectKind.Book;
    }

    private const int HueBuckets = 4;

    private static readonly Dictionary<(ObjectKind Kind, int Bucket), (Model3DGroup Model, string Name)> Cache = new();

    /// <summary>
    /// 同形态 + 近似颜色的模型只构建一次，之后复用冻结好的网格；
    /// 避免每次换形都重新生成几十个网格（那才是 3D 卡顿的来源）。
    /// </summary>
    public static Model3DGroup CreateCached(ObjectKind kind, string? concept, out string shapeName)
    {
        concept ??= string.Empty;
        var bucket = (int)(ConceptHue(concept) / (360.0 / HueBuckets)) % HueBuckets;
        var key = (kind, bucket);

        if (Cache.TryGetValue(key, out var hit))
        {
            shapeName = hit.Name;
            return hit.Model;
        }

        var model = Create(kind, concept, out shapeName);
        if (model.CanFreeze)
        {
            model.Freeze();
            Cache[key] = (model, shapeName);
        }
        return model;
    }

    public static Model3DGroup Create(ObjectKind kind, string concept, out string shapeName)
    {
        var hue = ConceptHue(concept);
        var main = FromHsl(hue, 0.62, 0.55);
        var dark = FromHsl(hue, 0.58, 0.30);
        var light = FromHsl(hue, 0.35, 0.86);

        var group = new Model3DGroup();
        switch (kind)
        {
            case ObjectKind.Cup:
                BuildCup(group, main, dark, light);
                shapeName = "水杯";
                break;
            case ObjectKind.Chair:
                BuildChair(group, main, dark, light);
                shapeName = "椅子";
                break;
            case ObjectKind.Laptop:
                BuildLaptop(group, main, dark, light);
                shapeName = "笔记本电脑";
                break;
            case ObjectKind.Lamp:
                BuildLamp(group, main, dark, light);
                shapeName = "台灯";
                break;
            case ObjectKind.Plant:
                BuildPlant(group, main, dark, light);
                shapeName = "盆栽";
                break;
            case ObjectKind.Phone:
                BuildPhone(group, main, dark, light);
                shapeName = "手机";
                break;
            case ObjectKind.Clock:
                BuildClock(group, main, dark, light);
                shapeName = "时钟";
                break;
            default:
                BuildBook(group, main, dark, light);
                shapeName = "书";
                break;
        }

        group.Freeze();
        return group;
    }

    // ---------- 具体物体 ----------

    private static void BuildCup(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, CylinderMesh(0.52, 0.62, 1.15, 40), main);
        Add(g, TorusMesh(0.60, 0.055, 40, 10), light, Rotated(At(0, 0.575, 0), new Vector3D(1, 0, 0), 90));
        Add(g, TorusMesh(0.26, 0.075, 32, 12), dark,
            Rotated(At(0.62, 0.10, 0), new Vector3D(0, 1, 0), 90));
        Add(g, CylinderMesh(0.50, 0.50, 0.02, 32), FromRgb(90, 62, 44), At(0, 0.45, 0));
    }

    private static void BuildChair(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, BoxMesh(1.5, 0.14, 1.3), main, At(0, 0, 0));
        Add(g, BoxMesh(1.5, 1.25, 0.14), main, At(0, 0.66, -0.58));
        Add(g, BoxMesh(1.3, 0.08, 1.0), light, At(0, 0.07, 0.06));

        for (var ix = -1; ix <= 1; ix += 2)
            for (var iz = -1; iz <= 1; iz += 2)
                Add(g, BoxMesh(0.12, 1.0, 0.12), dark, At(ix * 0.62, -0.55, iz * 0.52));
    }

    private static void BuildLaptop(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, BoxMesh(1.7, 0.12, 1.25), dark, At(0, -0.55, 0));
        Add(g, BoxMesh(1.52, 0.03, 0.85), light, At(0, -0.48, 0.08));

        var screenTilt = Rotated(At(0, 0.10, -0.60), new Vector3D(1, 0, 0), -12);
        Add(g, BoxMesh(1.7, 1.05, 0.08), main, screenTilt);

        var screenFace = new Transform3DGroup
        {
            Children =
            {
                At(0, 0, 0.05),
                Rotated(At(0, 0.10, -0.60), new Vector3D(1, 0, 0), -12)
            }
        };
        Add(g, BoxMesh(1.54, 0.9, 0.02), FromRgb(190, 225, 255), screenFace);
    }

    private static void BuildLamp(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, CylinderMesh(0.52, 0.58, 0.12, 36), dark, At(0, -0.95, 0));
        Add(g, CylinderMesh(0.06, 0.06, 1.55, 16), dark, At(0, -0.15, 0));
        Add(g, CylinderMesh(0.56, 0.18, 0.55, 36), main, At(0, 0.85, 0));
        Add(g, SphereMesh(0.16, 18, 12), light, At(0, 0.62, 0));
    }

    private static void BuildPlant(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, CylinderMesh(0.40, 0.52, 0.62, 30), FromRgb(190, 122, 82), At(0, -0.78, 0));
        Add(g, CylinderMesh(0.49, 0.49, 0.06, 30), FromRgb(92, 64, 44), At(0, -0.47, 0));

        var leaf = FromRgb(64, 152, 96);
        var leaf2 = FromRgb(82, 176, 112);
        Add(g, SphereMesh(0.42, 20, 14), leaf, Scaled(At(-0.30, 0.02, 0.10), 1.0, 0.75, 0.9));
        Add(g, SphereMesh(0.38, 20, 14), leaf2, Scaled(At(0.32, -0.04, -0.10), 1.0, 0.8, 0.9));
        Add(g, SphereMesh(0.36, 20, 14), leaf, Scaled(At(0.02, 0.34, 0.02), 0.95, 1.1, 0.95));
    }

    private static void BuildBook(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, BoxMesh(1.45, 0.16, 1.05), main, Rotated(At(0, -0.16, 0), new Vector3D(0, 1, 0), 8));
        Add(g, BoxMesh(1.33, 0.12, 0.95), light, Rotated(At(0.02, -0.02, 0.01), new Vector3D(0, 1, 0), 8));
        Add(g, BoxMesh(1.30, 0.15, 0.95), dark, Rotated(At(-0.03, 0.12, 0.02), new Vector3D(0, 1, 0), -10));
    }

    private static void BuildPhone(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, BoxMesh(0.78, 1.42, 0.12), dark);
        Add(g, BoxMesh(0.68, 1.26, 0.02), FromRgb(150, 205, 255), At(0, 0, 0.07));
        Add(g, BoxMesh(0.22, 0.03, 0.02), dark, At(0, 0.66, 0.08));
        Add(g, BoxMesh(0.10, 0.03, 0.02), dark, At(0, -0.66, 0.08));
    }

    private static void BuildClock(Model3DGroup g, Color main, Color dark, Color light)
    {
        Add(g, CylinderMesh(0.62, 0.62, 0.14, 40), main, Rotated(At(0, 0, 0), new Vector3D(1, 0, 0), 90));
        Add(g, CylinderMesh(0.54, 0.54, 0.02, 40), light, Rotated(At(0, 0, 0.08), new Vector3D(1, 0, 0), 90));
        Add(g, BoxMesh(0.07, 0.42, 0.05), dark, At(0, 0.16, 0.12));
        Add(g, BoxMesh(0.06, 0.30, 0.05), dark, Rotated(At(0.10, 0.04, 0.12), new Vector3D(0, 0, 1), 60));
    }

    // ---------- 网格图元 ----------

    private static void Add(Model3DGroup group, MeshGeometry3D mesh, Color color, Transform3D? transform = null)
    {
        var material = new MaterialGroup();
        material.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        material.Children.Add(new SpecularMaterial(
            new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), 40));

        var model = new GeometryModel3D(mesh, material)
        {
            BackMaterial = new DiffuseMaterial(new SolidColorBrush(Darken(color, 0.65)))
        };
        if (transform != null) model.Transform = transform;
        group.Children.Add(model);
    }

    private static MeshGeometry3D BoxMesh(double sx, double sy, double sz)
    {
        var hx = sx / 2;
        var hy = sy / 2;
        var hz = sz / 2;

        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();

        void Face(Point3D a, Point3D b, Point3D c, Point3D d, Vector3D n)
        {
            var i = positions.Count;
            positions.Add(a);
            positions.Add(b);
            positions.Add(c);
            positions.Add(d);
            for (var k = 0; k < 4; k++) normals.Add(n);
            indices.Add(i);
            indices.Add(i + 1);
            indices.Add(i + 2);
            indices.Add(i);
            indices.Add(i + 2);
            indices.Add(i + 3);
        }

        Face(new Point3D(-hx, -hy, hz), new Point3D(hx, -hy, hz), new Point3D(hx, hy, hz), new Point3D(-hx, hy, hz), new Vector3D(0, 0, 1));
        Face(new Point3D(hx, -hy, -hz), new Point3D(-hx, -hy, -hz), new Point3D(-hx, hy, -hz), new Point3D(hx, hy, -hz), new Vector3D(0, 0, -1));
        Face(new Point3D(hx, -hy, hz), new Point3D(hx, -hy, -hz), new Point3D(hx, hy, -hz), new Point3D(hx, hy, hz), new Vector3D(1, 0, 0));
        Face(new Point3D(-hx, -hy, -hz), new Point3D(-hx, -hy, hz), new Point3D(-hx, hy, hz), new Point3D(-hx, hy, -hz), new Vector3D(-1, 0, 0));
        Face(new Point3D(-hx, hy, hz), new Point3D(hx, hy, hz), new Point3D(hx, hy, -hz), new Point3D(-hx, hy, -hz), new Vector3D(0, 1, 0));
        Face(new Point3D(-hx, -hy, -hz), new Point3D(hx, -hy, -hz), new Point3D(hx, -hy, hz), new Point3D(-hx, -hy, hz), new Vector3D(0, -1, 0));

        var mesh = new MeshGeometry3D
        {
            Positions = positions,
            Normals = normals,
            TriangleIndices = indices
        };
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D CylinderMesh(double rBottom, double rTop, double height, int seg)
    {
        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();
        var hy = height / 2;

        for (var i = 0; i <= seg; i++)
        {
            var a = 2 * Math.PI * i / seg;
            var ca = Math.Cos(a);
            var sa = Math.Sin(a);
            var n = new Vector3D(ca, 0, sa);
            n.Normalize();

            positions.Add(new Point3D(rBottom * ca, -hy, rBottom * sa));
            positions.Add(new Point3D(rTop * ca, hy, rTop * sa));
            normals.Add(n);
            normals.Add(n);
        }

        for (var i = 0; i < seg; i++)
        {
            var a = i * 2;
            indices.Add(a);
            indices.Add(a + 2);
            indices.Add(a + 1);
            indices.Add(a + 1);
            indices.Add(a + 2);
            indices.Add(a + 3);
        }

        if (rBottom > 0)
        {
            var center = positions.Count;
            positions.Add(new Point3D(0, -hy, 0));
            normals.Add(new Vector3D(0, -1, 0));
            for (var i = 0; i <= seg; i++)
            {
                var a = 2 * Math.PI * i / seg;
                positions.Add(new Point3D(rBottom * Math.Cos(a), -hy, rBottom * Math.Sin(a)));
                normals.Add(new Vector3D(0, -1, 0));
            }
            for (var i = 0; i < seg; i++)
            {
                indices.Add(center);
                indices.Add(center + 2 + i);
                indices.Add(center + 1 + i);
            }
        }

        if (rTop > 0)
        {
            var center = positions.Count;
            positions.Add(new Point3D(0, hy, 0));
            normals.Add(new Vector3D(0, 1, 0));
            for (var i = 0; i <= seg; i++)
            {
                var a = 2 * Math.PI * i / seg;
                positions.Add(new Point3D(rTop * Math.Cos(a), hy, rTop * Math.Sin(a)));
                normals.Add(new Vector3D(0, 1, 0));
            }
            for (var i = 0; i < seg; i++)
            {
                indices.Add(center);
                indices.Add(center + 1 + i);
                indices.Add(center + 2 + i);
            }
        }

        var mesh = new MeshGeometry3D
        {
            Positions = positions,
            Normals = normals,
            TriangleIndices = indices
        };
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D SphereMesh(double radius, int seg, int rings)
    {
        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();

        for (var ring = 0; ring <= rings; ring++)
        {
            var v = Math.PI * ring / rings;
            var y = Math.Cos(v) * radius;
            var r = Math.Sin(v) * radius;

            for (var s = 0; s <= seg; s++)
            {
                var u = 2 * Math.PI * s / seg;
                var p = new Point3D(r * Math.Cos(u), y, r * Math.Sin(u));
                positions.Add(p);
                var n = new Vector3D(p.X, p.Y, p.Z);
                n.Normalize();
                normals.Add(n);
            }
        }

        var row = seg + 1;
        for (var ring = 0; ring < rings; ring++)
        {
            for (var s = 0; s < seg; s++)
            {
                var a = ring * row + s;
                var b = a + row;
                indices.Add(a);
                indices.Add(b);
                indices.Add(a + 1);
                indices.Add(a + 1);
                indices.Add(b);
                indices.Add(b + 1);
            }
        }

        var mesh = new MeshGeometry3D
        {
            Positions = positions,
            Normals = normals,
            TriangleIndices = indices
        };
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D TorusMesh(double major, double minor, int seg, int tubeSeg)
    {
        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();

        for (var i = 0; i <= seg; i++)
        {
            var u = 2 * Math.PI * i / seg;
            var cu = Math.Cos(u);
            var su = Math.Sin(u);

            for (var j = 0; j <= tubeSeg; j++)
            {
                var v = 2 * Math.PI * j / tubeSeg;
                var cv = Math.Cos(v);
                var sv = Math.Sin(v);

                positions.Add(new Point3D((major + minor * cv) * cu, (major + minor * cv) * su, minor * sv));
                var n = new Vector3D(cv * cu, cv * su, sv);
                n.Normalize();
                normals.Add(n);
            }
        }

        var row = tubeSeg + 1;
        for (var i = 0; i < seg; i++)
        {
            for (var j = 0; j < tubeSeg; j++)
            {
                var a = i * row + j;
                var b = a + row;
                indices.Add(a);
                indices.Add(a + 1);
                indices.Add(b);
                indices.Add(a + 1);
                indices.Add(b + 1);
                indices.Add(b);
            }
        }

        var mesh = new MeshGeometry3D
        {
            Positions = positions,
            Normals = normals,
            TriangleIndices = indices
        };
        mesh.Freeze();
        return mesh;
    }

    // ---------- 变换与颜色 ----------

    private static Transform3D At(double x, double y, double z) => new TranslateTransform3D(x, y, z);

    private static Transform3D Rotated(Transform3D inner, Vector3D axis, double angle) => new Transform3DGroup
    {
        Children =
        {
            new RotateTransform3D(new AxisAngleRotation3D(axis, angle)),
            inner
        }
    };

    private static Transform3D Scaled(Transform3D inner, double sx, double sy, double sz) => new Transform3DGroup
    {
        Children =
        {
            new ScaleTransform3D(sx, sy, sz),
            inner
        }
    };

    private static Color Darken(Color color, double factor) => Color.FromRgb(
        (byte)(color.R * factor),
        (byte)(color.G * factor),
        (byte)(color.B * factor));

    private static Color FromRgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static bool Has(string text, params string[] keys)
    {
        foreach (var k in keys)
            if (text.Contains(k, StringComparison.Ordinal)) return true;
        return false;
    }

    private static double ConceptHue(string concept)
    {
        var hash = 0;
        foreach (var ch in concept)
            hash = unchecked(hash * 31 + ch) & 0x7FFFFFFF;
        return hash % 360;
    }

    private static Color FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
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
