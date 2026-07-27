using System.Text;
using Studio.Prompts;
using Studio.Rules;
using Studio.Skills;

namespace Studio.Indexer;

public sealed class WorkspaceIndex
{
    public static WorkspaceIndex Instance { get; } = new();

    private WorkspaceIndex() { }

    private Dictionary<string, DateTime> _fileTimestamps = new(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, SkillInfo> _skillsByName = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, RuleRecord> _rulesByName = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, DecisionRecord> _decisionsById = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, DecisionRecord> _decisionsByQuestion = new();
    private List<ProjectInfo> _projects = [];
    private List<PromptTemplate> _prompts = [];

    private string? _cachedTree;
    private DateTime _treeGeneratedAt;
    private string _treeProjectDir = "";

    private bool _initialized;

    private static readonly object SyncLock = new();

    public void Initialize()
    {
        lock (SyncLock)
        {
            IndexAll();
            _initialized = true;
        }
    }

    private void IndexAll()
    {
        var timestamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        _skillsByName = [];
        _rulesByName = [];
        _decisionsById = [];
        _decisionsByQuestion = [];
        _prompts = [];
        _projects = ProjectWorkspace.GetProjects().ToList();
        _cachedTree = null;

        var root = ProjectWorkspace.RootDirectory;

        ScanSkills(root, timestamps);
        ScanRules(root, timestamps);
        ScanDecisions(root, timestamps);
        ScanPrompts(root, timestamps);

        _fileTimestamps = timestamps;
    }

    private void ScanSkills(string root, Dictionary<string, DateTime> timestamps)
    {
        string dir = SkillLoader.SkillsDirectory;
        if (!Directory.Exists(dir)) return;

        var allFiles = new List<(string path, SkillSourceType type)>();
        allFiles.AddRange(Directory.GetFiles(dir, "*.md").Select(f => (f, SkillSourceType.Flat)));
        allFiles.AddRange(Directory.GetDirectories(dir)
            .Select(d => (Path.Combine(d, "SKILL.md"), SkillSourceType.Directory))
            .Where(t => File.Exists(t.Item1)));

        foreach (var (path, type) in allFiles)
        {
            timestamps[path] = File.GetLastWriteTimeUtc(path);
            var skill = SkillLoader.ParseSkillFile(path, type);
            if (skill is not null)
                _skillsByName[skill.Name] = skill;
        }
    }

    private void ScanRules(string root, Dictionary<string, DateTime> timestamps)
    {
        string dir = RuleLoader.RulesDirectory;
        if (!Directory.Exists(dir)) return;

        foreach (string file in Directory.GetFiles(dir, "*.md"))
        {
            timestamps[file] = File.GetLastWriteTimeUtc(file);
            var rule = RuleLoader.ParseRuleFile(file);
            if (rule is not null)
                _rulesByName[rule.Name] = rule;
        }
    }

    private void ScanDecisions(string root, Dictionary<string, DateTime> timestamps)
    {
        string dir = Rules.DecisionStore.DecisionsDirectory;
        if (!Directory.Exists(dir)) return;

        foreach (string file in Directory.GetFiles(dir, "*.md"))
        {
            timestamps[file] = File.GetLastWriteTimeUtc(file);
            var decision = Rules.DecisionStore.ParseDecisionFile(file);
            if (decision is not null)
            {
                _decisionsById[decision.Id] = decision;
                _decisionsByQuestion[decision.Question.Trim().ToLowerInvariant()] = decision;
            }
        }
    }

    private void ScanPrompts(string root, Dictionary<string, DateTime> timestamps)
    {
        string dir = Path.Combine(root, ".studio", "prompts");
        if (!Directory.Exists(dir)) return;

        foreach (string file in Directory.GetFiles(dir, "*.md"))
        {
            timestamps[file] = File.GetLastWriteTimeUtc(file);
            var prompt = PromptStore.LoadFromFile(file);
            if (prompt is not null)
                _prompts.Add(prompt);
        }
    }

    public IReadOnlyList<SkillInfo> GetSkills() => EnsureLoaded(() => _skillsByName.Values.ToList());

    public IReadOnlyList<RuleRecord> GetRules() => EnsureLoaded(() => _rulesByName.Values.ToList());

    public IReadOnlyList<DecisionRecord> GetDecisions() => EnsureLoaded(() => _decisionsById.Values.ToList());

    public IReadOnlyList<ProjectInfo> GetProjects() => EnsureLoaded(() => _projects);

    public IReadOnlyList<PromptTemplate> GetPrompts() => EnsureLoaded(() => _prompts);

    public SkillInfo? FindSkill(string name) =>
        EnsureLoaded(() => _skillsByName.TryGetValue(name, out var s) ? s : null);

    public RuleRecord? FindRule(string name) =>
        EnsureLoaded(() => _rulesByName.TryGetValue(name, out var r) ? r : null);

    public DecisionRecord? FindDecision(string id) =>
        EnsureLoaded(() => _decisionsById.TryGetValue(id, out var d) ? d : null);

    public DecisionRecord? FindDecisionByQuestion(string question)
    {
        string key = question.Trim().ToLowerInvariant();
        return EnsureLoaded(() => _decisionsByQuestion.TryGetValue(key, out var d) ? d : null);
    }

    public List<SkillInfo> SearchSkills(string query)
    {
        string q = query.Trim().ToLowerInvariant();
        return EnsureLoaded(() => _skillsByName.Values
            .Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .ToList());
    }

    public List<RuleRecord> SearchRules(string query)
    {
        string q = query.Trim().ToLowerInvariant();
        return EnsureLoaded(() => _rulesByName.Values
            .Where(r =>
                r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .ToList());
    }

    public List<DecisionRecord> SearchDecisions(string query, string? target = null)
    {
        string q = query.Trim().ToLowerInvariant();
        return EnsureLoaded(() => _decisionsById.Values
            .Where(d =>
            {
                if (target is not null &&
                    !string.IsNullOrWhiteSpace(d.Target) &&
                    !d.Target.Equals(target, StringComparison.OrdinalIgnoreCase))
                    return false;

                return d.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       d.Question.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       (d.Context is not null && d.Context.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                       d.Answer.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       (d.Project is not null && d.Project.Contains(q, StringComparison.OrdinalIgnoreCase));
            })
            .ToList());
    }

    public string GetWorkspaceTree(int maxDepth = 4)
    {
        string projectDir = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory;

        if (_cachedTree is not null && _treeProjectDir == projectDir &&
            (DateTime.UtcNow - _treeGeneratedAt).TotalSeconds < 5)
            return _cachedTree;

        var sb = new StringBuilder();
        sb.AppendLine("Project structure:");
        BuildTree(sb, projectDir, "", 0, maxDepth);
        _cachedTree = sb.ToString();
        _treeGeneratedAt = DateTime.UtcNow;
        _treeProjectDir = projectDir;
        return _cachedTree;
    }

    public void Invalidate(string? entityType = null)
    {
        lock (SyncLock)
        {
            if (entityType is null)
            {
                _fileTimestamps = [];
                _skillsByName = [];
                _rulesByName = [];
                _decisionsById = [];
                _decisionsByQuestion = [];
                _projects = [];
                _prompts = [];
                _cachedTree = null;
                _initialized = false;
                return;
            }

            switch (entityType.ToLowerInvariant())
            {
                case "skill":
                case "skills":
                    _skillsByName = [];
                    _fileTimestamps = _fileTimestamps.Where(kv => !kv.Key.Contains("skills", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                    break;
                case "rule":
                case "rules":
                    _rulesByName = [];
                    _fileTimestamps = _fileTimestamps.Where(kv => !kv.Key.Contains("rules", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                    break;
            case "decision":
            case "decisions":
                _decisionsById = [];
                _decisionsByQuestion = [];
                _fileTimestamps = _fileTimestamps.Where(kv => !kv.Key.Contains("decisions", StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                break;
            case "prompt":
            case "prompts":
                _prompts = [];
                _fileTimestamps = _fileTimestamps.Where(kv => !kv.Key.Contains("prompts", StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                break;
            }
        }
    }

    public void InvalidateTree()
    {
        _cachedTree = null;
    }

    private T EnsureLoaded<T>(Func<T> getter)
    {
        if (!_initialized)
        {
            Initialize();
        }
        return getter();
    }

    private static readonly HashSet<string> IgnoreDirs =
    [
        "node_modules", ".git", "bin", "obj", ".nuget", "packages",
        ".next", "dist", "build", ".cache", ".vscode", ".idea"
    ];

    private static readonly HashSet<string> IgnoreExtensions =
    [
        ".exe", ".dll", ".pdb", ".so", ".dylib", ".nupkg",
        ".png", ".jpg", ".jpeg", ".gif", ".ico", ".svg",
        ".woff", ".woff2", ".ttf", ".eot", ".otf"
    ];

    private static void BuildTree(StringBuilder sb, string dir, string prefix, int depth, int maxDepth)
    {
        if (depth > maxDepth) return;

        string[] entries;
        try { entries = Directory.GetFileSystemEntries(dir); }
        catch { sb.AppendLine($"{prefix}[error reading directory]"); return; }

        var dirs = new List<string>();
        var files = new List<string>();

        foreach (string entry in entries)
        {
            string name = Path.GetFileName(entry);
            if (IgnoreDirs.Contains(name)) continue;
            if (Directory.Exists(entry))
                dirs.Add(name);
            else if (!IgnoreExtensions.Contains(Path.GetExtension(name).ToLowerInvariant()))
                files.Add(name);
        }

        dirs.Sort(StringComparer.OrdinalIgnoreCase);
        files.Sort(StringComparer.OrdinalIgnoreCase);

        foreach (string d in dirs)
        {
            sb.AppendLine($"{prefix}  {d}/");
            BuildTree(sb, Path.Combine(dir, d), prefix + "  ", depth + 1, maxDepth);
        }

        foreach (string f in files)
            sb.AppendLine($"{prefix}  {f}");
    }
}
