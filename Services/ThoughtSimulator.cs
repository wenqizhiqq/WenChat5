using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using WenChat5.Models;

namespace WenChat5.Services;

public class ThoughtSimulator
{
    private readonly AssociationEngine _engine = new();
    private readonly KnowledgeGraphService _graph;
    private readonly Random _random = new();
    private readonly List<RetrievedConcept> _retrievedConcepts = new();
    private readonly DispatcherTimer _timer;
    private readonly List<BrainNode> _allNodes = new();
    private readonly List<BrainConnection> _allConnections = new();

    private double _canvasWidth = 1200;
    private double _canvasHeight = 600;
    private TimeSpan _elapsed;
    private int _currentPhase;
    private string _currentInput = string.Empty;
    private readonly List<(string word, BrainNode node)> _inputNodes = new();
    private readonly List<BrainNode> _associationNodes = new();
    private BrainNode? _outputNode;

    public ObservableCollection<BrainNode> Nodes { get; } = new();
    public ObservableCollection<BrainConnection> Connections { get; } = new();
    public ObservableCollection<ThoughtStep> Steps { get; } = new();

    public bool IsRunning { get; private set; }
    public double Speed { get; set; } = 1.0;
    public bool AutoForget { get; set; } = true;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler? ProcessCompleted;

    public ThoughtSimulator(KnowledgeGraphService? graph = null)
    {
        _graph = graph ?? new KnowledgeGraphService();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _timer.Tick += OnTimerTick;
    }

    public void SetCanvasSize(double width, double height)
    {
        _canvasWidth = width;
        _canvasHeight = height;
    }

    public void Start(string input)
    {
        Reset();
        _currentInput = input;
        IsRunning = true;
        _elapsed = TimeSpan.Zero;
        _currentPhase = 0;

        _retrievedConcepts.Clear();
        if (_graph.IsLoaded)
            _retrievedConcepts.AddRange(_graph.Retrieve(input, 6));

        var words = _retrievedConcepts.Count > 0
            ? _retrievedConcepts.Select(c => c.Node.Word).Take(4).ToList()
            : _engine.Segment(input);
        CreateInputNodes(words);

        AddStep("输入", $"接收到输入：\"{Truncate(input, 30)}\"", "#1565C0");
        AddStep("检索", _graph.IsLoaded
            ? $"从 {_graph.NodeCount} 个概念节点中检索到 {_retrievedConcepts.Count} 个相关概念"
            : "语料库未加载，使用内置联想", "#1565C0");
        StatusChanged?.Invoke(this, "阶段 1/4：解析输入词汇...");
        _timer.Start();
    }

    public void Stop()
    {
        IsRunning = false;
        _timer.Stop();
        StatusChanged?.Invoke(this, "已暂停");
    }

    public void Resume()
    {
        if (_currentInput.Length > 0 && Nodes.Count > 0)
        {
            IsRunning = true;
            StatusChanged?.Invoke(this, "继续思考...");
            _timer.Start();
        }
    }

    public void Reset()
    {
        _timer.Stop();
        IsRunning = false;
        Nodes.Clear();
        Connections.Clear();
        Steps.Clear();
        _allNodes.Clear();
        _allConnections.Clear();
        _inputNodes.Clear();
        _associationNodes.Clear();
        _outputNode = null;
        _elapsed = TimeSpan.Zero;
        _currentPhase = 0;
        StatusChanged?.Invoke(this, "就绪");
    }

    private void CreateInputNodes(List<string> words)
    {
        var ySpacing = _canvasHeight / (words.Count + 1);
        for (int i = 0; i < words.Count; i++)
        {
            var node = new BrainNode
            {
                Label = words[i],
                Type = NodeType.Input,
                X = 110 + _random.Next(-20, 20),
                Y = ySpacing * (i + 1),
                Radius = 24,
                Activation = 0,
                PhaseOffset = i * 0.5,
                CreatedAt = DateTime.Now,
                LastActivated = DateTime.Now
            };
            AddNode(node);
            _inputNodes.Add((words[i], node));
        }

        AddStep("分词", $"分解为 {words.Count} 个语义单元：{string.Join(" / ", words)}", "#1565C0");
    }

