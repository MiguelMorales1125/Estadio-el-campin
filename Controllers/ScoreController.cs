using StadiumSystem.Commands;
using StadiumSystem.Domain;
using StadiumSystem.Domain.Events;
using StadiumSystem.Infrastructure;
using StadiumSystem.Infrastructure.Data;
using StadiumSystem.Infrastructure.Events;
using StadiumSystem.Services;

namespace StadiumSystem.Controllers;

public class ScoreController
{
    private readonly IDeviceRegistry _deviceRegistry;
    private readonly ArduinoConnection _arduinoConnection;
    private readonly AppDbContext _db;
    private readonly ITerminalLogService? _logService;
    private Scoreboard _scoreboard;
    private string _teamHome = "";
    private string _teamAway = "";
    private bool _isCelebrating;

    public ScoreController(
        IDeviceRegistry deviceRegistry,
        ArduinoConnection arduinoConnection,
        AppDbContext db,
        ITerminalLogService? logService = null)
    {
        _deviceRegistry = deviceRegistry;
        _arduinoConnection = arduinoConnection;
        _db = db;
        _logService = logService;
        _scoreboard = new Scoreboard();
        _isCelebrating = false;

        EventBus.Instance.Subscribe("MovementDetected", OnMovementDetected);
    }

    private void OnMovementDetected(IEvent e)
    {
        if (e is not MovementDetectedEvent m) return;
        var sensor = m.SensorType.ToUpperInvariant();
        _logService?.Add(LogLevel.Info, $"Gol: {sensor}");

        if (_isCelebrating) return;

        if (sensor == "IR_HOME")
        {
            IncrementLocalScore();
            TriggerCelebration("HOME");
        }
        else if (sensor == "IR_AWAY")
        {
            IncrementAwayScore();
            TriggerCelebration("AWAY");
        }
    }

    public void SetTeams(string teamHome, string teamAway)
    {
        _teamHome = teamHome;
        _teamAway = teamAway;
        _scoreboard = new Scoreboard();
        var lcd = _deviceRegistry.GetActuatorByType("LCD") as Devices.Actuators.ScreenLCD;
        lcd?.ShowTeams(teamHome, teamAway);
        UpdateScoreboardDisplay();
    }

    public void SyncWithActiveMatch()
    {
        try
        {
            var match = _db.Matches.FirstOrDefault(m => m.IsActive);
            if (match is null) return;

            _teamHome = match.TeamLocal;
            _teamAway = match.TeamAway;
            _scoreboard = new Scoreboard();
            for (int i = 0; i < match.ScoreLocal; i++) _scoreboard.IncreaseLocal();
            for (int i = 0; i < match.ScoreAway; i++) _scoreboard.IncreaseAway();

            var lcd = _deviceRegistry.GetActuatorByType("LCD") as Devices.Actuators.ScreenLCD;
            lcd?.ShowTeams(_teamHome, _teamAway);
            UpdateScoreboardDisplay();

            _logService?.Add(LogLevel.Info, $"LCD sincronizado: {_teamHome} {_scoreboard.GetScores().local} - {_scoreboard.GetScores().away} {_teamAway}");
        }
        catch (Exception ex)
        {
            _logService?.Add(LogLevel.Error, $"Error sincronizando LCD: {ex.Message}");
        }
    }

    public void ShowMatchEnd()
    {
        var lcd = _deviceRegistry.GetActuatorByType("LCD") as Devices.Actuators.ScreenLCD;
        lcd?.ShowMatchEnd();
    }

    public (int local, int away) GetScores() => _scoreboard.GetScores();

    private void UpdateScoreboardDisplay()
    {
        var (local, away) = _scoreboard.GetScores();
        var lcd = _deviceRegistry.GetActuatorByType("LCD") as Devices.Actuators.ScreenLCD;
        lcd?.ShowScores(local, away);
    }

    public async void TriggerCelebration(string side)
    {
        _isCelebrating = true;
        _arduinoConnection.SendCommand(new CelebrationCommand(side));
        await Task.Delay(4200);
        _isCelebrating = false;
    }

    public void IncrementLocalScore()
    {
        _scoreboard.IncreaseLocal();
        UpdateScoreboardDisplay();

        var match = _db.Matches.FirstOrDefault(m => m.IsActive);
        if (match != null)
        {
            match.ScoreLocal += 1;
            _db.SaveChanges();
        }
    }

    public void IncrementAwayScore()
    {
        _scoreboard.IncreaseAway();
        UpdateScoreboardDisplay();

        var match = _db.Matches.FirstOrDefault(m => m.IsActive);
        if (match != null)
        {
            match.ScoreAway += 1;
            _db.SaveChanges();
        }
    }
}
