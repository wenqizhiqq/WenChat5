using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using WenChat5.Models;

namespace WenChat5.Services;

public class KnowledgeGraphService
{
    private KnowledgeGraphData _graph = new();
    private readonly Dictionary<string, List<int>> _wordIndex = new();
    private readonly Dictionary<string, List<int>> _charIndex = new();
    private readonly Dictionary<string, List<int>> _categoryIndex = new();
    private readonly List<List<int>> _adjacency = new();
    private bool _loaded;

    public bool IsLoaded => _loaded;
    public KnowledgeGraphData Graph => _graph;
    public int NodeCount => _graph.Nodes.Count;
    public int EdgeCount => _graph.Edges.Count;

    public void Load(string path)
    {
        if (!File.Exists(path)) return;

        var json = File.ReadAllText(path);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var data = JsonSerializer.Deserialize<KnowledgeGraphData>(json, options);
        if (data == null || data.Nodes.Count == 0) return;

        _graph = data;
        BuildIndexes();
        _loaded = true;
    }

    private void BuildIndexes()
    {
        _wordIndex.Clear();
        _charIndex.Clear();
        _categoryIndex.Clear();
        _adjacency.Clear();

        for (int i = 0; i < _graph.Nodes.Count; i++)
        {
            var node = _graph.Nodes[i];

            if (!_wordIndex.TryGetValue(node.Word, out var list))
                _wordIndex[node.Word] = list = new List<int>();
            list.Add(i);

            foreach (var ch in node.Word.Where(c => c >= '\u4e00' && c <= '\u9fa5'))
            {
                if (!_charIndex.TryGetValue(ch.ToString(), out var clist))
                    _charIndex[ch.ToString()] = clist = new List<int>();
                clist.Add(i);
            }

            if (!_categoryIndex.TryGetValue(node.Category, out var catList))
                _categoryIndex[node.Category] = catList = new List<int>();
            catList.Add(i);

            _adjacency.Add(new List<int>());
        }

        foreach (var edge in _graph.Edges)
        {
            if (edge.Source >= 0 && edge.Source < _adjacency.Count &&
                edge.Target >= 0 && edge.Target < _adjacency.Count)
            {
                _adjacency[edge.Source].Add(edge.Target);
                _adjacency[edge.Target].Add(edge.Source);
            }
        }
    }

    public string GetRelativePath()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        return Path.Combine(baseDir, "Data", "knowledge_graph.json");
    }

    public List<RetrievedConcept> Retrieve(string input, int maxCount = 12)
    {
        var results = new List<RetrievedConcept>();
        if (!_loaded || string.IsNullOrWhiteSpace(input)) return results;

        var scored = new Dictionary<int, double>();
        var reason = new Dictionary<int, string>();

        // 1) 直接命中词条（最高分）
        foreach (var (word, indices) in _wordIndex)
        {
            if (word.Length >= 2 && input.Contains(word))
            {
                foreach (var idx in indices)
                {
                    var bonus = word.Length >= 4 ? 100 : 60;
                    scored[idx] = scored.GetValueOrDefault(idx) + bonus;
                    reason[idx] = "直接命中";
                }
            }
        }

        // 2) 单字命中（共享语素）
        foreach (var (ch, indices) in _charIndex)
        {
            if (!input.Contains(ch)) continue;
            if (indices.Count > 300) continue;
            foreach (var idx in indices.Take(30))
            {
                scored[idx] = scored.GetValueOrDefault(idx) + 5;
                if (!reason.ContainsKey(idx)) reason[idx] = "共享语素";
            }
        }

        // 3) 解释文本命中（语义检索）
        var tokens = Regex.Matches(input, @"[\u4e00-\u9fa5]{2}").Select(m => m.Value).Distinct().ToList();
        for (int i = 0; i < _graph.Nodes.Count; i++)
        {
            var desc = _graph.Nodes[i].Description;
            if (string.IsNullOrEmpty(desc)) continue;
            var hits = tokens.Count(t => desc.Contains(t));
            if (hits > 0)
            {
                scored[i] = scored.GetValueOrDefault(i) + hits * 12;
                if (!reason.ContainsKey(i)) reason[i] = "语义相似";
            }
        }

        foreach (var (idx, score) in scored)
        {
            results.Add(new RetrievedConcept
            {
                Index = idx,
                Node = _graph.Nodes[idx],
                Score = score,
                Relation = reason.GetValueOrDefault(idx, "关联")
            });
        }

        return results
            .OrderByDescending(r => r.Score)
            .Take(maxCount)
            .ToList();
    }

    public List<RetrievedConcept> GetNeighbors(int index, int maxCount = 10)
    {
        var result = new List<RetrievedConcept>();
        if (index < 0 || index >= _adjacency.Count) return result;

        foreach (var nidx in _adjacency[index].Distinct().Take(maxCount))
        {
            var edge = _graph.Edges.FirstOrDefault(e =>
                (e.Source == index && e.Target == nidx) || (e.Source == nidx && e.Target == index));
            result.Add(new RetrievedConcept
            {
                Index = nidx,
                Node = _graph.Nodes[nidx],
                Score = edge?.Weight ?? 0.5,
                Relation = edge?.Kind ?? "关联"
            });
        }
        return result.OrderByDescending(r => r.Score).ToList();
    }

    public string GetCategoryDescription(string category)
    {
        return category switch
        {
            "情感心理" => "情感与心理状态",
            "自然景物" => "自然与景物",
            "人物称谓" => "人物与称谓",
            "时间方位" => "时间与方位",
            "行为动作" => "行为与动作",
            "状态性质" => "状态与性质",
            "社会文化" => "社会与文化",
            "动物植物" => "动物与植物",
            "成语典故" => "成语与典故",
            _ => "一般概念"
        };
    }
}
