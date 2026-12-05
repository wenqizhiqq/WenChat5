using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WenChat5.Services;

/// <summary>
/// 简易 OBJ 模型加载器：读取顶点和三角面，生成 WPF MeshGeometry3D。
/// </summary>
public static class ObjModelLoader
{
    public static GeometryModel3D? Load(string path, Material material, double scale = 1.0)
    {
        if (!File.Exists(path)) return null;

        var positions = new List<Point3D>();
        var indices = new List<int>();

        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;

            switch (parts[0])
            {
                case "v" when parts.Length >= 4:
                    if (double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                        double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
                        positions.Add(new Point3D(x * scale, y * scale, z * scale));
                    break;

                case "f" when parts.Length >= 4:
                    // 取每个面的第一个索引（v/vt/vn 中的 v）
                    var faceIndices = new List<int>();
                    for (int i = 1; i < parts.Length; i++)
                    {
                        var idxStr = parts[i].Split('/')[0];
                        if (int.TryParse(idxStr, out var vi))
                            faceIndices.Add(vi > 0 ? vi - 1 : positions.Count + vi);
                    }
                    // 三角化（扇形）
                    for (int i = 1; i < faceIndices.Count - 1; i++)
                    {
                        indices.Add(faceIndices[0]);
                        indices.Add(faceIndices[i]);
                        indices.Add(faceIndices[i + 1]);
                    }
                    break;
            }
        }

        if (positions.Count == 0 || indices.Count == 0) return null;

        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection(positions),
            TriangleIndices = new Int32Collection(indices)
        };
        mesh.Freeze();

        return new GeometryModel3D(mesh, material);
    }
}
