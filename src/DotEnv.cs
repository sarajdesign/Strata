namespace Studio;

public static class DotEnv
{
    private static string FilePath => Path.Combine(
        ProjectWorkspace.RootDirectory, ".studio", ".env");

    public static void Load()
    {
        if (!File.Exists(FilePath))
            return;

        foreach (string line in File.ReadAllLines(FilePath))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                continue;

            int eq = trimmed.IndexOf('=');
            if (eq < 1)
                continue;

            string key = trimmed[..eq].Trim();
            string value = trimmed[(eq + 1)..].Trim();

            if (key.Length > 0)
                Environment.SetEnvironmentVariable(key, value, EnvironmentVariableTarget.Process);
        }
    }

    public static void Set(string key, string value)
    {
        Environment.SetEnvironmentVariable(key, value, EnvironmentVariableTarget.Process);

        var lines = new List<string>();
        bool found = false;

        if (File.Exists(FilePath))
        {
            foreach (string line in File.ReadAllLines(FilePath))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith(key + "="))
                {
                    lines.Add($"{key}={value}");
                    found = true;
                }
                else
                {
                    lines.Add(line);
                }
            }
        }

        if (!found)
            lines.Add($"{key}={value}");

        string dir = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, string.Join(Environment.NewLine, lines) + Environment.NewLine);
    }

    public static void Unset(string key)
    {
        Environment.SetEnvironmentVariable(key, null, EnvironmentVariableTarget.Process);

        if (!File.Exists(FilePath))
            return;

        var lines = File.ReadAllLines(FilePath)
            .Where(line => !line.TrimStart().StartsWith(key + "="))
            .ToList();

        File.WriteAllText(FilePath, string.Join(Environment.NewLine, lines) + Environment.NewLine);
    }
}
