using System.Net.Http.Headers;
using Spectre.Console;
using Studio.Adapters;
using Studio.Commands;
using Studio.Indexer;
using Studio.Logging;
using Studio.Providers;
using Studio.Rules;
using Studio.Sessions;
using Studio.Skills;
using Studio.Tools;

namespace Studio;

internal static class Program
{
    private static readonly Dictionary<string, ICommand> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        { "help", new HelpCommand() },
        { "init", new InitCommand() },
        { "select", new SelectCommand() },
        { "translate", new TranslateCommand() },
        { "config", new ConfigCommand() },
        { "preview", new PreviewCommand() },
        { "view", new ViewCommand() },
        { "delete", new DeleteCommand() },
        { "figma", new FigmaCommand() },
        { "verify", new VerifyCommand() },
        { "provider", new ProviderCommand() },
        { "skill", new SkillCommand() },
        { "rule", new RuleCommand() },
        { "session", new SessionCommand() },
        { "prompt", new PromptCommand() },
        { "log", new LogCommand() },
        { "exit", new ExitCommand() }
    };

    private static SessionRecord? _currentSession;

    static void Main()
    {
        Console.Title = "Studio";
        Logger.Info(LogCategory.System, "Studio started");

        WorkspaceIndex.Instance.Initialize();
        Logger.Debug(LogCategory.System, $"Indexer: {WorkspaceIndex.Instance.GetSkills().Count} skills, {WorkspaceIndex.Instance.GetRules().Count} rules, {WorkspaceIndex.Instance.GetDecisions().Count} decisions");

        ProjectWorkspace.RestoreSelection();
        DotEnv.Load();

        string? latestId = SessionStore.GetLatestId();
        if (latestId is not null)
        {
            _currentSession = SessionStore.Load(latestId);
            if (_currentSession is not null)
            {
                string name = string.IsNullOrEmpty(_currentSession.Label)
                    ? SessionRecord.GenerateName(_currentSession.Id)
                    : _currentSession.Label;
                Console.WriteLine($"Resumed session {name} ({_currentSession.MessageCount} messages)");
                Logger.Info(LogCategory.Session, $"Resumed session {name} ({_currentSession.MessageCount} messages)");
            }
        }

        AdapterRegistry.Register(new CodeAdapter());
        AdapterRegistry.Register(new NextJsAdapter());
        AdapterRegistry.Register(new VueAdapter());
        AdapterRegistry.Register(new SvelteAdapter());
        AdapterRegistry.Register(new FramerAdapter());
        AdapterRegistry.Register(new WebflowAdapter());

        SkillReconciler.ReconcileAll();
        WorkspaceIndex.Instance.Invalidate("skills");
        EnsureDefaultRules();

        if (ProjectWorkspace.SelectedProjectDirectory is not null && !Figma.FigmaBridge.IsRunning)
        {
            Figma.FigmaBridge.GetActiveSessionId();
        }

        AnsiConsole.MarkupLine("[bold yellow]Studio[/] > Type \"[italic]/help[/]\" to view commands. Prefix commands with [italic]/[/] to distinguish from prompts.");

        bool running = true;

        while (running)
        {
            string sessionTag = _currentSession is not null
                ? $" [{SessionRecord.GenerateName(_currentSession.Id)}]"
                : "";
            string prompt = ProjectWorkspace.SelectedProjectName is null
                ? $"Studio{sessionTag} > "
                : $"Studio ({ProjectWorkspace.SelectedProjectName}){sessionTag} > ";

            Console.Write(prompt);

            string? input;

            do
            {
                input = ConsoleInput.ReadCommandLine();
            }
            while (input is not null && string.IsNullOrWhiteSpace(input));

            if (input is null)
            {
                break;
            }

            string trimmed = input.Trim();

            bool isCommand = trimmed.StartsWith('/');
            string lookup = isCommand ? trimmed[1..].TrimStart() : trimmed;
            string[] parts = lookup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string commandName = parts[0];

            PromptCommand.LastPrompt = trimmed;

            if (isCommand)
            {
                if (Commands.TryGetValue(commandName, out ICommand? command))
                {
                    string[] args = parts.Skip(1).ToArray();
                    running = command.Execute(args);
                }
                else
                {
                    Console.WriteLine($"Unknown command '{commandName}'. Type 'help' to view available commands.");
                }
            }
            else if (ProjectWorkspace.SelectedProjectName is null)
            {
                Console.WriteLine("Select a project first. Run \"/init\" or \"/select\".");
            }
            else
            {
                running = HandlePrompt(trimmed);
            }
        }
    }

    private static bool HandlePrompt(string userPrompt)
    {
        var provider = ProviderRegistry.GetSelected();
        if (provider is null)
        {
            AnsiConsole.MarkupLine("[red]No provider configured.[/] Run \"[italic]provider config[/]\" first.");
            return true;
        }

        if (!provider.IsConfigured)
        {
            AnsiConsole.MarkupLine("[red]Provider is not configured.[/] Run \"[italic]provider config[/]\" to set up an API key.");
            return true;
        }

        ReadCache.Clear();

        string? target = AdapterRegistry.GetProjectTarget();
        string model = ProjectWorkspace.SelectedProviderModel ?? provider.DefaultModel ?? "default";
        var tools = ToolRegistry.GetAll().ToList();

        FetchModelContext(provider, model);

        if (_currentSession is null)
        {
            _currentSession = new SessionRecord { Target = target ?? "" };
            _currentSession.Label = SessionRecord.GenerateName(_currentSession.Id);
            Logger.Info(LogCategory.Session, $"New session {_currentSession.Label} ({_currentSession.Id}) target={target}");
        }

        var messages = new List<ChatMessage>();

        if (!_currentSession.SystemInitialized)
        {
            var skills = SkillSelector.GetAll();
            var rules = RuleEngine.BuildRuleSet(target);
            var decisions = Rules.DecisionStore.LoadAll();

            var tier = ProjectWorkspace.SelectedPromptTier?.ToLowerInvariant() switch
            {
                "lean" => SystemPromptTier.Lean,
                "compact" => SystemPromptTier.Compact,
                _ => SystemPromptTier.Full
            };
            string systemPrompt = SkillSelector.BuildSystemPrompt("", target, skills, tier);
            systemPrompt += RuleEngine.FormatRules(rules);
            systemPrompt += Rules.DecisionStore.FormatForSystemPrompt();
            systemPrompt += ToolRegistry.FormatForSystemPrompt();

            messages.Add(new("system", systemPrompt));
            _currentSession.SystemPrompt = systemPrompt;
            _currentSession.Messages.Add(new SessionMessage { Role = "system", Content = systemPrompt });

            ChatResponse initResponse = null!;
            AnsiConsole.Status()
                .Start("Initializing...", ctx =>
                {
                    ctx.Spinner(Spinner.Known.Dots);
                    initResponse = provider.ChatAsync(messages, model, tools, default).GetAwaiter().GetResult();
                });

            string initContent = initResponse.Content ?? "";
            if (!string.IsNullOrWhiteSpace(initContent))
            {
                messages.Add(new("assistant", initContent));
                _currentSession.Messages.Add(new SessionMessage { Role = "assistant", Content = initContent });
            }

            _currentSession.SystemInitialized = true;

            string tierLabel = tier switch
            {
                SystemPromptTier.Lean => "lean",
                SystemPromptTier.Compact => "compact",
                _ => "full"
            };
            AnsiConsole.MarkupLine($"[dim]Provider: {provider.DisplayName} | Model: {model} | Tier: {tierLabel}[/]");
            Logger.Info(LogCategory.Model, $"Init: {provider.DisplayName} / {model} / {tierLabel}");

            if (skills.Count > 0)
            {
                string skillList = string.Join(", ", skills.Take(5).Select(s => s.Name));
                AnsiConsole.MarkupLine($"[dim]Skills: {skills.Count} loaded ({skillList}{(skills.Count > 5 ? ", ..." : "")})[/]");
                Logger.Info(LogCategory.Skill, $"Skills loaded: {skills.Count} ({skillList})");
            }
            if (rules.Count > 0)
            {
                string ruleList = string.Join(", ", rules.Take(5).Select(r => r.Name));
                AnsiConsole.MarkupLine($"[dim]Rules: {rules.Count} applied ({ruleList}{(rules.Count > 5 ? ", ..." : "")})[/]");
                Logger.Info(LogCategory.Rule, $"Rules applied: {rules.Count} ({ruleList})");
            }
            if (decisions.Count > 0)
            {
                AnsiConsole.MarkupLine($"[dim]Decisions: {decisions.Count} recorded[/]");
                Logger.Info(LogCategory.Decision, $"Decisions available: {decisions.Count}");
            }
        }
        else if (_currentSession.Messages.Count > 0)
        {
            // Restore conversation context for re-entry (KV cache doesn't persist across HTTP requests).
            if (!string.IsNullOrEmpty(_currentSession.SystemPrompt))
                messages.Add(new("system", _currentSession.SystemPrompt));

            int keep = 6;
            foreach (var m in _currentSession.Messages.AsEnumerable().Reverse())
            {
                if (m.Role is "system" or "tool") continue;
                messages.Insert(1, new ChatMessage(m.Role, m.Content));
                if (messages.Count - 1 >= keep) break;
            }
        }

        messages.Add(new("user", userPrompt));
        _currentSession.Messages.Add(new SessionMessage { Role = "user", Content = userPrompt });

        int maxIterations = 50;
        int iteration = 0;

        try
        {
            while (true)
            {
                if (iteration >= maxIterations)
                {
                    AnsiConsole.MarkupLine("\n[yellow]Large number of iterations detected. Continue?[/]");
                    Console.Write("(Y/n, Esc to abort) > ");
                    string? answer = ConsoleInput.ReadLineOrAbort()?.Trim().ToLowerInvariant();
                    if (answer is null || answer == "" || answer == "y" || answer == "yes")
                    {
                        iteration = 0;
                        AnsiConsole.MarkupLine("[dim]Continuing for another 50 iterations...[/]");
                    }
                    else
                    {
                        break;
                    }
                }

                iteration++;
                var cts = new CancellationTokenSource();

                ChatResponse response = null!;
                AnsiConsole.Status()
                    .Start("Thinking...", ctx =>
                    {
                        ctx.Spinner(Spinner.Known.Dots);
                        response = provider.ChatAsync(messages, model, tools, cts.Token)
                            .GetAwaiter().GetResult();
                    });

                if (response.PromptTokens.HasValue || response.CompletionTokens.HasValue)
                {
                    string usageStr = $"Tokens: {(response.PromptTokens?.ToString() ?? "?")}↑ {(response.CompletionTokens?.ToString() ?? "?")}↓";
                    AnsiConsole.MarkupLine($"[dim]{usageStr}[/]");
                    Logger.Debug(LogCategory.Model, $"{usageStr} (iteration {iteration})");

                    if (response.PromptTokens.HasValue && response.PromptTokens.Value > (int)(GetContextLimit(model) * 0.7))
                        CompactMessages(messages, _currentSession);
                }

                if (response.ToolCalls is not null && response.ToolCalls.Count > 0)
                {
                    messages.Add(new ChatMessage("assistant", response.Content, response.ToolCalls));
                    _currentSession.Messages.Add(new SessionMessage { Role = "assistant", Content = response.Content ?? "" });

                    Logger.Debug(LogCategory.Model, $"Tool calls: {response.ToolCalls.Count} ({string.Join(", ", response.ToolCalls.Select(tc => tc.Name))})");
                    foreach (var tc in response.ToolCalls)
                    {
                        AnsiConsole.MarkupLine($"  [bold cyan]{tc.Name}[/] {DescribeToolCall(tc)}");

                        string result;
                        var toolCts = new CancellationTokenSource();
                        toolCts.CancelAfter(TimeSpan.FromSeconds(120));

                        try
                        {
                            result = Task.Run(() => ToolExecutor.Execute(tc), toolCts.Token)
                                .WaitAsync(toolCts.Token)
                                .GetAwaiter().GetResult();
                        }
                        catch (OperationCanceledException)
                        {
                            result = $"ERROR: Tool '{tc.Name}' timed out after 120 seconds.";
                            Logger.Warning(LogCategory.Tool, $"Tool timed out: {tc.Name}");
                        }

                        const int MaxToolResultChars = 100000;
                        if (result.Length > MaxToolResultChars)
                        {
                            result = result[..MaxToolResultChars] +
                                $"\n\n[Tool output truncated from {result.Length} chars. Use read with offset/limit or more specific tool arguments to view the rest.]";
                        }

                        messages.Add(new ChatMessage("tool", result, ToolCallId: tc.Id));
                        _currentSession.Messages.Add(new SessionMessage { Role = "tool", Content = result });
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(response.Content))
                    {
                        AnsiConsole.MarkupLine($"[white]{response.Content.EscapeMarkup()}[/]");
                        _currentSession.Messages.Add(new SessionMessage { Role = "assistant", Content = response.Content });
                        Logger.Debug(LogCategory.Model, $"Response ({response.Content.Length} chars)");
                    }
                    else
                    {
                        AnsiConsole.MarkupLine("[yellow]Model returned empty response. Try rephrasing or check provider status.[/]");
                        Logger.Warning(LogCategory.Model, "Empty response from model");
                    }
                    break;
                }
            }

            _currentSession.MessageCount = _currentSession.Messages.Count;
            SessionStore.Save(_currentSession);
            Logger.Debug(LogCategory.Session, $"Session saved ({_currentSession.MessageCount} messages)");
        }
        catch (Exception ex)
        {
            Logger.Error(LogCategory.System, $"HandlePrompt error: {ex.Message}");
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }

        Console.WriteLine();
        return true;
    }

    private static readonly Dictionary<string, int> ModelContextCache = new(StringComparer.OrdinalIgnoreCase);

    private static int GetContextLimit(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
            return 128000;

        if (ModelContextCache.TryGetValue(model, out var cached))
            return cached;

        return 128000;
    }

    private static void FetchModelContext(IProvider provider, string? model)
    {
        if (string.IsNullOrWhiteSpace(model) || ModelContextCache.ContainsKey(model))
            return;

        // Step 1: Try the provider's own models endpoint for the current model
        int? found = TryModelsEndpoint(model, provider);

        // Step 2: Fetch ALL model context windows from OpenRouter's public API
        // This populates the cache for the current model AND any model encountered later
        FetchOpenRouterCatalog();

        // Step 3: If still not found, it stays at default 128K (handled by GetContextLimit)
    }

    private static bool _openRouterFetched;

    private static void FetchOpenRouterCatalog()
    {
        if (_openRouterFetched)
            return;
        _openRouterFetched = true;

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.TryParseAdd("opencode/0.1.0");
        var resp = client.GetAsync("https://openrouter.ai/api/v1/models").GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
                return;

            using var doc = System.Text.Json.JsonDocument.Parse(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            var root = doc.RootElement;

            if (!root.TryGetProperty("data", out var data) || data.ValueKind != System.Text.Json.JsonValueKind.Array)
                return;

            foreach (var m in data.EnumerateArray())
            {
                string? id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                if (id is null)
                    continue;

                if (m.TryGetProperty("context_length", out var cl) && cl.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    int len = cl.GetInt32();
                    if (len > 0)
                        ModelContextCache[id] = len;
                }
            }
        }
        catch
        {
        }
    }

    private static int? TryModelsEndpoint(string model, IProvider provider)
    {
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? provider.DefaultEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            client.DefaultRequestHeaders.UserAgent.TryParseAdd("opencode/0.1.0");

            if (!string.IsNullOrWhiteSpace(provider.ApiKey))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", provider.ApiKey);

            string modelsUrl = endpoint.Replace("/chat/completions", "/models");
            var resp = client.GetAsync(modelsUrl).GetAwaiter().GetResult();

            if (!resp.IsSuccessStatusCode)
                return null;

            using var doc = System.Text.Json.JsonDocument.Parse(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            var root = doc.RootElement;

            if (root.TryGetProperty("data", out var data) && data.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var m in data.EnumerateArray())
                {
                    string? id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    if (id is null || !id.Contains(model, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (m.TryGetProperty("context_length", out var cl) && cl.ValueKind == System.Text.Json.JsonValueKind.Number)
                        return cl.GetInt32();
                }
            }
            else if (root.TryGetProperty("context_length", out var cl) && cl.ValueKind == System.Text.Json.JsonValueKind.Number)
            {
                return cl.GetInt32();
            }
            else if (root.TryGetProperty("max_context_input_tokens", out var mc) && mc.ValueKind == System.Text.Json.JsonValueKind.Number)
            {
                return mc.GetInt32();
            }
        }
        catch
        {
        }

        return null;
    }

    private static void CompactMessages(List<ChatMessage> messages, SessionRecord session)
    {
        int systemIdx = messages.FindIndex(m => m.Role == "system");

        // Re-inject system prompt from session if it's not in messages (KV cache refresh)
        if (systemIdx < 0 && !string.IsNullOrEmpty(session.SystemPrompt))
        {
            messages.Insert(0, new ChatMessage("system", session.SystemPrompt));
            systemIdx = 0;
        }

        if (systemIdx < 0)
            return;

        int keepExchanges = 3;
        var userIndices = new List<int>();
        for (int i = 0; i < messages.Count; i++)
            if (messages[i].Role == "user")
                userIndices.Add(i);

        if (userIndices.Count <= keepExchanges)
            return;

        int keepStartIdx = userIndices[^keepExchanges];
        int lastProtectedIdx = systemIdx + 1;

        if (keepStartIdx <= lastProtectedIdx + 1)
            return;

        int removeCount = keepStartIdx - (lastProtectedIdx + 1);
        messages.RemoveRange(lastProtectedIdx + 1, removeCount);

        AnsiConsole.MarkupLine($"[dim]Compacted {removeCount} old messages, re-injected system prompt.[/]");
    }

    private static string DescribeToolCall(ToolCall tc)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(tc.Arguments);
            var root = doc.RootElement;
            if (tc.Name == "write" && root.TryGetProperty("filePath", out var fp))
                return fp.GetString()!;
            if (tc.Name == "edit" && root.TryGetProperty("filePath", out var efp))
                return efp.GetString()!;
            if (tc.Name == "read" && root.TryGetProperty("filePath", out var rfp))
                return rfp.GetString()!;
            if (tc.Name == "bash" && root.TryGetProperty("command", out var cmd))
            {
                string c = cmd.GetString()!;
                return c.Length > 60 ? c[..57] + "..." : c;
            }
        }
        catch { }
        return tc.Name;
    }

    private static void EnsureDefaultRules()
    {
        string defaultRulesDir = Path.Combine(ProjectWorkspace.RootDirectory, "default-rules");
        string rulesDir = Rules.RuleLoader.RulesDirectory;

        if (!Directory.Exists(defaultRulesDir))
            return;

        Directory.CreateDirectory(rulesDir);

        bool added = false;
        foreach (string file in Directory.GetFiles(defaultRulesDir, "*.md"))
        {
            string fileName = Path.GetFileName(file);
            string destPath = Path.Combine(rulesDir, fileName);
            if (!File.Exists(destPath))
            {
                File.Copy(file, destPath);
                added = true;
            }
        }

        if (added)
        {
            Rules.RuleLoader.Invalidate();
            WorkspaceIndex.Instance.Invalidate("rules");
        }
    }
}
