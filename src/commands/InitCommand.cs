using System.Diagnostics;
using System.Text.Json;
using Studio.Adapters;
using Studio.Figma;

namespace Studio.Commands;

public sealed class InitCommand : ICommand
{
    public string Name => "init";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Press Esc to abort.");
        Console.Write("Project Name > ");
        string? projectName = ConsoleInput.ReadLineOrAbort()?.Trim();

        if (projectName is null) return true;

        if (string.IsNullOrWhiteSpace(projectName))
        {
            Console.WriteLine("Project name is required.");
            return true;
        }

        string projectDirectory = Path.Combine(ProjectWorkspace.WorkspacesDirectory, projectName);

        if (Directory.Exists(projectDirectory))
        {
            Console.WriteLine("A folder with this project name already exists.");
            return true;
        }

        string? target = SelectTarget();
        if (target is null) return true;

        string? adapterName = SelectAdapter(target);
        if (adapterName is null) return true;

        string studioDirectory = Path.Combine(projectDirectory, ".studio");
        Directory.CreateDirectory(studioDirectory);

        var config = new Dictionary<string, object> { ["projectName"] = projectName, ["target"] = target };
        if (adapterName != target)
            config["adapter"] = adapterName;

        string projectJson = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(studioDirectory, "studio.json"), projectJson);
        ProjectWorkspace.SelectProject(projectDirectory, projectName);

        if (!FigmaBridge.IsRunning)
            FigmaBridge.GetActiveSessionId();

        ScaffoldProject(projectDirectory, target, adapterName);

        Console.WriteLine("Studio project initialized.");
        return true;
    }

    private static string? SelectTarget()
    {
        Console.WriteLine("Target");
        Console.WriteLine("Enter a number, type to search, or press Enter for default.");
        var targets = new List<string> { "Code", "Framer", "Webflow" };
        return ConsoleInput.SelectFromList(targets, "Code", "Target > ");
    }

    private static string? SelectAdapter(string target)
    {
        if (target.Equals("Framer", StringComparison.OrdinalIgnoreCase))
            return "framer";
        if (target.Equals("Webflow", StringComparison.OrdinalIgnoreCase))
            return "webflow";

        Console.WriteLine("Adapter");
        Console.WriteLine("Choose your project template.");
        var options = new List<string> { "React (Vite + TypeScript)", "Next.js", "Vue 3", "Svelte 5", "Plain" };
        string? choice = ConsoleInput.SelectFromList(options, "React (Vite + TypeScript)", "Adapter > ");
        if (choice is null) return null;

        return choice switch
        {
            "React (Vite + TypeScript)" => "code",
            "Next.js" => "nextjs",
            "Vue 3" => "vue",
            "Svelte 5" => "svelte",
            "Plain" => "plain",
            _ => "code"
        };
    }

    private static void ScaffoldProject(string projectDir, string target, string adapterName)
    {
        if (target.Equals("Framer", StringComparison.OrdinalIgnoreCase))
        {
            var adapter = AdapterRegistry.Get("framer");
            if (adapter is not null)
                WriteScaffoldFiles(projectDir, adapter.GetScaffoldFiles(projectDir));
            return;
        }

        if (target.Equals("Webflow", StringComparison.OrdinalIgnoreCase))
        {
            var adapter = AdapterRegistry.Get("webflow");
            if (adapter is not null)
                WriteScaffoldFiles(projectDir, adapter.GetScaffoldFiles(projectDir));
            return;
        }

        if (adapterName == "plain")
        {
            string name = Path.GetFileName(projectDir).Replace(" ", "-").ToLowerInvariant();
            WriteFile(Path.Combine(projectDir, "package.json"),
                "{\n  \"name\": \"" + name + "\",\n  \"version\": \"0.0.0\",\n  \"type\": \"module\",\n  \"private\": true\n}\n");
            Console.WriteLine("Plain project scaffolded.");
            return;
        }

        var codeAdapter = AdapterRegistry.Get(adapterName);
        if (codeAdapter is null)
        {
            Console.WriteLine($"No adapter found for '{adapterName}'. Skipping scaffold.");
            return;
        }

        Directory.CreateDirectory(Path.Combine(projectDir, "src"));
        WriteScaffoldFiles(projectDir, codeAdapter.GetScaffoldFiles(projectDir));
        RunNpmInstall(projectDir);
    }

    private static void WriteScaffoldFiles(string baseDir, IReadOnlyList<(string FilePath, string Content)> files)
    {
        int count = 0;
        foreach (var (relativePath, content) in files)
        {
            string fullPath = Path.Combine(baseDir, relativePath);
            WriteFile(fullPath, content);
            count++;
        }
        Console.WriteLine($"Created {count} scaffold files.");
    }

    internal static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        Console.WriteLine($"  Created: {Path.GetFileName(path)}");
    }

    internal static bool RunNpmInstall(string baseDir)
    {
        Console.WriteLine("Running npm install...");
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c npm install --no-audit --no-fund 2>&1",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = baseDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = new Process { StartInfo = psi };
        process.Start();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(120000);

        if (process.ExitCode == 0)
        {
            Console.WriteLine($"Dependencies installed at: {baseDir}");
            return true;
        }

        Console.WriteLine($"npm install failed (exit {process.ExitCode}):\n{output}");
        return true;
    }
}
