using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WenChat5.Models;
using WenChat5.Services;

namespace WenChat5.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private string _inputText = "今天天气很好，我的心情也很愉快";
    private string _status = "就绪";
    private double _speed = 1.0;
    private bool _autoForget = true;
    private bool _isRunning;
    private int _activeNodeCount;
    private double _canvasWidth = 1200;
    private double _canvasHeight = 600;
    private readonly System.Collections.ObjectModel.ObservableCollection<string> _liveThoughts = new();
    private bool _isPreparingAnswer;
    private readonly DispatcherTimer _memoryTimer;

    public ThoughtSimulator Simulator { get; }
    public SimulationService Simulation { get; }
    public MindImageService MindImage { get; }

    /// <summary>长期记忆（重启后可以回忆）。</summary>
    public BrainMemoryStore Memory { get; }

    /// <summary>大脑自己想象并添加进画面的物体。</summary>
    public ImaginationService Imagination { get; }

    /// <summary>本次启动是否从记忆里恢复出了上次的内容。</summary>
    public bool RestoredFromMemory { get; private set; }

    public int RestoredNodeCount { get; private set; }

    public System.Collections.ObjectModel.ObservableCollection<string> LiveThoughts => _liveThoughts;

    public bool IsPreparingAnswer
    {
        get => _isPreparingAnswer;
        set { _isPreparingAnswer = value; OnPropertyChanged(); }
    }

    public string InputText
    {
        get => _inputText;
        set { _inputText = value; OnPropertyChanged(); }
    }

    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    public double Speed
    {
        get => _speed;
        set
        {
            _speed = value;
            Simulator.Speed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SpeedText));
        }
    }

    public string SpeedText => $"{Speed:F1}x";

    public bool AutoForget
    {
        get => _autoForget;
        set
        {
            _autoForget = value;
            Simulator.AutoForget = value;
            OnPropertyChanged();
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            _isRunning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotRunning));
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotRunning => !IsRunning;

    public int ActiveNodeCount
    {
        get => _activeNodeCount;
        set { _activeNodeCount = value; OnPropertyChanged(); }
    }

    public double CanvasWidth
    {
        get => _canvasWidth;
        set
        {
            _canvasWidth = value;
            Simulator.SetCanvasSize(value, _canvasHeight);
            OnPropertyChanged();
        }
    }

    public double CanvasHeight
    {
        get => _canvasHeight;
        set
        {
            _canvasHeight = value;
            Simulator.SetCanvasSize(_canvasWidth, value);
            OnPropertyChanged();
        }
    }

    public ObservableCollection<BrainNode> Nodes => Simulator.Nodes;
    public ObservableCollection<BrainConnection> Connections => Simulator.Connections;
    public ObservableCollection<ThoughtStep> Steps => Simulator.Steps;

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public ICommand ResetCommand { get; }

    public MainViewModel()
    {
        Simulator = new ThoughtSimulator(App.Graph);
        Simulation = new SimulationService(Simulator);
        MindImage = new MindImageService();
        Memory = new BrainMemoryStore();
        Imagination = new ImaginationService();

        StartCommand = new RelayCommand(_ => Start(), _ => IsNotRunning);
        StopCommand = new RelayCommand(_ => Stop(), _ => IsRunning);
        ResetCommand = new RelayCommand(_ => Reset());

        Simulator.StatusChanged += (_, msg) =>
        {
            Application.Current.Dispatcher.Invoke(() => Status = msg);
        };
        Simulator.ProcessCompleted += (_, _) =>
        {
            Application.Current.Dispatcher.Invoke(() => IsRunning = false);
        };

        RestoreMemory();

        // 定时把记忆写盘，避免异常退出丢失
        _memoryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _memoryTimer.Tick += (_, _) => SaveMemory();
        _memoryTimer.Start();
    }

    private void RestoreMemory()
    {
        var snapshot = Memory.Load();
        if (snapshot == null) return;

        var nodes = snapshot.Nodes.Select(r => r.ToNode()).ToList();
        var connections = snapshot.Connections.Select(r => r.ToConnection()).ToList();
        if (nodes.Count == 0) return;

        Simulator.Restore(nodes, connections);
        Imagination.Restore(snapshot.Objects);

        RestoredNodeCount = nodes.Count;
        RestoredFromMemory = true;

        if (!string.IsNullOrWhiteSpace(snapshot.LastInput)) InputText = snapshot.LastInput;
    }

    /// <summary>把当前大脑状态（节点 / 连线 / 想象物体）写入长期记忆。</summary>
    public void SaveMemory()
    {
        try
        {
            var snapshot = new BrainMemorySnapshot
            {
                SavedAt = DateTime.Now,
                LastInput = InputText,
                Nodes = Simulator.Nodes.Select(BrainNodeRecord.From).ToList(),
                Connections = Simulator.Connections.Select(BrainConnectionRecord.From).ToList(),
                Objects = Imagination.Objects.ToList()
            };
            Memory.Save(snapshot);
        }
        catch
        {
            // 记忆写入失败不影响思考
        }
    }

    private void Start()
    {
        if (string.IsNullOrWhiteSpace(InputText)) return;
        if (!IsRunning && Simulator.Nodes.Count > 0 && Simulator.Steps.Count > 0)
        {
            Simulator.Resume();
            IsRunning = true;
            Status = "继续思考";
        }
        else
        {
            Simulator.Start(InputText);
            IsRunning = true;
        }
    }

    public void AddLiveThought(string text)
    {
        _liveThoughts.Add(text);
        while (_liveThoughts.Count > 6)
            _liveThoughts.RemoveAt(0);
    }

    public void StartVisionFromChat(string text)
    {
        _liveThoughts.Clear();
        IsPreparingAnswer = false;
        if (string.IsNullOrWhiteSpace(text)) return;

        if (Simulator.Nodes.Count == 0)
        {
            // 第一次：从头构建
            Simulator.Start(text);
        }
        else
        {
            // 后续：保留历史节点和连线，基于已有网络继续思考
            Simulator.ContinueWith(text);
        }
        IsRunning = true;
    }

    private void Stop()
    {
        Simulator.Stop();
        IsRunning = false;
    }

    private void Reset()
    {
        Simulator.StartAuto();
        IsRunning = false;
        Status = "自发思考中";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
