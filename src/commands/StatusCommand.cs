namespace Studio.Commands;

public sealed class StatusCommand : Studio.ICommand
{
    public string Name => "status";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Studio Status");
        Console.WriteLine("-------------");
        Console.WriteLine("Ready");

        return true;
    }
}