    private void CreateAssociationLayer()
    {
        // 用知识图谱的真实邻居构建联想层
        var neighbors = new List<(RetrievedConcept source, RetrievedConcept neighbor)>();
        var seen = new HashSet<string>();

        foreach (var concept in _retrievedConcepts.Take(4))
        {
            foreach (var nb in _graph.GetNeighbors(concept.Index, 6))
            {
                if (nb.Index == concept.Index) continue;
                var key = $"{concept.Index}-{nb.Index}";
                if (!seen.Add(key)) continue;
                neighbors.Add((concept, nb));
                if (neighbors.Count >= 14) break;
            }
            if (neighbors.Count >= 14) break;
        }

        // 图谱无数据时降级为内置联想
        if (neighbors.Count == 0)
        {
            foreach (var (word, _) in _inputNodes)
            {
                foreach (var assoc in _engine.GetAssociations(word, 4))
                    neighbors.Add((new RetrievedConcept { Node = new KnowledgeNode { Word = word }, Index = -1 },
                                   new RetrievedConcept { Node = new KnowledgeNode { Word = assoc }, Index = -2 }));
            }
        }

        var uniqueAssocs = neighbors.Select(n => n.neighbor.Node.Word).Distinct().Take(14).ToList();
        var cols = 3;
        var rows = (int)Math.Ceiling(uniqueAssocs.Count / (double)cols);
        var startX = _canvasWidth * 0.33;
        var spacingX = _canvasWidth * 0.17;
        var startY = _canvasHeight * 0.18;
        var spacingY = Math.Min(_canvasHeight * 0.64 / Math.Max(rows - 1, 1), 95);

        var nodeByWord = new Dictionary<string, BrainNode>();
        for (int i = 0; i < uniqueAssocs.Count; i++)
        {
            var col = i % cols;
            var row = i / cols;
            var node = new BrainNode
            {
                Label = uniqueAssocs[i],
                Type = NodeType.Association,
                X = startX + col * spacingX + _random.Next(-18, 18),
                Y = startY + row * spacingY + _random.Next(-12, 12),
                Radius = 16 + _random.Next(0, 6),
                Activation = 0,
                PhaseOffset = _random.NextDouble() * Math.PI * 2,
                CreatedAt = DateTime.Now,
                LastActivated = DateTime.Now
            };
            AddNode(node);
            _associationNodes.Add(node);
            nodeByWord[uniqueAssocs[i]] = node;
        }

        // 用真实图谱边连接输入节点与联想节点
        foreach (var (source, neighbor) in neighbors)
        {
            var sourceNode = _inputNodes.FirstOrDefault(n => n.word == source.Node.Word).node;
            if (sourceNode == null || !nodeByWord.TryGetValue(neighbor.Node.Word, out var targetNode)) continue;
            if (sourceNode.Id == targetNode.Id) continue;
            AddConnection(sourceNode, targetNode, 0.4 + neighbor.Score * 0.6);
        }

        AddStep("联想", $"沿知识图谱连线激活 {uniqueAssocs.Count} 个关联概念", "#6A1B9A");
        StatusChanged?.Invoke(this, "阶段 2/4：联想扩散中...");
    }

    private void CreateSecondaryAssociations()
    {
        var count = Math.Min(6, _associationNodes.Count / 2);
        var shuffled = _associationNodes.OrderBy(_ => _random.Next()).Take(count).ToList();

        for (int i = 0; i < shuffled.Count - 1; i += 2)
        {
            var a = shuffled[i];
            var b = shuffled[i + 1];
            AddConnection(a, b, 0.3 + _random.NextDouble() * 0.4);

            a.Activation = Math.Max(a.Activation, 0.45);
            b.Activation = Math.Max(b.Activation, 0.45);
            a.LastActivated = DateTime.Now;
            b.LastActivated = DateTime.Now;
        }

        AddStep("深化", "建立跨概念连接，形成联想回路", "#6A1B9A");
        StatusChanged?.Invoke(this, "阶段 3/4：整合语义关联...");
    }

    private void CreateOutputNode()
    {
        var label = _engine.GetOutputLabel(_currentInput);
        _outputNode = new BrainNode
        {
            Label = label,
            Type = NodeType.Output,
            X = _canvasWidth - 130,
            Y = _canvasHeight / 2,
            Radius = 32,
            Activation = 0,
            PhaseOffset = 0,
            CreatedAt = DateTime.Now,
            LastActivated = DateTime.Now
        };
        AddNode(_outputNode);

        var topNodes = _associationNodes
            .OrderByDescending(n => n.Activation)
            .Take(5)
            .ToList();

        foreach (var node in topNodes)
            AddConnection(node, _outputNode, 0.6 + _random.NextDouble() * 0.4);

        AddStep("输出", $"生成理解结果：{label}", "#C65300");
        StatusChanged?.Invoke(this, "阶段 4/4：生成输出...");
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (!IsRunning) return;

        var dt = _elapsed.TotalSeconds;
        _elapsed += TimeSpan.FromMilliseconds(30);

        switch (_currentPhase)
        {
            case 0:
                PhaseInput(dt);
                break;
            case 1:
                PhaseAssociation(dt);
                break;
            case 2:
                PhaseDeepen(dt);
                break;
            case 3:
                PhaseOutput(dt);
                break;
            case 4:
                PhaseForgetting(dt);
                break;
        }

        UpdateActivations(dt);
        UpdateFlowParticles(dt);
    }

