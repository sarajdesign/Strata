using System.Diagnostics;
using Studio.Tools;

namespace Studio.Commands;

public sealed class DeleteCommand : Studio.ICommand
{
    public string Name => "delete";

    public bool Execute(string[] args)
    {
        if (!ProjectWorkspace.PromptForProject()
            || ProjectWorkspace.SelectedProjectName is null
            || !ProjectWorkspace.TryGetProject(ProjectWorkspace.SelectedProjectName, out ProjectInfo? project))
        {
            return true;
        }

        Console.WriteLine("Press Esc to abort.");
        Console.Write($"Delete project '{project!.Name}'? (y/N) > ");
        string? answer = ConsoleInput.ReadLineOrAbort()?.Trim();

        if (answer is null)
            return true;

        if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Deletion cancelled.");
            return true;
        }

        Console.Write($"Type \"{project.Name}\" to confirm > ");
        string? confirmation = ConsoleInput.ReadLineOrAbort();

        if (confirmation is null)
            return true;

        if (!string.Equals(confirmation, project.Name, StringComparison.Ordinal))
        {
            Console.WriteLine("Deletion cancelled.");
            return true;
        }

        ProjectWorkspace.SelectRootDirectory();

        ToolExecutor.KillBackgroundProcesses();
        KillProcessesInDirectory(project.DirectoryPath);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                Directory.Delete(project.DirectoryPath, recursive: true);
                Console.WriteLine("Project deleted.");
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt < 2)
                {
                    Console.WriteLine($"  Retrying after process cleanup ({attempt + 1}/3)...");
                    ToolExecutor.KillBackgroundProcesses();
                    KillProcessesInDirectory(project.DirectoryPath);
                    Thread.Sleep(1000);
                }
                else
                {
                    Console.WriteLine($"Could not delete project: {ex.Message}");
                    Console.WriteLine("Close any terminals or processes in the project directory and try again.");
                }
            }
        }

        return true;
    }

    private static void KillProcessesInDirectory(string dir)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pwsh",
                Arguments = "-NoProfile -Command \"Get-Process node,esbuild,vite -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = new Process { StartInfo = psi };
            proc.Start();
            proc.WaitForExit(3000);
        }
        catch { }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pwsh",
                Arguments = "-NoProfile -Command \"Get-Process | Where-Object { $_.Path -like '*esbuild*' } | Stop-Process -Force -ErrorAction SilentlyContinue\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = new Process { StartInfo = psi };
            proc.Start();
            proc.WaitForExit(2000);
        }
        catch { }

        Thread.Sleep(1000);
    }
}
