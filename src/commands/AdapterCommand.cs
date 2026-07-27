using Studio.Adapters;

namespace Studio.Commands;

public sealed class AdapterCommand : ICommand
{
    public string Name => "adapter";
    public string Description => "List and inspect available adapters (Code workspaces only)";

    public bool Execute(string[] args)
    {
        string? target = AdapterRegistry.GetProjectTarget();
        if (!string.Equals(target, "Code", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Adapter management is only available in Code workspaces.");
            return true;
        }

        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListAdapters();

        if (args[0].Equals("info", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ShowAdapterInfo(args[1]);

        Console.WriteLine("Usage: adapter list");
        Console.WriteLine("       adapter info <target>");
        return true;
    }

    private static bool ListAdapters()
    {
        var adapters = AdapterRegistry.GetAll();
        if (adapters.Count == 0)
        {
            Console.WriteLine("No adapters registered.");
            return true;
        }

        Console.WriteLine("Available Adapters");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"  {"Target",-14} {"Display Name",-30} Features");
        Console.WriteLine($"  {"------",-14} {"------------",-30} --------");

        foreach (var a in adapters.OrderBy(a => a.TargetName))
        {
            string features = string.Join(", ", a.SupportedFeatures.Take(3));
            if (a.SupportedFeatures.Count > 3) features += ", ...";
            Console.WriteLine($"  {a.TargetName,-14} {a.DisplayName,-30} {features}");
        }

        Console.WriteLine();
        Console.WriteLine("Run \"adapter info <target>\" for detailed conventions.");
        return true;
    }

    private static bool ShowAdapterInfo(string target)
    {
        var adapter = AdapterRegistry.Get(target);
        if (adapter is null)
        {
            Console.WriteLine($"No adapter found for '{target}'. Run \"adapter list\" to see available adapters.");
            return true;
        }

        Console.WriteLine($"Adapter: {adapter.DisplayName}");
        Console.WriteLine($"Target:  {adapter.TargetName}");

        var aliases = adapter.Aliases;
        if (aliases.Count > 0)
            Console.WriteLine($"Aliases: {string.Join(", ", aliases)}");

        Console.WriteLine($"Features: {string.Join(", ", adapter.SupportedFeatures)}");
        Console.WriteLine();
        Console.WriteLine("Conventions:");
        Console.WriteLine(adapter.GetSystemPromptExtension().Trim());
        return true;
    }
}
