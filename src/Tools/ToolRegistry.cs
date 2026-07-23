using System.Text;
using System.Text.Json;

namespace Studio.Tools;

public static class ToolRegistry
{
    private static readonly List<ToolDefinition> _tools = [];

    static ToolRegistry()
    {
        _tools = DefineTools();
    }

    public static IReadOnlyList<ToolDefinition> GetAll() => _tools;

    public static string FormatForSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("You have access to the following tools. Use them to create, read, edit, and manage files:");
        sb.AppendLine();

        foreach (var tool in _tools)
        {
            sb.AppendLine($"## {tool.Name}");
            sb.AppendLine(tool.Description);
            sb.AppendLine();
        }

        sb.AppendLine("To use a tool, respond with a JSON tool call. Do NOT include file contents in your text response — use the write/edit tools instead.");
        sb.AppendLine("After executing a tool, you will receive the result and can continue the conversation.");
        return sb.ToString();
    }

    private static List<ToolDefinition> DefineTools()
    {
        var tools = new List<ToolDefinition>();

        tools.Add(new ToolDefinition(
            Name: "write",
            Description: "Create a new file or overwrite an existing one. Creates parent directories automatically. Use this to save generated code, configurations, or text data.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Absolute or relative path to the file to write"
                })).RootElement.Clone(),
                ["content"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The content to write to the file"
                })).RootElement.Clone()
            },
            Required: ["filePath", "content"]
        ));

        tools.Add(new ToolDefinition(
            Name: "edit",
            Description: "Make a precise edit to an existing file using exact string replacement. The oldString must match exactly including whitespace. Use this to modify specific parts of a file without rewriting the entire thing.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Path to the file to edit"
                })).RootElement.Clone(),
                ["oldString"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The exact text to search for (must match exactly)"
                })).RootElement.Clone(),
                ["newString"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The text to replace it with"
                })).RootElement.Clone()
            },
            Required: ["filePath", "oldString", "newString"]
        ));

        tools.Add(new ToolDefinition(
            Name: "read",
            Description: "Read the contents of a file. Returns the full file content. Use this to inspect existing files before editing them.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Path to the file to read"
                })).RootElement.Clone()
            },
            Required: ["filePath"]
        ));

        tools.Add(new ToolDefinition(
            Name: "bash",
            Description: "Execute a shell command in the project workspace directory. Returns stdout and stderr. Use this to run build commands, git operations, package installs, etc.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["command"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The shell command to execute"
                })).RootElement.Clone()
            },
            Required: ["command"]
        ));

        return tools;
    }
}
