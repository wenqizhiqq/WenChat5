using System.Windows;
using WenChat5.Services;

namespace WenChat5;

public partial class App : Application
{
    public static KnowledgeGraphService Graph { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // 启动时加载本地知识图谱语料
        try
        {
            var path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "knowledge_graph.json");
            Graph.Load(path);
        }
        catch
        {
            // 语料加载失败时降级为内置联想引擎
        }
    }
}
