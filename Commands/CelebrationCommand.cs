namespace StadiumSystem.Commands;

public class CelebrationCommand : ICommand
{
    public string Side { get; }

    public CelebrationCommand(string side)
    {
        Side = side;
    }

    public string Serialize() => $"CELEBRATE:{Side}";
}
