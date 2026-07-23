using System.Text;

namespace Studio;

public static class ConsoleInput
{
    public static string? SelectFromList(
        List<string> items,
        string? selectedItem = null,
        string prompt = "Select > ",
        bool allowSkip = false)
    {
        if (items.Count == 0) return null;

        var sorted = items.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        var displayList = sorted;
        string? currentSelected = selectedItem;

        while (true)
        {
            int defaultIndex = displayList.FindIndex(m =>
                currentSelected is not null && m.Equals(currentSelected, StringComparison.OrdinalIgnoreCase));
            if (defaultIndex < 0) defaultIndex = 0;

            for (int i = 0; i < displayList.Count; i++)
            {
                string marker = currentSelected is not null
                    && displayList[i].Equals(currentSelected, StringComparison.OrdinalIgnoreCase)
                    ? " (active)" : "";
                Console.WriteLine($"{i} {displayList[i]}{marker}");
            }

            Console.Write(prompt);

            string? input = ReadLineOrAbort();
            if (input is null) return null;

            string trimmed = input.Trim();

            if (trimmed.Length == 0)
            {
                if (allowSkip) return "\0";
                return displayList[defaultIndex];
            }

            if (int.TryParse(trimmed, out int index)
                && index >= 0 && index < displayList.Count)
            {
                return displayList[index];
            }

            var filtered = sorted
                .Where(m => m.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (filtered.Count == 0)
            {
                Console.WriteLine($"No items matching '{trimmed}'.");
                continue;
            }

            if (filtered.Count == 1)
            {
                return filtered[0];
            }

            Console.WriteLine($"\n{filtered.Count} items matching '{trimmed}':");
            displayList = filtered;
            currentSelected = null;
        }
    }

    public static string? ReadCommandLine()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        StringBuilder input = new();

        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                if (input.Length > 0)
                {
                    Console.WriteLine();
                }

                return input.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && input.Length > 0)
            {
                input.Length--;
                Console.Write("\b \b");
                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                input.Append(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }
    }

    public static string? ReadLineOrAbort()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        StringBuilder input = new();

        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Escape)
            {
                Console.WriteLine();
                Console.WriteLine("Command aborted.");
                return null;
            }

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return input.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && input.Length > 0)
            {
                input.Length--;
                Console.Write("\b \b");
                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                input.Append(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }
    }
}
