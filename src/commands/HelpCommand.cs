namespace Studio.Commands;

public sealed class HelpCommand : Studio.ICommand
{
    public string Name => "help";

    public bool Execute(string[] args)
    {
        Console.WriteLine();
        Console.WriteLine("Available Commands");
        Console.WriteLine("------------------");

        Console.WriteLine("help");
        Console.WriteLine("init");
        Console.WriteLine("select");
        Console.WriteLine("translate");
        Console.WriteLine("config");
        Console.WriteLine("preview");
        Console.WriteLine("view");
        Console.WriteLine("delete");
        Console.WriteLine("figma");
        Console.WriteLine("provider");
        Console.WriteLine("skill");
        Console.WriteLine("rule");
        Console.WriteLine("exit");

        return true;
    }
}
