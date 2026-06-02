namespace StadiumSystem.Commands;

public class LcdEmptyCommand : ICommand
{
    public string Serialize() => "LCD_EMPTY";
}
