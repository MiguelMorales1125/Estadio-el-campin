using Spectre.Console;
using StadiumSystem.Controllers;
using StadiumSystem.Domain.Entities;
using StadiumSystem.Infrastructure;
using StadiumSystem.UI.Menus;
using StadiumSystem.UI.Screens;

namespace StadiumSystem.UI;

public sealed class ConsoleApp
{
    private readonly AuthController _authController;
    private readonly UserController _userController;
    private readonly ArduinoConnection _arduinoConnection;
    private readonly ScoreController _scoreController;
    private readonly StadiumSystem.Services.ITerminalLogService _logService;

    public ConsoleApp(AuthController authController, UserController userController, LightController lightController, ScoreController scoreController, StadiumSystem.Services.ITerminalLogService logService, ArduinoConnection arduinoConnection)
    {
        _authController = authController;
        _userController = userController;
        _arduinoConnection = arduinoConnection;
        _scoreController = scoreController;
        _logService = logService;
    }

    public void Run()
    {
        _authController.SeedAdminIfNotExists();

        var running = true;
        User? currentUser = null;

        while (running)
        {
            if (currentUser is null)
            {
                var loginResult = MainMenu.Show();

                switch (loginResult)
                {
                    case MainMenuOption.Login:
                        currentUser = LoginScreen.Show(_authController);
                        break;
                    case MainMenuOption.Exit:
                        running = false;
                        break;
                }

                continue;
            }

            var authenticatedUser = currentUser;
            if (authenticatedUser is null)
            {
                continue;
            }

            var sessionOption = SessionMenu.Show(authenticatedUser);

            switch (sessionOption)
            {
                case SessionMenuOption.MatchManagement:
                    MatchManagementScreen.Show(authenticatedUser, _scoreController);
                    break;
                case SessionMenuOption.StadiumControl:
                    StadiumControlScreen.Show(authenticatedUser, _arduinoConnection);
                    break;
                case SessionMenuOption.TerminalLogs:
                    StadiumSystem.UI.Screens.TerminalLogsScreen.Show(_logService);
                    break;
                case SessionMenuOption.Users:
                    UserManagementScreen.Show(_userController, authenticatedUser);
                    break;
                case SessionMenuOption.Logout:
                    currentUser = null;
                    break;
                case SessionMenuOption.Exit:
                    running = false;
                    break;
            }
        }
    }
}
