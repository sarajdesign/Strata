namespace Studio.Commands;

public sealed class InitCommand : Studio.ICommand
{
    public string Name => "init";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Init is not implemented yet.");
        return true;
    }
}