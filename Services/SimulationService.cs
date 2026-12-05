using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using WenChat5.Models;

namespace WenChat5.Services;

/// <summary>
/// 仿真数据服务：采集大脑节点的激活历史，供图像/3D/时间三种仿真使用。
/// </summary>
public class SimulationService : INotifyPropertyChanged
{
    private readonly DispatcherTimer _timer;
    private readonly ThoughtSimulator _simulator;
    private double _time;

    public ObservableCollection<double> ActivationHistory { get; } = new();
    public ObservableCollection<double> ConnectionHistory { get; } = new();
    public ObservableCollection<SimNode> SimNodes { get; } = new();

    public double CurrentActivation { get; private set; }
    public double CurrentConnections { get; private set; }
    public int SimNodeCount => SimNodes.Count;

    public SimulationService(ThoughtSimulator simulator)
    {
        _simulator = simulator;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += OnTick;
    }

    public void Start()
    {
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _time += 0.2;

        var nodes = _simulator.Nodes.ToList();
        var conns = _simulator.Connections.ToList();

        // 平均激活度
        var avgActivation = nodes.Count > 0 ? nodes.Average(n => n.Activation) : 0;
        CurrentActivation = avgActivation;
        CurrentConnections = conns.Count(c => c.Activation > 0.2);

        ActivationHistory.Add(avgActivation);
        ConnectionHistory.Add(Math.Min(CurrentConnections / 30.0, 1.0));
        if (ActivationHistory.Count > 120) ActivationHistory.RemoveAt(0);
        if (ConnectionHistory.Count > 120) ConnectionHistory.RemoveAt(0);

        // 同步仿真节点（取激活度最高的30个）
        var top = nodes.OrderByDescending(n => n.Activation).Take(30).ToList();
        for (int i = 0; i < top.Count; i++)
        {
            if (i < SimNodes.Count)
            {
                var sn = SimNodes[i];
                sn.X = top[i].X;
                sn.Y = top[i].Y;
                sn.Z = Math.Sin(_time * 0.5 + i) * 20;
                sn.Activation = top[i].Activation;
                sn.Type = top[i].Type;
                sn.Label = top[i].Label;
            }
            else
            {
                SimNodes.Add(new SimNode
                {
                    Label = top[i].Label,
                    X = top[i].X, Y = top[i].Y,
                    Z = Math.Sin(_time * 0.5 + i) * 20,
                    Activation = top[i].Activation,
                    Type = top[i].Type
                });
            }
        }
        while (SimNodes.Count > top.Count)
            SimNodes.RemoveAt(SimNodes.Count - 1);

        OnPropertyChanged(nameof(CurrentActivation));
        OnPropertyChanged(nameof(CurrentConnections));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected virtual void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class SimNode
{
    public string Label { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double Activation { get; set; }
    public NodeType Type { get; set; }
}
