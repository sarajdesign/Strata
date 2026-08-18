using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Studio.Adapters;
using Studio.Indexer;
using Studio.Logging;
using Studio.Skills;

namespace Studio.Tools;

public static class ToolExecutor
{
    private static readonly List<int> BackgroundPids = [];
    public static string Execute(ToolCall call)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            string result = call.Name.ToLowerInvariant() switch
            {
                "write" => ExecuteWrite(call.Arguments),
                "edit" => ExecuteEdit(call.Arguments),
                "read" => ExecuteRead(call.Arguments),
                "bash" => ExecuteBash(call.Arguments),
                "discover_skills" => ExecuteDiscoverSkills(call.Arguments),
                "search_skills" => ExecuteSearchSkills(call.Arguments),
                "install_skill" => ExecuteInstallSkill(call.Arguments),
                "load_skill" => ExecuteLoadSkill(call.Arguments),
                "figma_status" => ExecuteFigmaStatus(call.Arguments),
                "figma_get_selection" => ExecuteFigmaGetSelection(call.Arguments),
                "figma_get_design_context" => ExecuteFigmaGetDesignContext(call.Arguments),
                "figma_get_design" => ExecuteFigmaGetDesign(call.Arguments),
                "design_lookup" => ExecuteDesignLookup(call.Arguments),
                "design_cache_clear" => ExecuteDesignCacheClear(call.Arguments),
                "figma_get_design_image" => ExecuteFigmaGetDesignImage(call.Arguments),
                "verify_design" => ExecuteVerifyDesign(call.Arguments),
                "search_decisions" => ExecuteSearchDecisions(call.Arguments),
                "request_decision" => ExecuteRequestDecision(call.Arguments),
                "adapter_info" => ExecuteAdapterInfo(call.Arguments),
                "adapter_scaffold" => ExecuteAdapterScaffold(call.Arguments),
                _ => $"Unknown tool: {call.Name}"
            };
            sw.Stop();
            Logger.Info(LogCategory.Tool, $"{call.Name} ({sw.ElapsedMilliseconds}ms)",
                $"{{\"resultLen\":{result.Length}}}");
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            Logger.Error(LogCategory.Tool, $"{call.Name} failed ({sw.ElapsedMilliseconds}ms): {ex.Message}");
            return $"Error executing {call.Name}: {ex.Message}";
        }
    }

    private static string ExecuteWrite(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;
        string content = root.GetProperty("content").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        string dir = Path.GetDirectoryName(filePath)!;
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        bool existed = File.Exists(filePath);
        File.WriteAllText(filePath, content);

        WorkspaceIndex.Instance.InvalidateTree();

        return existed
            ? $"File overwritten: {filePath}"
            : $"File created: {filePath}";
    }

    private static string ExecuteEdit(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;
        string oldString = root.GetProperty("oldString").GetString()!;
        string newString = root.GetProperty("newString").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        if (!File.Exists(filePath))
            return $"Error: File not found: {filePath}";

        string text = File.ReadAllText(filePath);

        int index = text.IndexOf(oldString, StringComparison.Ordinal);
        if (index < 0)
            return "Error: oldString not found in file";

        text = text[..index] + newString + text[(index + oldString.Length)..];
        File.WriteAllText(filePath, text);

        WorkspaceIndex.Instance.InvalidateTree();

        return $"Edited {filePath}";
    }

    private static string ExecuteRead(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        string? cached = ReadCache.Get(filePath);
        if (cached is not null)
            return cached;

        if (!File.Exists(filePath))
            return $"Error: File not found: {filePath}";

        string content = File.ReadAllText(filePath);
        ReadCache.Set(filePath, content);
        return content;
    }

    private static readonly HashSet<string> InteractivePrefixes =
    [
        "npm create", "npx create",
        "create-vite", "create-react-app", "create-next-app",
        "yarn create", "pnpm create", "bun create"
    ];

    private static string? CheckInteractive(string command)
    {
        string trimmed = command.Trim().ToLowerInvariant();
        foreach (var prefix in InteractivePrefixes)
        {
            if (trimmed.StartsWith(prefix) || trimmed.Contains($" {prefix}"))
                return prefix;
        }
        return null;
    }

    private static string ExecuteBash(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string command = root.GetProperty("command").GetString()!;
        bool background = root.TryGetProperty("background", out var bgEl) && bgEl.GetBoolean();

        string? blocked = CheckInteractive(command);
        if (blocked is not null)
            return $"INTERACTIVE COMMAND BLOCKED: `{command}`\n\n" +
                   $"The command `{blocked}`* prompts for user input and will hang forever in this environment.\n" +
                   "Use the `scaffold` command instead (e.g., `scaffold vite <dir>` or `scaffold react <dir>`).\n" +
                   "For package.json creation, write the file directly using the write tool.";

        if (background)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pwsh",
                Arguments = $"-NoProfile -Command \"{command.Replace("\"", "\\\"")}\"",
                WorkingDirectory = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true
            };

            var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            process.Start();
            process.StandardInput.Close();
            BackgroundPids.Add(process.Id);

            return $"Background process started (PID: {process.Id}). The server is running — do NOT wait for it to exit, proceed with your next steps.";
        }

        string? cached = ReadCache.Get("bash:" + command);
        if (cached is not null)
            return cached;

        var psi2 = new ProcessStartInfo
        {
            FileName = "pwsh",
            Arguments = $"-NoProfile -Command \"{command.Replace("\"", "\\\"")}\"",
            WorkingDirectory = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process2 = new Process { StartInfo = psi2 };
        process2.Start();

        var output = new StringBuilder();
        output.Append(process2.StandardOutput.ReadToEnd());
        string error = process2.StandardError.ReadToEnd();
        process2.WaitForExit(60000);

        if (error.Length > 0)
            output.AppendLine($"stderr: {error}");

        output.AppendLine($"Exit code: {process2.ExitCode}");

        string result = output.ToString().Trim();
        ReadCache.Set("bash:" + command, result);
        return result;
    }

    private static bool HasFigmaSession()
    {
        var sessionId = Figma.FigmaBridge.GetActiveSessionId();
        if (sessionId is null)
        {
            Figma.FigmaBridge.SendToolRequest("ping", null);
            sessionId = Figma.FigmaBridge.GetActiveSessionId();
        }
        return sessionId is not null;
    }

    private static string ExecuteFigmaStatus(string argsJson)
    {
        string status = Figma.FigmaBridge.GetStatusReport();
        if (!HasFigmaSession())
            return "NO_PLUGIN: " + status;
        return status;
    }

    private static string ExecuteFigmaGetSelection(string argsJson)
    {
        if (!HasFigmaSession())
            return "ERROR: No Figma plugin connected. Cannot get selection. Tell the user: the Figma plugin must be connected to StudioCLI relay before translating designs. Ask them to open Figma desktop, launch the StudioCLI plugin, and try again.";

        return Figma.FigmaBridge.SendToolRequest("get_selection", null) ?? "No data returned from Figma.";
    }

    private static string ExecuteFigmaGetDesignContext(string argsJson)
    {
        if (!HasFigmaSession())
            return "ERROR: No Figma plugin connected. Cannot get design context. Tell the user: the Figma plugin must be connected to StudioCLI relay before translating designs. Ask them to open Figma desktop, launch the StudioCLI plugin, and try again.";

        string? nodeId = null;
        string detail = "compact";
        int maxDepth = -1;

        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            using var doc = JsonDocument.Parse(argsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("nodeId", out var nId))
                nodeId = nId.GetString();
            if (root.TryGetProperty("detail", out var det))
                detail = det.GetString() ?? "compact";
            if (root.TryGetProperty("maxDepth", out var depth))
                maxDepth = depth.GetInt32();
        }

        var args = new Dictionary<string, object?>
        {
            ["detail"] = detail,
            ["maxDepth"] = maxDepth
        };
        if (nodeId is not null)
            args["nodeId"] = nodeId;

        string jsonArgs = JsonSerializer.Serialize(args);

        var sessionId = Figma.FigmaBridge.GetActiveSessionId();
        if (sessionId is null)
        {
            Figma.FigmaBridge.SendToolRequest("ping", null);
            sessionId = Figma.FigmaBridge.GetActiveSessionId();
        }

        return Figma.FigmaBridge.SendToolRequest("get_design_context", jsonArgs) ?? "No data returned from Figma. Make sure the Figma plugin is connected.";
    }

    private static string ExecuteFigmaGetDesign(string argsJson)
    {
        string status = Figma.FigmaBridge.GetStatusReport();
        if (!HasFigmaSession())
            return "NO_PLUGIN: " + status;

        string? selection = Figma.FigmaBridge.SendToolRequest("get_selection", null);
        if (selection is null || selection.StartsWith("ERROR"))
            return "ERROR: " + (selection ?? "No selection returned from Figma.");

        string? nodeId = null;
        string detail = "full";
        int maxDepth = -1;

        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            using var doc = JsonDocument.Parse(argsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("detail", out var det))
                detail = det.GetString() ?? "full";
            if (root.TryGetProperty("maxDepth", out var depth))
                maxDepth = depth.GetInt32();
        }

        try
        {
            using var selDoc = JsonDocument.Parse(selection);
            var selRoot = selDoc.RootElement;
            if (selRoot.TryGetProperty("selection", out var selArray) && selArray.GetArrayLength() > 0)
                nodeId = selArray[0].GetProperty("id").GetString();
        }
        catch { }

        var args = new Dictionary<string, object?>
        {
            ["detail"] = detail,
            ["maxDepth"] = maxDepth
        };
        if (nodeId is not null)
            args["nodeId"] = nodeId;

        string jsonArgs = JsonSerializer.Serialize(args);

        string? designContext = Figma.FigmaBridge.SendToolRequest("get_design_context", jsonArgs);
        if (designContext is null)
            return "ERROR: No design context returned from Figma.";
        if (!designContext.TrimStart().StartsWith('{'))
            return "ERROR: " + designContext;

        string designIndex = Figma.DesignCache.Store(designContext);

        var result = new Dictionary<string, object?>
        {
            ["status"] = status,
            ["selection"] = selection,
            ["cachePath"] = Figma.DesignCache.CachePath,
            ["designIndex"] = designIndex
        };

        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    private static string ExecuteDesignLookup(string argsJson)
    {
        string? nodeName = null;
        int maxChars = 6000;

        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            using var doc = JsonDocument.Parse(argsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("nodeName", out var name))
                nodeName = name.GetString();
            if (root.TryGetProperty("maxChars", out var chars))
                maxChars = chars.GetInt32();
        }

        return Figma.DesignCache.Lookup(nodeName ?? "", maxChars);
    }

    private static string ExecuteDesignCacheClear(string argsJson)
    {
        return Figma.DesignCache.Clear();
    }

    private static string ExecuteFigmaGetDesignImage(string argsJson)
    {
        if (!HasFigmaSession())
            return "ERROR: No Figma plugin connected. Cannot render image. Tell the user: the Figma plugin must be connected to StudioCLI relay. Ask them to open Figma desktop, launch the StudioCLI plugin, and try again.";

        string? nodeId = null;
        string format = "png";
        double scale = 1;

        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            using var doc = JsonDocument.Parse(argsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("nodeId", out var nId))
                nodeId = nId.GetString();
            if (root.TryGetProperty("format", out var fmt))
                format = fmt.GetString() ?? "png";
            if (root.TryGetProperty("scale", out var sc))
                scale = sc.GetDouble();
        }

        if (string.IsNullOrWhiteSpace(nodeId))
            return "ERROR: nodeId is required. Get a node ID from figma_get_selection or figma_get_design_context first.";

        var args = new Dictionary<string, object?>
        {
            ["nodeId"] = nodeId,
            ["format"] = format,
            ["scale"] = scale
        };
        string jsonArgs = JsonSerializer.Serialize(args);

        return Figma.FigmaBridge.SendToolRequest("render_image", jsonArgs, 30) ?? "No data returned from Figma.";
    }

    private static string ExecuteVerifyDesign(string argsJson)
    {
        return VerifyDesignTool.Execute(argsJson);
    }

    private static string ExecuteDiscoverSkills(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var query = doc.RootElement.GetProperty("query").GetString()!;

        var results = SkillDiscoverer.Search(query);
        if (results.Count == 0)
            return "No skills found matching the query.";

        var sb = new StringBuilder();
        sb.AppendLine($"Found {results.Count} skills for '{query}':");
        sb.AppendLine();
        for (int i = 0; i < results.Count; i++)
        {
            var s = results[i];
            sb.AppendLine($"{i}. {s.Package} ({s.Installs} installs)");
        }
        sb.AppendLine();
        sb.AppendLine("To install a skill, use the install_skill tool with the package identifier.");

        return sb.ToString();
    }

    private static string ExecuteInstallSkill(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var package = doc.RootElement.GetProperty("package").GetString()!;

        string name = package.Contains('@') ? package.Split('@')[^1] : package;
        var skill = new DiscoveredSkill(package, name, "", 0);

        if (SkillDiscoverer.InstallAndImport(skill))
        {
            SkillLoader.Invalidate();

            var installed = SkillLoader.LoadAll();
            var match = installed.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"Installed skill '{name}' from {package}.");
                sb.AppendLine();
                sb.AppendLine($"--- {match.Name} ---");
                if (!string.IsNullOrWhiteSpace(match.Description))
                    sb.AppendLine(match.Description);
                sb.AppendLine();
                sb.AppendLine(match.Content);
                return sb.ToString();
            }

            return $"Installed skill '{name}' from {package}.";
        }

        return $"Failed to install {package}.";
    }

    private static string ExecuteSearchSkills(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        string query = doc.RootElement.GetProperty("query").GetString()!;

        var all = SkillLoader.LoadAll();
        string q = query.Trim().ToLowerInvariant();

        var results = all.Where(s =>
            s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            s.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            (s.Tags is not null && s.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)))
        ).ToList();

        if (results.Count == 0)
            return $"No installed skills match '{query}'. Use discover_skills to search the ecosystem.";

        var sb = new StringBuilder();
        sb.AppendLine($"Found {results.Count} installed skills matching '{query}':");
        sb.AppendLine();

        foreach (var skill in results)
        {
            string desc = skill.Description.Length > 120
                ? skill.Description[..117] + "..."
                : skill.Description;
            sb.AppendLine($"  {skill.Name} — {desc}");
        }

        sb.AppendLine();
        sb.AppendLine("To load full instructions, call load_skill with the skill name.");

        return sb.ToString();
    }

    private static string ExecuteLoadSkill(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        string name = doc.RootElement.GetProperty("name").GetString()!;

        var all = SkillLoader.LoadAll();
        var skill = all.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (skill is null)
            return $"ERROR: Skill '{name}' not found. Use discover_skills or install_skill first.";

        var sb = new StringBuilder();
        sb.AppendLine($"--- {skill.Name} ---");
        if (!string.IsNullOrWhiteSpace(skill.Description))
            sb.AppendLine(skill.Description);
        sb.AppendLine();
        sb.AppendLine(skill.Content);
        return sb.ToString();
    }

    private static string ExecuteSearchDecisions(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string query = root.GetProperty("query").GetString()!;
        string? target = root.TryGetProperty("target", out var t) ? t.GetString() : null;

        var results = Rules.DecisionStore.Search(query, target);

        if (results.Count == 0)
            return "No decisions found matching your query.";

        var sb = new StringBuilder();
        sb.AppendLine($"Found {results.Count} decisions for '{query}'{(target is not null ? $" [{target}]" : "")}:");
        sb.AppendLine();

        foreach (var d in results)
        {
            string targetTag = !string.IsNullOrWhiteSpace(d.Target) ? $" [{d.Target}]" : "";
            sb.AppendLine($"  [{d.Id}]{targetTag}");
            sb.AppendLine($"  Question: {d.Question}");
            sb.AppendLine($"  Answer:   {d.Answer}");
            if (!string.IsNullOrWhiteSpace(d.Context))
                sb.AppendLine($"  Context:  {d.Context}");
            if (!string.IsNullOrWhiteSpace(d.Project))
                sb.AppendLine($"  Project:  {d.Project}");
            sb.AppendLine($"  Created:  {d.CreatedAt:yyyy-MM-dd}");
            sb.AppendLine();
        }

        sb.AppendLine("To reuse: call request_decision with the matching key.");

        return sb.ToString();
    }

    private static string ExecuteRequestDecision(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string question = root.GetProperty("question").GetString()!;
        var options = root.GetProperty("options").EnumerateArray().Select(o => o.GetString()!).ToList();
        string? key = root.TryGetProperty("key", out var k) ? k.GetString() : null;
        string? context = root.TryGetProperty("context", out var c) ? c.GetString() : null;

        if (options.Count < 2)
            return "ERROR: At least 2 options are required.";

        key ??= GenerateKey(question);

        var existing = Rules.DecisionStore.FindById(key);
        if (existing is not null)
        {
            Logger.Info(LogCategory.Decision, $"Decision reused: {key} → {existing.Answer}");
            return $"RECORDED: decision '{key}' already exists — answer is '{existing.Answer}'. Reusing previous decision without prompting.";
        }

        existing = Rules.DecisionStore.FindByQuestion(question);
        if (existing is not null)
        {
            Logger.Info(LogCategory.Decision, $"Decision reused by question: {existing.Id} → {existing.Answer}");
            return $"RECORDED: decision for this question already exists (key '{existing.Id}') — answer is '{existing.Answer}'. Reusing previous decision without prompting.";
        }

        Console.WriteLine();
        Console.WriteLine($"? {question}");
        Console.WriteLine();

        for (int i = 0; i < options.Count; i++)
            Console.WriteLine($"  {i + 1}) {options[i]}");

        Console.WriteLine($"  0) Custom answer...");
        Console.WriteLine();
        Console.Write("> ");

        string? input;
        string answer;

        while (true)
        {
            input = ConsoleInput.ReadLineOrAbort();
            if (input is null)
                return "ERROR: Decision prompt aborted by user.";

            if (int.TryParse(input, out int num))
            {
                if (num >= 1 && num <= options.Count)
                {
                    answer = options[num - 1];
                    break;
                }
                if (num == 0)
                {
                    Console.Write("Enter custom answer: ");
                    string? custom = ConsoleInput.ReadLineOrAbort();
                    if (custom is null)
                        return "ERROR: Decision prompt aborted by user.";
                    answer = custom.Trim();
                    if (answer.Length > 0)
                        break;
                    Console.Write("Answer cannot be empty. Try again: ");
                    continue;
                }
            }

            int match = options.FindIndex(o =>
                o.Equals(input, StringComparison.OrdinalIgnoreCase));
            if (match >= 0)
            {
                answer = options[match];
                break;
            }

            // Treat as custom answer
            answer = input.Trim();
            if (answer.Length > 0)
                break;

            Console.Write($"Enter a number, an option value, or type your own answer: ");
        }

        string project = ProjectWorkspace.SelectedProjectName ?? "";
        string? target = null;
        try
        {
            string studioFile = Path.Combine(
                ProjectWorkspace.SelectedProjectDirectory ?? "",
                ".studio", "studio.json");
            if (File.Exists(studioFile))
            {
                using var d = JsonDocument.Parse(File.ReadAllText(studioFile));
                target = d.RootElement.TryGetProperty("target", out var t) ? t.GetString() : null;
            }
        }
        catch { }

        var record = Rules.DecisionStore.Save(key, question, answer, options, context, project, target);
        Console.WriteLine($"Decision recorded: {answer}");

        return $"Decision made: '{answer}'. Saved as key '{key}' in decisions. Future sessions will automatically reuse this answer.";
    }

    private static string GenerateKey(string question)
    {
        string slug = question.ToLowerInvariant()
            .Replace("?", "")
            .Replace("'", "")
            .Replace("\"", "")
            .Replace(".", "")
            .Replace(",", "")
            .Trim();

        var words = slug.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>();
        foreach (var w in words)
        {
            if (w.Length <= 3) continue;
            kept.Add(w);
            if (kept.Count >= 5) break;
        }

        return kept.Count > 0 ? string.Join("-", kept) : Guid.NewGuid().ToString("N")[..8];
    }

    private static bool IsCodeWorkspace(string? adapter) =>
        adapter is not null && new[] { "code", "nextjs", "next", "vue", "vue3", "svelte", "svelte5", "plain" }
            .Contains(adapter, StringComparer.OrdinalIgnoreCase);

    private static bool IsCodeCompatible(string target) =>
        new[] { "code", "vite", "react", "react-ts", "nextjs", "next", "vue", "vue3", "svelte", "svelte5" }
            .Contains(target, StringComparer.OrdinalIgnoreCase);

    private static string ExecuteAdapterInfo(string argsJson)
    {
        string? projectAdapter = AdapterRegistry.GetProjectTarget();
        using var doc = JsonDocument.Parse(argsJson);
        string target = doc.RootElement.GetProperty("target").GetString() ?? "";

        var adapter = AdapterRegistry.Get(target);
        if (adapter is null)
            return $"No adapter found for '{target}'.";

        if (IsCodeWorkspace(projectAdapter) && !IsCodeCompatible(target))
            return $"Adapter '{target}' is not available in Code workspaces.";

        if (!IsCodeWorkspace(projectAdapter) &&
            !string.Equals(target, projectAdapter, StringComparison.OrdinalIgnoreCase))
            return $"Adapter '{target}' is not available in this workspace.";

        var sb = new StringBuilder();
        sb.AppendLine($"Adapter: {adapter.DisplayName}");
        sb.AppendLine($"Target:  {adapter.TargetName}");

        if (adapter.Aliases.Count > 0)
            sb.AppendLine($"Aliases: {string.Join(", ", adapter.Aliases)}");

        sb.AppendLine($"Features: {string.Join(", ", adapter.SupportedFeatures)}");
        sb.AppendLine();
        sb.AppendLine("Conventions:");
        sb.AppendLine(adapter.GetSystemPromptExtension().Trim());

        return sb.ToString();
    }

    private static string ExecuteAdapterScaffold(string argsJson)
    {
        string? projectAdapter = AdapterRegistry.GetProjectTarget();

        using var doc = JsonDocument.Parse(argsJson);
        string target = doc.RootElement.GetProperty("target").GetString() ?? "";
        string projectName = doc.RootElement.GetProperty("projectName").GetString() ?? "";

        if (IsCodeWorkspace(projectAdapter) && !IsCodeCompatible(target))
            return $"Scaffolding for '{target}' is not available in Code workspaces.";

        if (!IsCodeWorkspace(projectAdapter) &&
            !string.Equals(target, projectAdapter, StringComparison.OrdinalIgnoreCase))
            return $"Scaffolding for '{target}' is not available in this workspace.";

        string outputDir;
        if (doc.RootElement.TryGetProperty("outputDir", out var dirEl) && dirEl.ValueKind == JsonValueKind.String)
            outputDir = dirEl.GetString() ?? ProjectWorkspace.SelectedProjectDirectory ?? ".";
        else
            outputDir = ProjectWorkspace.SelectedProjectDirectory ?? ".";

        var adapter = AdapterRegistry.Get(target);
        if (adapter is null)
            return $"No adapter found for '{target}'.";

        var files = adapter.GetScaffoldFiles(projectName);
        if (files.Count == 0)
            return $"No scaffold files available for {adapter.DisplayName}.";

        int created = 0;
        foreach (var (relativePath, content) in files)
        {
            string fullPath = Path.Combine(outputDir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content);
            created++;
        }

        return $"Created {created} scaffold files for {adapter.DisplayName} in {outputDir}.";
    }

    public static void KillBackgroundProcesses()
    {
        foreach (int pid in BackgroundPids.ToArray())
        {
            try
            {
                var proc = Process.GetProcessById(pid);
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(2000);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"  [KillBackgroundProcesses] Failed to kill PID {pid}: {ex.Message}");
            }
        }
        BackgroundPids.Clear();

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pwsh",
                Arguments = "-NoProfile -Command \"Get-Process node,esbuild,vite -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var killer = new Process { StartInfo = psi };
            killer.Start();
            killer.WaitForExit(3000);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"  [KillBackgroundProcesses] Failed to kill system processes: {ex.Message}");
        }
    }
}
