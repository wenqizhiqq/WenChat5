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
    private BrainNode? _sentenceNode;
    private double _waveTime;
    private bool _autoMode;
    private readonly DispatcherTimer _autoPulseTimer;
    private readonly List<BrainNode> _autoFocusNodes = new();
    private const int MaxAutoNodes = 80;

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
        _autoPulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
        _autoPulseTimer.Tick += (_, _) => AutoPulse();
    }

    /// <summary>
    /// 启动自发思考：不依赖输入，持续选择概念、激活节点并建立连线。
    /// </summary>
    public void StartAuto()
    {
        Reset();
        _autoMode = true;
        IsRunning = true;
        _sentenceNode = new BrainNode
        {
            Label = "自发思考",
            Type = NodeType.Sentence,
            X = _canvasWidth / 2,
            Y = _canvasHeight / 2,
            BaseX = _canvasWidth / 2,
            BaseY = _canvasHeight / 2,
            Radius = 52,
            Activation = 1,
            WaveAmplitude = 4,
            WaveSpeed = 0.5,
            CreatedAt = DateTime.Now,
            LastActivated = DateTime.Now
        };
        AddNode(_sentenceNode);
        StatusChanged?.Invoke(this, "自发思考中：神经元持续联想...");
        AutoPulse();
        _timer.Start();
        _autoPulseTimer.Start();
    }

    /// <summary>
    /// 一次自发思考脉冲：随机选一个概念，激活它和它的图谱邻居，建立连线。
    /// </summary>
    private void AutoPulse()
    {
        if (!_autoMode || !_graph.IsLoaded || _graph.NodeCount == 0) return;

        var centerX = _canvasWidth / 2;
        var centerY = _canvasHeight / 2;

        // 随机选一个概念作为本轮"念头"，偏向已有节点的邻居以延续思考
        RetrievedConcept focus;
        if (_autoFocusNodes.Count > 0 && _random.NextDouble() < 0.6)
        {
            var last = _autoFocusNodes[_random.Next(_autoFocusNodes.Count)];
            var idx = _graph.Graph.Nodes.FindIndex(n => n.Word == last.Label);
            var candidates = idx >= 0 ? _graph.GetNeighbors(idx, 8) : new List<RetrievedConcept>();
            focus = candidates.Count > 0
                ? candidates[_random.Next(candidates.Count)]
                : new RetrievedConcept { Node = _graph.Graph.Nodes[_random.Next(_graph.NodeCount)], Index = _random.Next(_graph.NodeCount) };
        }
        else
        {
            var idx = _random.Next(_graph.NodeCount);
            focus = new RetrievedConcept { Node = _graph.Graph.Nodes[idx], Index = idx };
        }

        var focusNode = GetOrCreateAutoNode(focus.Node.Word, centerX, centerY, NodeType.Input);
        focusNode.Activation = 1;
        focusNode.IsPulsing = true;
        focusNode.LastActivated = DateTime.Now;

        // 激活它的真实邻居
        var neighbors = _graph.GetNeighbors(focus.Index, 6);
        var activated = new List<BrainNode> { focusNode };
        foreach (var nb in neighbors.Take(5))
        {
            if (nb.Node.Word == focus.Node.Word) continue;
            var node = GetOrCreateAutoNode(nb.Node.Word, centerX, centerY, NodeType.Association);
            node.Activation = 0.7 + _random.NextDouble() * 0.3;
            node.IsPulsing = true;
            node.LastActivated = DateTime.Now;
            activated.Add(node);
            ConnectIfMissing(focusNode, node, 0.6 + nb.Score * 0.3, nb.Relation);
        }

        // 邻居之间也互相连线（形成联想网络）
        for (int i = 1; i < activated.Count; i++)
            for (int j = i + 1; j < activated.Count; j++)
                if (_random.NextDouble() < 0.4)
                    ConnectIfMissing(activated[i], activated[j], 0.4 + _random.NextDouble() * 0.3, "联想");

        _autoFocusNodes.Add(focusNode);
        if (_autoFocusNodes.Count > 12) _autoFocusNodes.RemoveAt(0);

        // 旧节点淡出并控制规模
        TrimAutoNodes();

        AddStep("自发联想", $"「{focus.Node.Word}」激活了 {activated.Count - 1} 个相关概念", "#6A1B9A");
        StatusChanged?.Invoke(this, $"自发思考：{focus.Node.Word} → 联想扩散中...");
    }

    private BrainNode GetOrCreateAutoNode(string word, double centerX, double centerY, NodeType type)
    {
        var existing = _allNodes.FirstOrDefault(n => n.Label == word);
        if (existing != null) return existing;

        var angle = _random.NextDouble() * Math.PI * 2;
        var radius = Math.Min(_canvasWidth, _canvasHeight) * (0.12 + _random.NextDouble() * 0.3);
        var node = new BrainNode
        {
            Label = word,
            Type = type,
            X = centerX + radius * Math.Cos(angle),
            Y = centerY + radius * Math.Sin(angle),
            BaseX = centerX + radius * Math.Cos(angle),
            BaseY = centerY + radius * Math.Sin(angle),
            Radius = 14 + _random.Next(0, 6),
            Activation = 0,
            PhaseOffset = _random.NextDouble() * Math.PI * 2,
            WaveAmplitude = 10 + _random.Next(0, 10),
            WaveSpeed = 0.6 + _random.NextDouble() * 0.8,
            CreatedAt = DateTime.Now,
            LastActivated = DateTime.Now
        };
        AddNode(node);
        return node;
    }

    private void TrimAutoNodes()
    {
        if (_allNodes.Count <= MaxAutoNodes) return;
        // 移除激活度最低、最老的普通节点（保留句子节点）
        var candidates = _allNodes
            .Where(n => n.Type != NodeType.Sentence && n.Activation < 0.25)
            .OrderBy(n => n.CreatedAt)
            .Take(_allNodes.Count - MaxAutoNodes + 10)
            .ToList();
        foreach (var node in candidates)
        {
            var conns = _allConnections.Where(c => c.SourceId == node.Id || c.TargetId == node.Id).ToList();
            foreach (var c in conns)
            {
                _allConnections.Remove(c);
                Connections.Remove(c);
            }
            _allNodes.Remove(node);
            Nodes.Remove(node);
            _autoFocusNodes.Remove(node);
        }
    }

    public void SetCanvasSize(double width, double height)
    {
        _canvasWidth = width;
        _canvasHeight = height;
    }

    public void Start(string input)
    {
        Reset();
        _autoMode = false;
        _autoPulseTimer.Stop();
        _currentInput = input;
        IsRunning = true;
        _elapsed = TimeSpan.Zero;
        _currentPhase = 0;

        _retrievedConcepts.Clear();
        if (_graph.IsLoaded)
            _retrievedConcepts.AddRange(_graph.Retrieve(input, 6));

        CreateSentenceNode(input);

        // 从句子中提取字词（真实分词 + 图谱命中词）
        var words = ExtractWords(input);
        CreateInputNodes(words);

        AddStep("输入", $"接收到输入：\"{Truncate(input, 30)}\"", "#1565C0");
        AddStep("检索", _graph.IsLoaded
            ? $"从 {_graph.NodeCount} 个概念节点中检索到 {_retrievedConcepts.Count} 个相关概念；拆出 {words.Count} 个字词"
            : $"拆出 {words.Count} 个字词", "#1565C0");
        StatusChanged?.Invoke(this, "阶段 1/4：句子居中，拆解字词...");
        _timer.Start();
    }

    /// <summary>
    /// 基于已有网络继续思考：保留所有历史节点和连线，只激活相关节点并补充新连线。
    /// </summary>
    public void ContinueWith(string input)
    {
        _autoMode = false;
        _autoPulseTimer.Stop();
        _timer.Stop();
        _currentInput = input;
        _elapsed = TimeSpan.Zero;
        _currentPhase = 0;

        _retrievedConcepts.Clear();
        if (_graph.IsLoaded)
            _retrievedConcepts.AddRange(_graph.Retrieve(input, 8));

        var centerX = _canvasWidth / 2;
        var centerY = _canvasHeight / 2;

        // 更新中心句子为新输入（沿用旧节点，不重建）
        if (_sentenceNode != null)
        {
            _sentenceNode.Label = input.Length > 18 ? input[..18] + "…" : input;
            _sentenceNode.Activation = 1;
            _sentenceNode.IsPulsing = true;
        }

        // 已有节点词 -> 节点 的索引（保留历史）
        var existingByWord = _allNodes.ToDictionary(n => n.Label, n => n);

        // 把历史节点设为低激活（保留但变暗），等待重新点亮
        foreach (var node in _allNodes)
        {
            node.IsPulsing = false;
            node.Activation = Math.Max(0.12, node.Activation * 0.5);
        }
        foreach (var conn in _allConnections)
            conn.Activation = Math.Max(0.08, conn.Activation * 0.5);

        // 逐个处理检索到的概念：已有则激活，不存在则新建并连到已有节点
        var newlyActivated = new List<BrainNode>();
        int added = 0;
        foreach (var concept in _retrievedConcepts)
        {
            var word = concept.Node.Word;
            BrainNode node;
            if (existingByWord.TryGetValue(word, out var existing))
            {
                node = existing;
                node.IsPulsing = true;
                node.LastActivated = DateTime.Now;
            }
            else
            {
                var angle = _random.NextDouble() * Math.PI * 2;
                var radius = Math.Min(_canvasWidth, _canvasHeight) * (0.18 + _random.NextDouble() * 0.2);
                node = new BrainNode
                {
                    Label = word,
                    Type = NodeType.Association,
                    X = centerX + radius * Math.Cos(angle),
                    Y = centerY + radius * Math.Sin(angle),
                    BaseX = centerX + radius * Math.Cos(angle),
                    BaseY = centerY + radius * Math.Sin(angle),
                    Radius = 16 + _random.Next(0, 5),
                    Activation = 0,
                    PhaseOffset = _random.NextDouble() * Math.PI * 2,
                    WaveAmplitude = 10 + _random.Next(0, 8),
                    WaveSpeed = 0.7 + _random.NextDouble() * 0.6,
                    CreatedAt = DateTime.Now,
                    LastActivated = DateTime.Now
                };
                AddNode(node);
                existingByWord[word] = node;
                added++;
            }
            newlyActivated.Add(node);
        }

        // 基于图谱边，把新激活节点彼此连接，并连到最相关的历史节点
        var edgeWeight = new Dictionary<(int, int), double>();
        var edgeKind = new Dictionary<(int, int), string>();
        foreach (var e in _graph.Graph.Edges)
        {
            var key = (Math.Min(e.Source, e.Target), Math.Max(e.Source, e.Target));
            edgeWeight[key] = e.Weight;
            edgeKind[key] = e.Kind;
        }

        for (int i = 0; i < newlyActivated.Count; i++)
        {
            for (int j = i + 1; j < newlyActivated.Count; j++)
            {
                var a = _retrievedConcepts[i];
                var b = _retrievedConcepts[j];
                var key = (Math.Min(a.Index, b.Index), Math.Max(a.Index, b.Index));
                if (edgeWeight.TryGetValue(key, out var w) && w > 0.4)
                {
                    var kind = edgeKind.GetValueOrDefault(key, "关联");
                    ConnectIfMissing(newlyActivated[i], newlyActivated[j], 0.6 + w * 0.3, kind);
                }
            }
        }

        // 连到已有网络中激活度最高的历史节点（延续旧连线思考）
        var anchors = _allNodes
            .Where(n => !newlyActivated.Contains(n) && n.Type != NodeType.Sentence)
            .OrderByDescending(n => n.Activation)
            .Take(3)
            .ToList();
        foreach (var anchor in anchors)
            foreach (var node in newlyActivated.Take(4))
                ConnectIfMissing(anchor, node, 0.45 + _random.NextDouble() * 0.3);

        AddStep("继续思考", $"沿用已有 {_allConnections.Count} 条连线，激活 {newlyActivated.Count} 个概念，新增 {added} 个节点", "#6A1B9A");
        StatusChanged?.Invoke(this, "基于历史连线继续联想...");
        IsRunning = true;
        _timer.Start();
    }

    private void ConnectIfMissing(BrainNode a, BrainNode b, double weight, string kind = "关联")
    {
        if (a.Id == b.Id) return;
        var exists = _allConnections.Any(c =>
            (c.SourceId == a.Id && c.TargetId == b.Id) ||
            (c.SourceId == b.Id && c.TargetId == a.Id));
        if (!exists)
            AddConnection(a, b, weight, kind);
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

    /// <summary>
    /// 从长期记忆里恢复上一次的节点与连线（重启软件后"回忆"）。
    /// 恢复后可用 <see cref="ResumeAuto"/> 基于旧网络继续自发联想。
    /// </summary>
    public void Restore(IEnumerable<BrainNode> nodes, IEnumerable<BrainConnection> connections)
    {
        Reset();

        foreach (var node in nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Label)) continue;
            _allNodes.Add(node);
            Nodes.Add(node);
        }

        foreach (var conn in connections)
        {
            _allConnections.Add(conn);
            Connections.Add(conn);
        }

        _sentenceNode = _allNodes.FirstOrDefault(n => n.Type == NodeType.Sentence);

        _autoFocusNodes.Clear();
        _autoFocusNodes.AddRange(_allNodes
            .Where(n => n.Type != NodeType.Sentence)
            .OrderByDescending(n => n.Activation)
            .Take(8));

        // 复位到基准位置，让回忆出来的节点重新开始波动
        foreach (var node in _allNodes)
        {
            node.IsPulsing = false;
            node.X = node.BaseX;
            node.Y = node.BaseY;
        }

        AddStep("回忆", $"从长期记忆中恢复 {_allNodes.Count} 个概念、{_allConnections.Count} 条联想连线", "#2E7D32");
        StatusChanged?.Invoke(this, $"回忆起上次的 {_allNodes.Count} 个概念");
    }

    /// <summary>保留已有网络，直接恢复自发联想。</summary>
    public void ResumeAuto()
    {
        _autoMode = true;
        IsRunning = true;
        _timer.Start();
        _autoPulseTimer.Start();
        StatusChanged?.Invoke(this, "基于记忆继续自发联想...");
    }

    public void Reset()
    {
        _timer.Stop();
        _autoPulseTimer.Stop();
        _autoMode = false;
        IsRunning = false;
        Nodes.Clear();
        Connections.Clear();
        Steps.Clear();
        _allNodes.Clear();
        _allConnections.Clear();
        _inputNodes.Clear();
        _associationNodes.Clear();
        _outputNode = null;
        _sentenceNode = null;
        _waveTime = 0;
        _elapsed = TimeSpan.Zero;
        _currentPhase = 0;
        StatusChanged?.Invoke(this, "就绪");
    }

    private void CreateSentenceNode(string input)
    {
        var label = input.Length > 18 ? input[..18] + "…" : input;
        _sentenceNode = new BrainNode
        {
            Label = label,
            Type = NodeType.Sentence,
            X = _canvasWidth / 2,
            Y = _canvasHeight / 2,
            BaseX = _canvasWidth / 2,
            BaseY = _canvasHeight / 2,
            Radius = 52,
            Activation = 1,
            WaveAmplitude = 4,
            WaveSpeed = 0.5,
            PhaseOffset = 0,
            CreatedAt = DateTime.Now,
            LastActivated = DateTime.Now
        };
        AddNode(_sentenceNode);
    }

    private List<string> ExtractWords(string input)
    {
        var words = new List<string>();
        // 优先使用真实分词结果
        var segmented = _engine.Segment(input);
        foreach (var w in segmented)
        {
            if (!words.Contains(w)) words.Add(w);
        }
        // 补充句子中的单字（只取有语义的，去掉标点）
        if (words.Count < 6)
        {
            foreach (var ch in input)
            {
                if (ch >= '\u4e00' && ch <= '\u9fa5' && !words.Contains(ch.ToString()))
                    words.Add(ch.ToString());
                if (words.Count >= 8) break;
            }
        }
        return words.Take(8).ToList();
    }

    private void CreateInputNodes(List<string> words)
    {
        // 字词围绕中心句子环形分布
        var centerX = _canvasWidth / 2;
        var centerY = _canvasHeight / 2;
        var radiusX = Math.Min(_canvasWidth * 0.24, 200);
        var radiusY = Math.Min(_canvasHeight * 0.30, 180);
        var count = Math.Max(words.Count, 1);

        for (int i = 0; i < words.Count; i++)
        {
            var angle = 2 * Math.PI * i / count - Math.PI / 2;
            var x = centerX + radiusX * Math.Cos(angle);
            var y = centerY + radiusY * Math.Sin(angle);
            var node = new BrainNode
            {
                Label = words[i],
                Type = NodeType.Input,
                X = x,
                Y = y,
                BaseX = x,
                BaseY = y,
                Radius = 22,
                Activation = 0,
                PhaseOffset = i * 0.7,
                WaveAmplitude = 10 + _random.Next(0, 8),
                WaveSpeed = 0.8 + _random.NextDouble() * 0.5,
                CreatedAt = DateTime.Now,
                LastActivated = DateTime.Now
            };
            AddNode(node);
            _inputNodes.Add((words[i], node));

            // 句子中心 → 字词 的连线
            if (_sentenceNode != null)
                AddConnection(_sentenceNode, node, 0.7);
        }

        AddStep("分词", $"句子拆解为 {words.Count} 个字词单元：{string.Join(" / ", words)}", "#1565C0");
    }

    private void CreateAssociationLayer()
    {
        // 为每个字词检索相关词，放在更外一圈
        var centerX = _canvasWidth / 2;
        var centerY = _canvasHeight / 2;
        var radiusX = Math.Min(_canvasWidth * 0.42, 380);
        var radiusY = Math.Min(_canvasHeight * 0.44, 280);
        var totalAssocs = 0;

        var wordIndex = 0;
        foreach (var (word, wordNode) in _inputNodes)
        {
            // 用词林同义关系获取相关概念（优先）和关系类型
            var related = new List<RetrievedConcept>();
            if (_graph.IsLoaded)
            {
                var idx = _graph.Graph.Nodes.FindIndex(n => n.Word == word);
                if (idx >= 0)
                    related = _graph.GetNeighbors(idx, 12)
                        .Where(r => r.Node.Word != word && r.Node.Word.Length >= 1)
                        .OrderByDescending(r => r.Score)
                        .Take(4)
                        .ToList();
                if (related.Count == 0)
                    related = _graph.Retrieve(word, 4);
                if (related.Count == 0)
                    related = _engine.GetAssociations(word, 3).Select(a =>
                        new RetrievedConcept { Node = new KnowledgeNode { Word = a }, Relation = "联想" }).ToList();
            }
            else
            {
                related = _engine.GetAssociations(word, 3).Select(a =>
                    new RetrievedConcept { Node = new KnowledgeNode { Word = a }, Relation = "联想" }).ToList();
            }

            for (int k = 0; k < related.Count; k++)
            {
                var assocWord = related[k].Node.Word;
                // 避免重复节点
                if (_associationNodes.Any(n => n.Label == assocWord)) continue;

                var angle = 2 * Math.PI * wordIndex / Math.Max(_inputNodes.Count * 3, 1) - Math.PI / 2;
                var x = centerX + radiusX * Math.Cos(angle) + _random.Next(-20, 20);
                var y = centerY + radiusY * Math.Sin(angle) + _random.Next(-20, 20);
                var node = new BrainNode
                {
                    Label = assocWord,
                    Type = NodeType.Association,
                    X = x,
                    Y = y,
                    BaseX = x,
                    BaseY = y,
                    Radius = 15 + _random.Next(0, 5),
                    Activation = 0,
                    PhaseOffset = _random.NextDouble() * Math.PI * 2,
                    WaveAmplitude = 12 + _random.Next(0, 10),
                    WaveSpeed = 0.7 + _random.NextDouble() * 0.8,
                    CreatedAt = DateTime.Now,
                    LastActivated = DateTime.Now
                };
                AddNode(node);
                _associationNodes.Add(node);

                // 字词 → 相关词 的连线（带真实关系类型）
                var relKind = related[k].Relation;
                var weight = relKind == "同义关系" ? 0.9 : 0.5 + _random.NextDouble() * 0.4;
                AddConnection(wordNode, node, weight, relKind);
                wordIndex++;
                totalAssocs++;
            }
        }

        AddStep("联想", $"每个字词沿知识图谱关联 {totalAssocs} 个相关词", "#6A1B9A");
        StatusChanged?.Invoke(this, "阶段 2/4：字词向相关词扩散联想...");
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
        var outX = _canvasWidth / 2 + Math.Min(_canvasWidth * 0.42, 380) + 10;
        var outY = _canvasHeight / 2;
        _outputNode = new BrainNode
        {
            Label = label.Length > 10 ? label[..10] : label,
            Type = NodeType.Output,
            X = outX,
            Y = outY,
            BaseX = outX,
            BaseY = outY,
            Radius = 30,
            Activation = 0,
            PhaseOffset = 1.5,
            WaveAmplitude = 6,
            WaveSpeed = 0.6,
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

        if (!_autoMode)
        {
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
        }
        else
        {
            // 自发模式：节点激活度缓慢衰减（由下一次脉冲重新点亮）
            foreach (var node in _allNodes)
            {
                if (node.Activation > 0.1)
                    node.Activation = Math.Max(0.1, node.Activation - 0.004 * Speed);
            }
            foreach (var conn in _allConnections)
            {
                if (conn.Activation > 0.08)
                    conn.Activation = Math.Max(0.08, conn.Activation - 0.003 * Speed);
            }
        }

        UpdateActivations(dt);
        UpdateWave(dt);
        UpdateFlowParticles(dt);
    }

    private void UpdateWave(double dt)
    {
        _waveTime += 0.03 * Speed;
        foreach (var node in _allNodes)
        {
            // 起起落落：基于基准位置的上下正弦波动 + 轻微左右摆动
            var wave = Math.Sin(_waveTime * node.WaveSpeed + node.PhaseOffset);
            node.Y = node.BaseY + wave * node.WaveAmplitude;
            node.X = node.BaseX + Math.Cos(_waveTime * node.WaveSpeed * 0.6 + node.PhaseOffset) * node.WaveAmplitude * 0.35;

            // 激活度也随波动轻微起伏，产生明暗呼吸效果
            if (node.Type != NodeType.Sentence && node.Activation > 0.1)
            {
                var glow = 0.85 + 0.15 * Math.Sin(_waveTime * 1.5 + node.PhaseOffset);
                node.Activation = Math.Clamp(node.Activation * 0.98 + glow * 0.02, 0.05, 1);
            }
        }
    }

    private void PhaseInput(double t)
    {
        if (_sentenceNode != null)
        {
            _sentenceNode.Activation = Math.Clamp(0.9 + 0.1 * Math.Sin(_waveTime), 0.8, 1);
            _sentenceNode.IsPulsing = true;
        }

        for (int i = 0; i < _inputNodes.Count; i++)
        {
            var node = _inputNodes[i].node;
            var activation = Math.Clamp((t - i * 0.22) * 2.0, 0, 1);
            node.Activation = activation;
            node.IsPulsing = activation > 0.1 && activation < 0.95;
            node.LastActivated = DateTime.Now;

            // 句子→字词的连线随字词激活
            if (_sentenceNode != null)
            {
                var conn = _allConnections.FirstOrDefault(c =>
                    c.SourceId == _sentenceNode.Id && c.TargetId == node.Id);
                if (conn != null) conn.Activation = Math.Clamp(activation, 0, 1);
            }
        }

        if (t > _inputNodes.Count * 0.22 + 0.8)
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

        if (t > _inputNodes.Count * 0.22 + 2.2)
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

        if (t > _inputNodes.Count * 0.22 + 4.0)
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

        if (t > _inputNodes.Count * 0.22 + 6.0)
            NextPhase();
    }

    private void PhaseForgetting(double t)
    {
        if (!AutoForget) return;

        if (t > _inputNodes.Count * 0.22 + 12.0)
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
        _elapsed = TimeSpan.FromSeconds(_inputNodes.Count * 0.22 + _currentPhase * 1.8);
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
        StatusChanged?.Invoke(this, "思考完成，恢复自发思考");
        AddStep("完成", "思考过程结束，恢复自发联想", "#C65300");
        ProcessCompleted?.Invoke(this, EventArgs.Empty);

        // 延迟恢复自发思考（DispatcherTimer 一次性）
        var resumeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        resumeTimer.Tick += (s, e) =>
        {
            resumeTimer.Stop();
            if (!IsRunning) StartAutoSoft();
        };
        resumeTimer.Start();
    }

    /// <summary>
    /// 软恢复自发思考：不清空已有网络，直接继续自动脉冲。
    /// </summary>
    private void StartAutoSoft()
    {
        _autoMode = true;
        IsRunning = true;
        _timer.Start();
        _autoPulseTimer.Start();
        StatusChanged?.Invoke(this, "自发思考中：神经元持续联想...");
    }

    private void AddNode(BrainNode node)
    {
        _allNodes.Add(node);
        Nodes.Add(node);
    }

    private void AddConnection(BrainNode source, BrainNode target, double weight, string kind = "关联")
    {
        // 强权重来自词林同义关系，标记出来以便醒目显示
        if (kind == "关联" && weight >= 0.88) kind = "同义关系";
        var conn = new BrainConnection
        {
            SourceId = source.Id,
            TargetId = target.Id,
            Weight = weight,
            Kind = kind,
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
