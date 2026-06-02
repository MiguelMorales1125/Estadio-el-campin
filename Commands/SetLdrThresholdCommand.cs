namespace StadiumSystem.Commands;

public class SetLdrThresholdCommand : ICommand
{
    public int Threshold { get; }

    public SetLdrThresholdCommand(int threshold)
    {
        Threshold = threshold;
    }

    public string Serialize() => $"SET_LDR_THRESHOLD:{Threshold}";
}
