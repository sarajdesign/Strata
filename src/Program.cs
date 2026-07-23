using Studio;
using Studio.Commands;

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

            string[] parts = input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            string commandName = parts[0];

            string[] args = parts.Skip(1).ToArray();

            if (Commands.TryGetValue(commandName, out ICommand? command))
            {
                running = command.Execute(args);
            }
            else
            {
                Console.WriteLine($"Unknown command '{commandName}'. Type \"help\" to view commands.");
            }
        }
    }
}
