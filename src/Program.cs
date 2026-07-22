using Studio;
using Studio.Commands;

namespace Studio;

internal static class Program
{
    private static readonly Dictionary<string, ICommand> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        { "help", new HelpCommand() },
        { "init", new InitCommand() },
        { "translate", new TranslateCommand() },
        { "config", new ConfigCommand() },
        { "status", new StatusCommand() },
        { "preview", new PreviewCommand() },
        { "view", new ViewCommand() },
        { "delete", new DeleteCommand() },
        { "exit", new ExitCommand() }
    };

    static void Main()
    {
        Console.Title = "Studio";

        Console.WriteLine("Studio > Type \"help\" to view commands.");

        bool running = true;

        while (running)
        {
            Console.Write("\nStudio > ");

            string? input = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(input))
                continue;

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