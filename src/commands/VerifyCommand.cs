using System.Text.Json;

namespace Studio.Commands;

public sealed class VerifyCommand : ICommand
{
    public string Name => "verify";

    public bool Execute(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: verify <figmaNodeId> [componentPath]");
            Console.WriteLine();
            Console.WriteLine("Directly test the verify_design tool.");
            Console.WriteLine("Example: verify 1:2");
            Console.WriteLine("Example: verify 1:2 src/App.vue");
            return true;
        }

        string figmaNodeId = args[0];
        string? componentPath = args.Length > 1 ? args[1] : null;

        var payload = new Dictionary<string, object?>
        {
            ["figmaNodeId"] = figmaNodeId,
            ["componentPath"] = componentPath,
            ["viewportWidth"] = 1440,
            ["viewportHeight"] = 900
        };

        string argsJson = JsonSerializer.Serialize(payload);
        Console.WriteLine($"Running verify_design for node {figmaNodeId}...");
        Console.WriteLine();

        string result = Tools.VerifyDesignTool.Execute(argsJson);
        Console.WriteLine(result);

        return true;
    }
}
