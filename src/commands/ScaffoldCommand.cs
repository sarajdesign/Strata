using System.Diagnostics;
using System.Text;

namespace Studio.Commands;

public sealed class ScaffoldCommand : ICommand
{
    public string Name => "scaffold";
    public string Description => "Scaffold new projects from templates";

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListTemplates();

        if (args.Length < 2)
        {
            Console.WriteLine("Usage: scaffold <template> <target-dir> [--template <sub-template>]");
            Console.WriteLine("       scaffold list");
            return true;
        }

        string template = args[0].ToLowerInvariant();
        string targetDir = args[1];

        string? subTemplate = null;
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i].Equals("--template", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                subTemplate = args[i + 1];
        }

        if (!Path.IsPathRooted(targetDir))
            targetDir = Path.Combine(ProjectWorkspace.WorkspacesDirectory, targetDir);

        string baseDir = Path.GetFullPath(targetDir);
        if (Directory.Exists(baseDir))
        {
            Console.WriteLine($"Directory '{targetDir}' already exists.");
            return true;
        }

        return template switch
        {
            "vite" => ScaffoldVite(baseDir, subTemplate ?? "react-ts"),
            "react" => ScaffoldVite(baseDir, "react-ts"),
            "nextjs" => ScaffoldNextJs(baseDir),
            "node" => ScaffoldNode(baseDir),
            _ => throw new ArgumentException($"Unknown template '{template}'. Use 'scaffold list' to see available templates.")
        };
    }

    private static bool ListTemplates()
    {
        Console.WriteLine("Available templates:");
        Console.WriteLine("  vite     - Vite + React + TypeScript (manual scaffold, no interactive commands)");
        Console.WriteLine("  react    - Vite + React + TypeScript (same as vite)");
        Console.WriteLine("  nextjs   - Next.js + TypeScript (manual scaffold)");
        Console.WriteLine("  node     - Node.js project with init -y");
        return true;
    }

    private static string ProjectName(string baseDir) =>
        Path.GetFileName(baseDir).Replace(" ", "-").ToLowerInvariant();

    internal static bool ScaffoldVite(string baseDir, string template)
    {
        Console.WriteLine($"Scaffolding Vite + {template} project in {baseDir}...");
        Directory.CreateDirectory(baseDir);
        Directory.CreateDirectory(Path.Combine(baseDir, "src"));

        bool isReact = template.Contains("react", StringComparison.OrdinalIgnoreCase);
        bool isTs = template.Contains("ts", StringComparison.OrdinalIgnoreCase);
        string ext = isTs ? "tsx" : "jsx";
        string name = ProjectName(baseDir);

        string deps = isReact
            ? "    \"react\": \"^19.0.0\",\n    \"react-dom\": \"^19.0.0\"\n"
            : "";

        WriteFile(Path.Combine(baseDir, "package.json"), ScaffoldTemplates.PackageJson(name, deps));
        WriteFile(Path.Combine(baseDir, "index.html"), ScaffoldTemplates.IndexHtml);
        WriteFile(Path.Combine(baseDir, "vite.config.ts"), ScaffoldTemplates.ViteConfig);
        WriteFile(Path.Combine(baseDir, "tsconfig.json"), ScaffoldTemplates.TsConfig);

        if (isReact)
        {
            WriteFile(Path.Combine(baseDir, "src", $"main.{ext}"), ScaffoldTemplates.MainTsx);
            WriteFile(Path.Combine(baseDir, "src", $"App.{ext}"), ScaffoldTemplates.AppTsx);
        }

        WriteFile(Path.Combine(baseDir, "src", "vite-env.d.ts"), ScaffoldTemplates.ViteEnvDts);

        Console.WriteLine("Project files created. Running npm install...");
        return RunNpmInstall(baseDir);
    }

    private static bool ScaffoldNextJs(string baseDir)
    {
        Console.WriteLine($"Scaffolding Next.js project in {baseDir}...");
        Directory.CreateDirectory(baseDir);
        Directory.CreateDirectory(Path.Combine(baseDir, "app"));

        string name = ProjectName(baseDir);

        WriteFile(Path.Combine(baseDir, "package.json"), ScaffoldTemplates.NextPackageJson(name));
        WriteFile(Path.Combine(baseDir, "tsconfig.json"), ScaffoldTemplates.NextTsConfig);
        WriteFile(Path.Combine(baseDir, "next.config.ts"), ScaffoldTemplates.NextConfig);
        WriteFile(Path.Combine(baseDir, "app", "layout.tsx"), ScaffoldTemplates.NextLayout);
        WriteFile(Path.Combine(baseDir, "app", "page.tsx"), ScaffoldTemplates.NextPage);
        WriteFile(Path.Combine(baseDir, "app", "globals.css"), ScaffoldTemplates.NextGlobalsCss);

        Console.WriteLine("Project files created. Running npm install...");
        return RunNpmInstall(baseDir);
    }

    private static bool ScaffoldNode(string baseDir)
    {
        Directory.CreateDirectory(baseDir);

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c npm init -y",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = baseDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = new Process { StartInfo = psi };
        process.Start();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30000);

        if (process.ExitCode == 0)
        {
            Console.WriteLine($"Project scaffolded at: {baseDir}");
            return true;
        }

        Console.WriteLine($"Scaffolding failed: {output}");
        return true;
    }

    internal static bool RunNpmInstall(string baseDir)
    {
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

    internal static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        Console.WriteLine($"  Created: {Path.GetFileName(path)}");
    }
}
