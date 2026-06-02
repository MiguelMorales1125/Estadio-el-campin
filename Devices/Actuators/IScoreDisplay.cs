namespace StadiumSystem.Devices.Actuators;

public interface IScoreDisplay
{
    void ShowScores(int scoreLocal, int scoreAway);
    void ShowTeams(string teamHome, string teamAway);
    void ShowMatchEnd();
    void Clear();
}
