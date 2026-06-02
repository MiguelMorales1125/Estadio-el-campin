namespace StadiumSystem.Commands;

public class LcdTeamsCommand : ICommand
{
    public string TeamHome { get; }
    public string TeamAway { get; }

    public LcdTeamsCommand(string teamHome, string teamAway)
    {
        TeamHome = teamHome;
        TeamAway = teamAway;
    }

    public string Serialize() => $"LCD_TEAMS:{TeamHome}:{TeamAway}";
}
