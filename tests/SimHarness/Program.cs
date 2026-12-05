using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using WenChat5.Models;
using WenChat5.Services;

namespace WenChat5.Tests;

/// <summary>
/// 后台自测（不启动界面）：仿真渲染、3D 网格、时间规划、记忆持久化、
/// 想象物体与"重启后回忆"逻辑。
/// 运行：dotnet run --project tests/SimHarness
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        Console.WriteLine("== 1. 图像仿真（程序化生成） ==");
        TestRenderer();

        Console.WriteLine("== 2. 3D 仿真（程序化网格） ==");
        TestMesh();

        Console.WriteLine("== 3. 时间仿真（工作日任务） ==");
        TestPlanner();

        Console.WriteLine("== 4. 长期记忆（重启后可回忆） ==");
        TestMemory();

        Console.WriteLine("== 5. 想象物体（自己添加并保存） ==");
        TestImagination();

        Console.WriteLine("== 6. 大脑恢复记忆后继续思考 ==");
        TestSimulatorRestore();

        Console.WriteLine();
        Console.WriteLine($"结果：通过 {_passed} 项，失败 {_failed} 项");
        return _failed == 0 ? 0 : 1;
    }

    // ---------- 1. 图像仿真 ----------

    private static void TestRenderer()
    {
        var r1 = new MindSceneRenderer(seed: 42);
        var a = r1.Render(300, 180, "写代码", "写代码");
        Check("渲染尺寸正确", a.PixelWidth == 300 && a.PixelHeight == 180);

        var r2 = new MindSceneRenderer(seed: 42);
        var b = r2.Render(300, 180, "写代码", "写代码");
        Check("同种子同参数渲染可复现", Hash(a) == Hash(b));

        var r3 = new MindSceneRenderer(seed: 42);
        var c = r3.Render(300, 180, "开会", "开会");
        Check("不同思绪画面不同", Hash(a) != Hash(c));

        var r4 = new MindSceneRenderer(seed: 42);
        var frame1 = r4.Render(300, 180, "写代码", "写代码");
        var frame2 = r4.Render(300, 180, "写代码", "写代码");
        Check("同一思绪连续帧不重复", Hash(frame1) != Hash(frame2));

        var objects = new List<ImaginedObject>
        {
            new() { Kind = ObjectKind.Lamp, Name = "台灯", X = 0.5, Y = 0.6, Scale = 1.2, Phase = 0.3 }
        };
        var r5 = new MindSceneRenderer(seed: 42);
        var withObject = r5.Render(300, 180, "写代码", "写代码", objects);
        Check("想象物体被画进画面", Hash(withObject) != Hash(a));

        var r6 = new MindSceneRenderer(seed: 42);
        var withTwo = r6.Render(300, 180, "写代码", "写代码", new List<ImaginedObject>
        {
            objects[0],
            new ImaginedObject { Kind = ObjectKind.Cup, Name = "水杯", X = 0.7, Y = 0.5, Scale = 1.0, Phase = 1.1 }
        });
        Check("物体越多画面差异越大", Hash(withTwo) != Hash(withObject));

        Check("空物体列表不影响渲染", Hash(new MindSceneRenderer(42).Render(300, 180, "写代码", "写代码", new List<ImaginedObject>())) == Hash(a));
    }

    // ---------- 2. 3D 仿真 ----------

    private static void TestMesh()
    {
        var cup = Object3DFactory.Create(ObjectKind.Cup, "开会喝水", out var cupName);
        Check("水杯是真实物体模型", cupName == "水杯" && cup.Children.Count >= 3);

        var chair = Object3DFactory.Create(ObjectKind.Chair, "会议", out var chairName);
        Check("椅子由座面/靠背/四腿拼成", chairName == "椅子" && chair.Children.Count >= 6);

        var laptop = Object3DFactory.Create(ObjectKind.Laptop, "写代码", out var laptopName);
        Check("笔记本电脑模型", laptopName == "笔记本电脑" && laptop.Children.Count >= 3);

        Check("思绪「写代码」→ 笔记本电脑", Object3DFactory.KindFor("写代码") == ObjectKind.Laptop);
        Check("思绪「开会」→ 水杯", Object3DFactory.KindFor("开会") == ObjectKind.Cup);
        Check("思绪「时间」→ 时钟", Object3DFactory.KindFor("时间") == ObjectKind.Clock);

        var allKindsOk = true;
        var inView = true;
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var model = Object3DFactory.Create(kind, "测试", out _);
            if (model.Children.Count == 0) allKindsOk = false;

            foreach (var child in model.Children.OfType<GeometryModel3D>())
            {
                if (child.Geometry is not MeshGeometry3D mesh || mesh.Positions.Count == 0)
                {
                    allKindsOk = false;
                    continue;
                }

                foreach (var p in mesh.Positions)
                {
                    if (Math.Abs(p.X) > 1.9 || Math.Abs(p.Y) > 1.9 || Math.Abs(p.Z) > 1.9)
                        inView = false;
                }
            }
        }

        Check("8 种物体都有真实几何网格", allKindsOk);
        Check("物体尺寸都在相机视野内", inView);
        Check("同一物体多次创建一致", Object3DFactory.Create(ObjectKind.Cup, "开会", out _).Children.Count
                                      == Object3DFactory.Create(ObjectKind.Cup, "开会", out _).Children.Count);

        var cached1 = Object3DFactory.CreateCached(ObjectKind.Cup, "开会", out var name1);
        var cached2 = Object3DFactory.CreateCached(ObjectKind.Cup, "开会", out var name2);
        Check("同形态同色复用同一个模型", ReferenceEquals(cached1, cached2) && name1 == name2);
        Check("缓存模型已冻结（可跨帧安全共享）", cached1.IsFrozen);
    }

    // ---------- 3. 时间仿真 ----------

    private static void TestPlanner()
    {
        Check("任务表共 11 项", WorkDayPlanner.Tasks.Count == 11);
        Check("9:30 正在开晨会", WorkDayPlanner.CurrentTask(new DateTime(2026, 12, 5, 9, 30, 0))?.Label == "晨会");
        Check("13:05 正在写代码", WorkDayPlanner.CurrentTask(new DateTime(2026, 12, 5, 13, 5, 0))?.Label == "写代码");
        Check("7:00 未上班", WorkDayPlanner.CurrentTask(new DateTime(2026, 12, 5, 7, 0, 0)) == null);
        Check("20:00 状态为已下班", WorkDayPlanner.StatusText(new DateTime(2026, 12, 5, 20, 0, 0)) == "已下班");

        Check("思绪「写代码」→ 写代码", WorkDayPlanner.RelatedTask("写代码")?.Label == "写代码");
        Check("思绪「开会」→ 晨会", WorkDayPlanner.RelatedTask("开会")?.Label == "晨会");
        Check("思绪「接口」→ 联调接口", WorkDayPlanner.RelatedTask("接口")?.Label == "联调接口");
        Check("无关思绪不硬关联", WorkDayPlanner.RelatedTask("苹果") == null);

        Check("8:00 进度 0%", Math.Abs(WorkDayPlanner.Progress(new DateTime(2026, 12, 5, 8, 0, 0))) < 0.001);
        Check("19:00 进度 100%", Math.Abs(WorkDayPlanner.Progress(new DateTime(2026, 12, 5, 19, 0, 0)) - 100) < 0.001);
    }

    // ---------- 4. 长期记忆 ----------

    private static void TestMemory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wenchat_memory_{Guid.NewGuid():N}.json");
        var store = new BrainMemoryStore(path);

        Check("没有记忆文件时返回 null", store.Load() == null);

        var nodes = new List<BrainNode>
        {
            new() { Id = "n1", Label = "写代码", Type = NodeType.Input, BaseX = 120, BaseY = 240, Activation = 0.8 },
            new() { Id = "n2", Label = "接口", Type = NodeType.Association, BaseX = 300, BaseY = 180, Activation = 0.6 },
            new() { Id = "n3", Label = "今天要联调接口", Type = NodeType.Sentence, BaseX = 500, BaseY = 300, Activation = 1 }
        };
        var connections = new List<BrainConnection>
        {
            new() { SourceId = "n1", TargetId = "n2", Weight = 0.92, Kind = "联想" },
            new() { SourceId = "n3", TargetId = "n1", Weight = 0.7, Kind = "关联" }
        };
        var objects = new List<ImaginedObject>
        {
            new() { Kind = ObjectKind.Laptop, Name = "笔记本电脑", X = 0.4, Y = 0.6, Scale = 1.1 },
            new() { Kind = ObjectKind.Cup, Name = "水杯", X = 0.7, Y = 0.55, Scale = 0.9 }
        };

        var snapshot = new BrainMemorySnapshot
        {
            LastInput = "今天要联调接口",
            Nodes = nodes.Select(BrainNodeRecord.From).ToList(),
            Connections = connections.Select(BrainConnectionRecord.From).ToList(),
            Objects = objects
        };

        Check("写入记忆文件成功", store.Save(snapshot) && store.Exists);

        var loaded = store.Load();
        Check("读回节点数量一致", loaded?.Nodes.Count == 3);
        Check("节点字段完整", loaded!.Nodes[0].Label == "写代码"
                              && Math.Abs(loaded.Nodes[0].BaseX - 120) < 0.001
                              && loaded.Nodes[0].Type == NodeType.Input);
        Check("连线读回", loaded.Connections.Count == 2 && Math.Abs(loaded.Connections[0].Weight - 0.92) < 0.001);
        Check("想象物体读回", loaded.Objects.Count == 2 && loaded.Objects[0].Name == "笔记本电脑");
        Check("输入文本读回", loaded.LastInput == "今天要联调接口");

        var rebuilt = loaded.Nodes.Select(r => r.ToNode()).ToList();
        Check("节点可还原（Id 不变）", rebuilt[0].Id == "n1" && rebuilt[0].Label == "写代码");
        Check("还原后坐标有效", Math.Abs(rebuilt[1].BaseX - 300) < 0.001 && rebuilt[1].BaseY > 0);

        File.WriteAllText(path, "{ this is not json }");
        Check("记忆文件损坏时安全返回 null", store.Load() == null);

        store.Clear();
        Check("清空记忆后返回 null", store.Load() == null && !store.Exists);
    }

    // ---------- 5. 想象物体 ----------

    private static void TestImagination()
    {
        var imag = new ImaginationService();
        Check("初始没有物体", imag.Objects.Count == 0);

        var laptop = imag.Imagine("写代码");
        Check("想到代码时想象出笔记本电脑", laptop.Kind == ObjectKind.Laptop && laptop.Name == "笔记本电脑");
        Check("物体位置在画面内", laptop.X is > 0 and < 1 && laptop.Y is > 0 and < 1);

        var cup = imag.Imagine("开会喝咖啡");
        Check("想到会议时想象出水杯", cup.Kind == ObjectKind.Cup);

        Check("物体被记录", imag.Objects.Count == 2);

        var restored = new ImaginationService();
        restored.Restore(imag.Snapshot());
        Check("物体可被记忆恢复", restored.Objects.Count == 2 && restored.Objects[0].Name == "笔记本电脑");

        imag.MaxObjects = 3;
        for (var i = 0; i < 5; i++) imag.Imagine(null);
        Check("物体数量受上限控制", imag.Objects.Count == 3);

        // 遗忘：过期的物体应该被忘掉，并且通知界面
        var forgettable = new ImaginationService();
        var forgottenNames = new List<string>();
        forgettable.ObjectForgotten += (_, o) => forgottenNames.Add(o.Name);
        forgettable.Imagine("写代码");
        forgettable.Imagine("开会");
        Check("没过期时不会忘", forgettable.Forget() == 0 && forgettable.Objects.Count == 2);

        var forgot = forgettable.Forget(DateTime.Now.AddMinutes(10));
        Check("过期的物体被遗忘", forgot == 2 && forgettable.Objects.Count == 0);
        Check("遗忘会通知界面", forgottenNames.Count == 2);

        var squeezed = new ImaginationService { MaxObjects = 2 };
        var squeezedNames = new List<string>();
        squeezed.ObjectForgotten += (_, o) => squeezedNames.Add(o.Name);
        squeezed.Imagine("写代码");
        squeezed.Imagine("开会");
        squeezed.Imagine("时间");
        Check("超上限时最旧的被挤掉", squeezed.Objects.Count == 2 && squeezedNames.Count == 1);
    }

    // ---------- 6. 恢复记忆后继续思考 ----------

    private static void TestSimulatorRestore()
    {
        var simulator = new ThoughtSimulator();

        var nodes = new List<BrainNode>
        {
            new() { Id = "a", Label = "昨天的会议", Type = NodeType.Sentence, BaseX = 600, BaseY = 300, Activation = 1 },
            new() { Id = "b", Label = "代码", Type = NodeType.Association, BaseX = 700, BaseY = 340, Activation = 0.7 },
            new() { Id = "c", Label = "需求", Type = NodeType.Association, BaseX = 500, BaseY = 260, Activation = 0.5 }
        };
        var connections = new List<BrainConnection>
        {
            new() { SourceId = "a", TargetId = "b", Weight = 0.8, Kind = "关联" },
            new() { SourceId = "b", TargetId = "c", Weight = 0.6, Kind = "联想" }
        };

        simulator.Restore(nodes, connections);
        Check("恢复出记忆节点", simulator.Nodes.Count == 3);
        Check("恢复出记忆连线", simulator.Connections.Count == 2);
        Check("恢复后有回忆记录", simulator.Steps.Any(s => s.Phase == "回忆"));
        Check("恢复后坐标回到基准位置", Math.Abs(simulator.Nodes[1].X - 700) < 0.001);

        simulator.ResumeAuto();
        Check("恢复后可继续自发思考", simulator.IsRunning);
        simulator.Stop();
        Check("可正常停止", !simulator.IsRunning);
    }

    // ---------- 工具 ----------

    private static void Check(string name, bool ok)
    {
        if (ok)
        {
            _passed++;
            Console.WriteLine($"  [通过] {name}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  [失败] {name}");
        }
    }

    private static long Hash(BitmapSource bitmap)
    {
        var stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);

        long hash = 17;
        for (var i = 0; i < pixels.Length; i += 7)
            hash = unchecked(hash * 31 + pixels[i]);
        return hash;
    }
}
