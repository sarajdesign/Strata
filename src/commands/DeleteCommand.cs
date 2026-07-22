namespace Studio.Commands;

public sealed class DeleteCommand : Studio.ICommand
{
    public string Name => "delete";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Delete is not implemented yet.");
        return true;
    }
}