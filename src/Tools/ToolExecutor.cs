using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Studio.Tools;

public static class ToolExecutor
{
    public static string Execute(ToolCall call)
    {
        try
        {
            return call.Name.ToLowerInvariant() switch
            {
                "write" => ExecuteWrite(call.Arguments),
                "edit" => ExecuteEdit(call.Arguments),
                "read" => ExecuteRead(call.Arguments),
                "bash" => ExecuteBash(call.Arguments),
                _ => $"Unknown tool: {call.Name}"
            };
        }
        catch (Exception ex)
        {
            return $"Error executing {call.Name}: {ex.Message}";
        }
    }

    private static string ExecuteWrite(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;
        string content = root.GetProperty("content").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        string dir = Path.GetDirectoryName(filePath)!;
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        bool existed = File.Exists(filePath);
        File.WriteAllText(filePath, content);

        return existed
            ? $"File overwritten: {filePath}"
            : $"File created: {filePath}";
    }

    private static string ExecuteEdit(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;
        string oldString = root.GetProperty("oldString").GetString()!;
        string newString = root.GetProperty("newString").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        if (!File.Exists(filePath))
            return $"Error: File not found: {filePath}";

        string text = File.ReadAllText(filePath);

        int index = text.IndexOf(oldString, StringComparison.Ordinal);
        if (index < 0)
            return "Error: oldString not found in file";

        text = text[..index] + newString + text[(index + oldString.Length)..];
        File.WriteAllText(filePath, text);

        return $"Edited {filePath}";
    }

    private static string ExecuteRead(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string filePath = root.GetProperty("filePath").GetString()!;

        if (!Path.IsPathRooted(filePath))
            filePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory, filePath);

        if (!File.Exists(filePath))
            return $"Error: File not found: {filePath}";

        string content = File.ReadAllText(filePath);
        return content;
    }

    private static string ExecuteBash(string argsJson)
    {
        using var doc = JsonDocument.Parse(argsJson);
        var root = doc.RootElement;

        string command = root.GetProperty("command").GetString()!;

        var psi = new ProcessStartInfo
        {
            FileName = "pwsh",
            Arguments = $"-NoProfile -Command \"{command.Replace("\"", "\\\"")}\"",
            WorkingDirectory = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };
        process.Start();

        var output = new StringBuilder();
        output.Append(process.StandardOutput.ReadToEnd());
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit(30000);

        if (error.Length > 0)
            output.AppendLine($"stderr: {error}");

        output.AppendLine($"Exit code: {process.ExitCode}");
        return output.ToString().Trim();
    }
}