    private void PhaseInput(double t)
    {
        for (int i = 0; i < _inputNodes.Count; i++)
        {
            var node = _inputNodes[i].node;
            var activation = Math.Clamp((t - i * 0.25) * 1.8, 0, 1);
            node.Activation = activation;
            node.IsPulsing = activation > 0.1 && activation < 0.95;
            node.LastActivated = DateTime.Now;
        }

        if (t > _inputNodes.Count * 0.25 + 0.6)
            NextPhase();
    }

    private void PhaseAssociation(double t)
    {
        if (_associationNodes.Count == 0)
            CreateAssociationLayer();

        foreach (var node in _associationNodes)
        {
            var delay = _random.NextDouble() * 0.5;
            node.Activation = Math.Clamp(node.Activation + 0.025 * Speed - delay * 0.005, 0, 0.95);
            node.IsPulsing = true;
            node.LastActivated = DateTime.Now;
        }

        foreach (var conn in Connections.Where(c => c.Activation < 0.7))
            conn.Activation = Math.Clamp(conn.Activation + 0.03 * Speed, 0, 0.9);

        if (t > _inputNodes.Count * 0.25 + 2.2)
            NextPhase();
    }

    private void PhaseDeepen(double t)
    {
        if (Connections.Count(c => c.Activation > 0.5) < _associationNodes.Count * 0.5)
            CreateSecondaryAssociations();

        foreach (var node in _associationNodes)
        {
            node.Activation = Math.Max(0.6, node.Activation);
            node.IsPulsing = true;
        }

        if (t > _inputNodes.Count * 0.25 + 4.0)
            NextPhase();
    }

    private void PhaseOutput(double t)
    {
        if (_outputNode == null)
            CreateOutputNode();

        if (_outputNode != null)
        {
            _outputNode.Activation = Math.Clamp(_outputNode.Activation + 0.04 * Speed, 0, 1);
            _outputNode.IsPulsing = true;
            _outputNode.LastActivated = DateTime.Now;

            foreach (var conn in Connections.Where(c => c.TargetId == _outputNode.Id))
                conn.Activation = Math.Clamp(conn.Activation + 0.05 * Speed, 0, 1);
        }

        if (t > _inputNodes.Count * 0.25 + 6.0)
            NextPhase();
    }

    private void PhaseForgetting(double t)
    {
        if (!AutoForget) return;

        if (t > _inputNodes.Count * 0.25 + 12.0)
        {
            CompleteProcess();
            return;
        }

        foreach (var node in _associationNodes)
        {
            if (_random.NextDouble() < 0.02)
            {
                node.IsPulsing = false;
            }
        }

        StatusChanged?.Invoke(this, "遗忘阶段：弱化非关键连接...");
    }

    private void NextPhase()
    {
        _currentPhase++;
        _elapsed = TimeSpan.FromSeconds(_inputNodes.Count * 0.25 + _currentPhase * 1.8);
    }

    private void UpdateActivations(double dt)
    {
        var now = DateTime.Now;
        foreach (var node in _allNodes)
        {
            if (node == _outputNode) continue;
            if (node.Type == NodeType.Input && _currentPhase < 4) continue;

            if (_currentPhase >= 4 && AutoForget)
            {
                var idleTime = (now - node.LastActivated).TotalSeconds;
                if (idleTime > 1.5)
                {
                    var decay = Math.Min(0.012 * Speed * (idleTime - 1.5), 0.06);
                    node.Activation = Math.Max(0.08, node.Activation - decay);
                }
            }
        }

        if (_currentPhase >= 4)
        {
            foreach (var conn in _allConnections)
            {
                conn.Activation = Math.Max(0.05, conn.Activation - 0.005 * Speed);
            }
        }
    }

    private void UpdateFlowParticles(double dt)
    {
        foreach (var conn in _allConnections)
        {
            if (conn.Activation > 0.2)
                conn.FlowPosition = (conn.FlowPosition + 0.02 * Speed * conn.Activation) % 1.0;
        }
    }

    private void CompleteProcess()
    {
        _timer.Stop();
        IsRunning = false;
        StatusChanged?.Invoke(this, "思考完成");
        AddStep("完成", "思考过程结束，保留核心语义节点", "#C65300");
        ProcessCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void AddNode(BrainNode node)
    {
        _allNodes.Add(node);
        Nodes.Add(node);
    }

    private void AddConnection(BrainNode source, BrainNode target, double weight)
    {
        var conn = new BrainConnection
        {
            SourceId = source.Id,
            TargetId = target.Id,
            Weight = weight,
            Activation = 0.1
        };
        _allConnections.Add(conn);
        Connections.Add(conn);
    }

    private void AddStep(string phase, string description, string color)
    {
        Steps.Insert(0, new ThoughtStep
        {
            Time = DateTime.Now,
            Phase = phase,
            Description = description,
            Color = color
        });
    }

    private static string Truncate(string s, int maxLen)
        => s.Length <= maxLen ? s : s[..maxLen] + "...";

    public BrainNode? FindNode(string id) => _allNodes.FirstOrDefault(n => n.Id == id);
}
