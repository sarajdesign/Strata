using Spectre.Console;
using Studio.Prompts;

namespace Studio.Commands;

public sealed class PromptCommand : ICommand
{
    public string Name => "prompt";

    public static string? LastPrompt { get; set; }

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListTemplates();

        if (args[0].Equals("view", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ViewTemplate(args[1]);

        if (args[0].Equals("use", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return UseTemplate(args[1], args.Skip(2).ToArray());

        if (args[0].Equals("create", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return CreateTemplate(args[1]);

        Console.WriteLine("Usage: prompt [list|view <name>|use <name> [var=val ...]|create <name>]");
        return true;
    }

    private static bool ListTemplates()
    {
        var templates = PromptStore.List();
        if (templates.Count == 0)
        {
            Console.WriteLine("No prompt templates found.");
            Console.WriteLine($"Place .md files in {Path.Combine(".studio", "prompts")}");
            return true;
        }

        var table = new Table();
        table.AddColumn("Name");
        table.AddColumn("Description");
        table.AddColumn("Variables");

        foreach (var t in templates)
        {
            string desc = string.IsNullOrWhiteSpace(t.Description) ? "" : t.Description;
            if (desc.Length > 40) desc = desc[..37] + "...";
            string vars = t.Variables.Count > 0 ? string.Join(", ", t.Variables) : "(none)";
            table.AddRow(t.Name, desc, vars);
        }

        AnsiConsole.Write(table);
        return true;
    }

    private static bool ViewTemplate(string name)
    {
        var template = PromptStore.Get(name);
        if (template is null)
        {
            Console.WriteLine($"Prompt '{name}' not found.");
            return true;
        }

        Console.WriteLine($"Name        : {template.Name}");
        Console.WriteLine($"Description : {template.Description}");
        Console.WriteLine($"Variables   : {(template.Variables.Count > 0 ? string.Join(", ", template.Variables) : "(none)")}");
        Console.WriteLine("---");
        Console.WriteLine(template.Body);
        return true;
    }

    private static bool UseTemplate(string name, string[] varArgs)
    {
        var template = PromptStore.Get(name);
        if (template is null)
        {
            Console.WriteLine($"Prompt '{name}' not found.");
            return true;
        }

        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string arg in varArgs)
        {
            int eq = arg.IndexOf('=');
            if (eq > 0)
                variables[arg[..eq]] = arg[(eq + 1)..];
        }

        foreach (string v in template.Variables)
        {
            if (!variables.ContainsKey(v))
            {
                Console.Write($"  {v}: ");
                string? val = Console.ReadLine();
                variables[v] = val ?? "";
            }
        }

        string rendered = PromptStore.Render(template, variables);
        Console.WriteLine();
        Console.WriteLine(rendered);
        return true;
    }

    private static bool CreateTemplate(string name)
    {
        if (LastPrompt is null)
        {
            Console.WriteLine("No last prompt available. Send a prompt first.");
            return true;
        }
        PromptStore.CreateFromContent(name, LastPrompt);
        Console.WriteLine($"Prompt '{name}' created.");
        return true;
    }
}
