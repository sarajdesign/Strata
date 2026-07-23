using Studio.Commands;
using Studio.Providers;
using Studio.Rules;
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
        { "provider", new ProviderCommand() },
        { "skill", new SkillCommand() },
        { "rule", new RuleCommand() },
        { "exit", new ExitCommand() }
    };

    static void Main()
    {
        Console.Title = "Studio";
        ProjectWorkspace.RestoreSelection();
        DotEnv.Load();

        Console.WriteLine("Studio > Type \"help\" to view commands.");

        bool running = true;

        while (running)
        {
            string prompt = ProjectWorkspace.SelectedProjectName is null
                ? "Studio > "
                : $"Studio ({ProjectWorkspace.SelectedProjectName}) > ";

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
            string[] parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string commandName = parts[0];

            if (Commands.TryGetValue(commandName, out ICommand? command))
            {
                string[] args = parts.Skip(1).ToArray();
                running = command.Execute(args);
            }
            else if (ProjectWorkspace.SelectedProjectName is null)
            {
                Console.WriteLine("Select a project first. Run \"init\" or \"select\".");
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
            Console.WriteLine("No provider configured. Run \"provider config\" first.");
            return true;
        }

        if (!provider.IsConfigured)
        {
            Console.WriteLine("Provider is not configured. Run \"provider config\" to set up an API key.");
            return true;
        }

        string? target = GetProjectTarget();
        var skills = SkillSelector.SelectForPrompt(userPrompt, target);
        var rules = RuleEngine.BuildRuleSet(target);

        if (skills.Count == 0)
        {
            var discovered = SkillDiscoverer.SearchAndPrompt(userPrompt);
            if (discovered.Count > 0)
            {
                Console.WriteLine($"\nFound {discovered.Count} relevant skills on skills.sh:\n");
                for (int i = 0; i < discovered.Count; i++)
                {
                    var s = discovered[i];
                    Console.WriteLine($"  {i}. {s.Package} ({s.Installs} installs)");
                }
                Console.WriteLine("\nEnter numbers to install (comma-separated), or press Enter to skip.");
                Console.Write("Install > ");
                string? input = ConsoleInput.ReadLineOrAbort();
                if (input is not null)
                {
                    foreach (string part in input.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (int.TryParse(part.Trim(), out int idx) && idx >= 0 && idx < discovered.Count)
                        {
                            Console.Write($"  Installing {discovered[idx].Package}... ");
                            if (SkillDiscoverer.InstallAndImport(discovered[idx]))
                                Console.WriteLine("done.");
                            else
                                Console.WriteLine("failed.");
                        }
                    }
                }
                skills = SkillSelector.SelectForPrompt(userPrompt, target);
            }
        }

        string systemPrompt = SkillSelector.BuildSystemPrompt(userPrompt, target, skills);
        systemPrompt += RuleEngine.FormatRules(rules);
        systemPrompt += ToolRegistry.FormatForSystemPrompt();

        string model = ProjectWorkspace.SelectedProviderModel ?? provider.DefaultModel ?? "default";
        var tools = ToolRegistry.GetAll().ToList();

        var messages = new List<ChatMessage>
        {
            new("system", systemPrompt),
            new("user", userPrompt)
        };

        Console.WriteLine();

        int maxIterations = 25;

        try
        {
            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                var cts = new CancellationTokenSource();
                var response = provider.ChatAsync(messages, model, tools, cts.Token)
                    .GetAwaiter().GetResult();

                if (response.ToolCalls is not null && response.ToolCalls.Count > 0)
                {
                    messages.Add(new ChatMessage("assistant", response.Content, response.ToolCalls));

                    foreach (var tc in response.ToolCalls)
                    {
                        Console.WriteLine($"  [{tc.Name}] {DescribeToolCall(tc)}");
                        string result = ToolExecutor.Execute(tc);
                        messages.Add(new ChatMessage("tool", result, ToolCallId: tc.Id));
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(response.Content))
                        Console.WriteLine(response.Content);
                    break;
                }
            }

            if (messages.Count(m => m.Role == "assistant") >= maxIterations)
                Console.WriteLine("\nReached maximum iterations. Response truncated.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }

        Console.WriteLine();
        return true;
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

    private static string? GetProjectTarget()
    {
        if (ProjectWorkspace.SelectedProjectDirectory is null)
            return null;

        string studioFile = Path.Combine(ProjectWorkspace.SelectedProjectDirectory, ".studio", "studio.json");
        if (!File.Exists(studioFile))
            return null;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(studioFile));
            return doc.RootElement.TryGetProperty("target", out var t) ? t.GetString() : null;
        }
        catch
        {
            return null;
        }
    }
}
