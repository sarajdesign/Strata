using Studio.Commands;
using Studio.Providers;
using Studio.Skills;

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
        string systemPrompt = SkillSelector.BuildSystemPrompt(userPrompt, target, skills);

        Console.WriteLine();

        try
        {
            string model = ProjectWorkspace.SelectedProviderModel ?? provider.DefaultModel ?? "default";
            var cts = new CancellationTokenSource();
            string response = provider.ChatAsync(systemPrompt, userPrompt, model, cts.Token)
                .GetAwaiter().GetResult();
            Console.WriteLine(response);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }

        Console.WriteLine();
        return true;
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
