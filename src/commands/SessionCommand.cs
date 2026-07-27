using Spectre.Console;
using Studio.Sessions;
using System.Text.RegularExpressions;

namespace Studio.Commands;

public sealed class SessionCommand : ICommand
{
    public string Name => "session";
    public string Description => "Manage conversation sessions";

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListSessions();

        if (args[0].Equals("view", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ViewSession(args[1]);

        if (args[0].Equals("delete", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return DeleteSession(args[1]);

        if (args[0].Equals("rename", StringComparison.OrdinalIgnoreCase) && args.Length > 2)
            return RenameSession(args[1], string.Join(' ', args.Skip(2)));

        Console.WriteLine("Usage: session [list|view <id>|delete <id>|rename <id> <label>]");
        return true;
    }

    private static bool ListSessions()
    {
        var sessions = SessionStore.List();
        if (sessions.Count == 0)
        {
            Console.WriteLine("No sessions found.");
            return true;
        }

        var table = new Table();
        table.AddColumn("Id");
        table.AddColumn("Label");
        table.AddColumn("Messages");
        table.AddColumn("Target");
        table.AddColumn("Updated");

        foreach (var s in sessions)
        {
            string label = string.IsNullOrWhiteSpace(s.Label) ? "(untitled)" : s.Label;
            if (label.Length > 30) label = label[..27] + "...";
            table.AddRow(
                s.Id,
                label,
                s.MessageCount.ToString(),
                string.IsNullOrWhiteSpace(s.Target) ? "(any)" : s.Target,
                s.UpdatedAt.ToString("yyyy-MM-dd HH:mm")
            );
        }

        AnsiConsole.Write(table);
        return true;
    }

    private static bool ViewSession(string id)
    {
        var session = SessionStore.Load(id);
        if (session is null)
        {
            Console.WriteLine($"Session '{id}' not found.");
            return true;
        }

        string label = string.IsNullOrWhiteSpace(session.Label) ? "(untitled)" : session.Label;
        Console.WriteLine($"Session: {label}  ({session.Id})");
        Console.WriteLine($"Created: {session.CreatedAt:yyyy-MM-dd HH:mm}  |  Messages: {session.MessageCount}  |  Target: {(string.IsNullOrWhiteSpace(session.Target) ? "(any)" : session.Target)}");
        Console.WriteLine();

        foreach (var msg in session.Messages)
        {
            string role = msg.Role switch
            {
                "user" => "You",
                "assistant" => "Studio",
                "system" => "System",
                _ => msg.Role
            };
            Console.WriteLine($"[{role}]");
            Console.WriteLine(msg.Content);
            Console.WriteLine();
        }

        return true;
    }

    private static bool DeleteSession(string id)
    {
        if (SessionStore.Delete(id))
        {
            Console.WriteLine($"Session '{id}' deleted.");
            return true;
        }
        Console.WriteLine($"Session '{id}' not found.");
        return true;
    }

    private static bool RenameSession(string id, string label)
    {
        var session = SessionStore.Load(id);
        if (session is null)
        {
            Console.WriteLine($"Session '{id}' not found.");
            return true;
        }
        session.Label = label;
        SessionStore.Save(session);
        Console.WriteLine($"Session '{id}' renamed to '{label}'.");
        return true;
    }
}
