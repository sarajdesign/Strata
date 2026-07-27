using Studio.Logging;
using Spectre.Console;

namespace Studio.Commands;

public class LogCommand : ICommand
{
    public string Name => "log";

    public bool Execute(string[] args)
    {
        if (args.Length == 0)
        {
            ShowRecent();
            return true;
        }

        return args[0].ToLowerInvariant() switch
        {
            "recent" or "list" => ShowRecent(),
            "search" => SearchLogs(string.Join(" ", args.Skip(1))),
            "errors" => ShowErrors(),
            "session" => ShowSessionLogs(),
            _ => ShowHelp()
        };
    }

    private static bool ShowRecent()
    {
        var entries = LogStore.GetRecent(30);
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No log entries yet.[/]");
            return true;
        }

        var table = new Table();
        table.AddColumn("Time");
        table.AddColumn("Level");
        table.AddColumn("Category");
        table.AddColumn("Message");

        foreach (var e in entries)
        {
            string levelColor = e.Level switch
            {
                LogLevel.Error => "red",
                LogLevel.Warning => "yellow",
                LogLevel.Info => "green",
                _ => "dim"
            };
            table.AddRow(
                e.Timestamp.ToLocalTime().ToString("HH:mm:ss"),
                $"[{levelColor}]{e.Level}[/]",
                e.Category.ToString(),
                e.Message.EscapeMarkup());
        }

        AnsiConsole.Write(table);
        return true;
    }

    private static bool SearchLogs(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            AnsiConsole.MarkupLine("[red]Usage:[/] log search <text>");
            return true;
        }

        var entries = LogStore.Search(textFilter: query);
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine($"[dim]No entries matching '{query.EscapeMarkup()}'.[/]");
            return true;
        }

        foreach (var e in entries)
            AnsiConsole.MarkupLine(e.ToDisplayString().EscapeMarkup());

        return true;
    }

    private static bool ShowErrors()
    {
        var entries = LogStore.Search(minLevel: LogLevel.Warning);
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No warnings or errors.[/]");
            return true;
        }

        foreach (var e in entries)
        {
            string color = e.Level == LogLevel.Error ? "red" : "yellow";
            AnsiConsole.MarkupLine($"[{color}]{e.ToDisplayString().EscapeMarkup()}[/]");
            if (e.Data is not null)
                AnsiConsole.MarkupLine($"[dim]  Data: {e.Data.EscapeMarkup()}[/]");
        }

        return true;
    }

    private static bool ShowSessionLogs()
    {
        var entries = LogStore.Search(category: LogCategory.Session, maxResults: 30);
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No session logs yet.[/]");
            return true;
        }

        foreach (var e in entries)
            AnsiConsole.MarkupLine(e.ToDisplayString().EscapeMarkup());

        return true;
    }

    private static bool ShowHelp()
    {
        AnsiConsole.MarkupLine("[bold]log usage:[/]");
        AnsiConsole.MarkupLine("  log           Show recent 30 entries");
        AnsiConsole.MarkupLine("  log recent   Same as above");
        AnsiConsole.MarkupLine("  log errors   Show warnings and errors");
        AnsiConsole.MarkupLine("  log session  Show session events");
        AnsiConsole.MarkupLine("  log search <text>  Search log messages");
        return true;
    }
}
