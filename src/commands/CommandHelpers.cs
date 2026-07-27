namespace Studio.Commands;

internal static class CommandHelpers
{
    public static string FormatList(List<string> items) =>
        items.Count > 0 ? string.Join(", ", items) : "(any)";
}
