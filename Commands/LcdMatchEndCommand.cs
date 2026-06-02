namespace StadiumSystem.Commands;

public class LcdMatchEndCommand : ICommand
{
    public string Serialize() => "LCD_MATCH_END";
}
