using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Spectre.Console;
using StadiumSystem.Commands;
using StadiumSystem.Domain.Entities;
using StadiumSystem.Domain.Enums;
using StadiumSystem.Infrastructure;
using StadiumSystem.Infrastructure.Data;
using StadiumSystem.Services;
using StadiumSystem.UI.Theming;

namespace StadiumSystem.UI.Screens;

public static class StadiumControlScreen
{
    private static int _ldrThreshold = 300;

    public static void Show(User currentUser, ArduinoConnection arduinoConnection)
    {
        bool running = true;

        while (running)
        {
            AnsiConsole.Clear();
            RenderHeader();

            var (stadiumMode, activeMatch) = GetCurrentState();
            RenderCurrentState(stadiumMode, activeMatch);

            var options = new[] { "Cambiar estado del estadio", "Configurar sensor de luz (LDR)", "Informacion de estado", "Volver" };
            int selected = 0;

            bool choosingOption = true;
            while (choosingOption)
            {
                RenderOptions(options, selected);
                RenderHelp();

                var key = Console.ReadKey(true);
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        selected = (selected - 1 + options.Length) % options.Length;
                        AnsiConsole.Clear();
                        RenderHeader();
                        var state = GetCurrentState();
                        RenderCurrentState(state.StadiumMode, state.ActiveMatch);
                        break;
                    case ConsoleKey.DownArrow:
                        selected = (selected + 1) % options.Length;
                        AnsiConsole.Clear();
                        RenderHeader();
                        state = GetCurrentState();
                        RenderCurrentState(state.StadiumMode, state.ActiveMatch);
                        break;
                    case ConsoleKey.Enter:
                        choosingOption = false;
                        break;
                    case ConsoleKey.Escape:
                        running = false;
                        choosingOption = false;
                        break;
                }
            }

            if (!running) break;

            switch (selected)
            {
                case 0:
                    ChangeStadiumState(currentUser);
                    break;
                case 1:
                    ConfigureLdr(arduinoConnection);
                    break;
                case 2:
                    ShowStateInformation();
                    break;
                case 3:
                    running = false;
                    break;
            }
        }
    }

    private static void ConfigureLdr(ArduinoConnection arduinoConnection)
    {
        int threshold = _ldrThreshold;
        bool changed = false;
        ConsoleKey key;

        do
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new FigletText("Sensor de Luz").Centered().Color(Theme.HeaderColor));

            AnsiConsole.MarkupLine(Theme.Muted("Ajusta el umbral: si la luz supera este valor, las luces del estadio se encienden."));
            AnsiConsole.MarkupLine(string.Empty);

            int currentLdr = ArduinoRuntimeProcessor.LastLdrValue;
            bool lightsWouldBeOn = currentLdr > threshold;

            string currentLabel = currentLdr > 600 ? "(oscuro)" : currentLdr > 300 ? "(medio)" : "(claro)";
            int currentBar = (int)((currentLdr / 1023.0) * 36);
            currentBar = Math.Clamp(currentBar, 0, 36);
            string currentBarStr = new string('█', currentBar) + new string('░', 36 - currentBar);

            AnsiConsole.MarkupLine($"  [cyan]Luz ambiental {currentLabel}[/]");
            AnsiConsole.MarkupLine($"  [cyan]{currentBarStr}[/] [{Theme.Current.Muted}]{currentLdr,4}[/]");
            AnsiConsole.MarkupLine(string.Empty);

            int bar = (int)((threshold / 1023.0) * 36);
            bar = Math.Clamp(bar, 0, 36);
            string barStr = new string('█', bar) + new string('░', 36 - bar);

            AnsiConsole.MarkupLine($"  [yellow]Umbral  (enciende si supera este valor)[/]");
            AnsiConsole.MarkupLine($"  [yellow]{barStr}[/] [{Theme.Current.Muted}]{threshold,4}[/]");
            AnsiConsole.MarkupLine(string.Empty);

            AnsiConsole.MarkupLine($"  {(lightsWouldBeOn ? "[bold yellow]LUCES ENCENDIDAS[/]" : "[bold blue]LUCES APAGADAS[/]")}");
            AnsiConsole.MarkupLine(string.Empty);
            AnsiConsole.MarkupLine(Theme.Muted("  ←/→ 10  |  ↑/↓ 50  |  Enter enviar  |  Esc cancelar"));

            key = Console.ReadKey(true).Key;
            switch (key)
            {
                case ConsoleKey.LeftArrow:
                    threshold = Math.Max(0, threshold - 10);
                    changed = true;
                    break;
                case ConsoleKey.RightArrow:
                    threshold = Math.Min(1023, threshold + 10);
                    changed = true;
                    break;
                case ConsoleKey.UpArrow:
                    threshold = Math.Min(1023, threshold + 50);
                    changed = true;
                    break;
                case ConsoleKey.DownArrow:
                    threshold = Math.Max(0, threshold - 50);
                    changed = true;
                    break;
            }
        } while (key != ConsoleKey.Enter && key != ConsoleKey.Escape);

        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Sensor de Luz").Centered().Color(Theme.HeaderColor));

        if (key == ConsoleKey.Enter && changed)
        {
            _ldrThreshold = threshold;
            arduinoConnection.SendCommand(new SetLdrThresholdCommand(threshold));
            AnsiConsole.MarkupLine(Theme.Success($"Umbral actualizado a {threshold}."));
        }
        else
        {
            AnsiConsole.MarkupLine(Theme.Muted("Sin cambios."));
        }

        Pause();
    }

    private static void ChangeStadiumState(User currentUser)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Cambiar Estado").Centered().Color(Theme.HeaderColor));

        var (currentMode, activeMatch) = GetCurrentState();

        AnsiConsole.MarkupLine($"Estado actual: [bold]{Markup.Escape(currentMode)}[/]");
        AnsiConsole.MarkupLine(string.Empty);

        var availableStates = DetermineAvailableStates(currentMode, activeMatch);

        if (availableStates.Count == 0)
        {
            AnsiConsole.MarkupLine(Theme.Danger("No hay cambios de estado disponibles en este momento."));
            Pause();
            return;
        }

        string selectedState = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"{Theme.Accent("Nuevo estado")}")
                .AddChoices(availableStates)
                .UseConverter(s => FormatStateLabel(s)));

        if (string.IsNullOrEmpty(selectedState))
        {
            AnsiConsole.MarkupLine(Theme.Muted("Operacion cancelada."));
            Pause();
            return;
        }

        string? validationError = ValidateStateChange(currentMode, selectedState, activeMatch);
        if (validationError is not null)
        {
            AnsiConsole.MarkupLine(Theme.Danger($"Error: {validationError}"));
            Pause();
            return;
        }

        if (currentMode == "ACTIVO" && selectedState == "DISPONIBLE" && activeMatch is not null)
        {
            bool confirm = AnsiConsole.Confirm(
                Theme.Accent("Deseas finalizar el partido actual?"),
                false);

            if (!confirm)
            {
                AnsiConsole.MarkupLine(Theme.Muted("Operacion cancelada."));
                Pause();
                return;
            }

            try
            {
                using var db = new AppDbContext();
                var auditLogService = new AuditLogService(db);
                var match = db.Matches.FirstOrDefault(m => m.Id == activeMatch.Id);
                if (match is not null)
                {
                    match.IsActive = false;
                    match.FinishedAt = DateTime.UtcNow;
                }

                var stadiumState = db.StadiumStates.FirstOrDefault(s => s.Id == 1);
                if (stadiumState is not null)
                {
                    stadiumState.Mode = Enum.Parse<StadiumStates>(selectedState);
                }

                db.SaveChanges();
                auditLogService.Log(currentUser, "CHANGE_STATE", CommandCategory.DATABASE, $"Estado del estadio: {currentMode} -> {selectedState}");

                AnsiConsole.MarkupLine(Theme.Success("Partido finalizado."));
                AnsiConsole.MarkupLine(Theme.Success($"Estado del estadio cambiado a: {Markup.Escape(selectedState)}"));
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine(Theme.Danger($"Error: {Markup.Escape(ex.Message)}"));
            }
        }
        else
        {
            try
            {
                using var db = new AppDbContext();
                var auditLogService = new AuditLogService(db);
                var stadiumState = db.StadiumStates.FirstOrDefault(s => s.Id == 1);

                if (stadiumState is not null)
                {
                    stadiumState.Mode = Enum.Parse<StadiumStates>(selectedState);
                }
                else
                {
                    db.StadiumStates.Add(new StadiumState { Id = 1, Mode = Enum.Parse<StadiumStates>(selectedState) });
                }

                db.SaveChanges();
                auditLogService.Log(currentUser, "CHANGE_STATE", CommandCategory.DATABASE, $"Estado del estadio: {currentMode} -> {selectedState}");

                AnsiConsole.MarkupLine(Theme.Success($"Estado del estadio cambiado a: {Markup.Escape(selectedState)}"));
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine(Theme.Danger($"Error: {Markup.Escape(ex.Message)}"));
            }
        }

        Pause();
    }

    private static void ShowStateInformation()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Informacion de Estados").Centered().Color(Theme.HeaderColor));

        var infoTable = new Table()
            .AddColumn(Theme.Accent("Estado"))
            .AddColumn(Theme.Accent("Descripcion"))
            .Border(TableBorder.Rounded)
            .BorderStyle(new Style(Theme.Current.Accent));

        infoTable.AddRow(
            "[bold]DISPONIBLE[/]",
            "El estadio esta disponible y sin partidos activos.");
        infoTable.AddRow(
            "[bold]ACTIVO[/]",
            "Hay un partido en vivo. No se pueden crear nuevos partidos.");
        infoTable.AddRow(
            "[bold]MANTENIMIENTO[/]",
            "El estadio esta en mantenimiento.");

        AnsiConsole.Write(new Panel(infoTable)
            .Border(BoxBorder.Rounded)
            .BorderStyle(new Style(Theme.Current.Accent))
            .Padding(1, 1, 1, 1));

        Pause();
    }

    private static List<string> DetermineAvailableStates(string currentMode, MatchSession? activeMatch)
    {
        var available = new List<string>();

        switch (currentMode)
        {
            case "DISPONIBLE":
                available.Add("ACTIVO");
                available.Add("MANTENIMIENTO");
                break;
            case "ACTIVO":
                available.Add("DISPONIBLE");
                available.Add("MANTENIMIENTO");
                break;
            case "MANTENIMIENTO":
                available.Add("DISPONIBLE");
                break;
            default:
                available.Add("DISPONIBLE");
                break;
        }

        return available;
    }

    private static string? ValidateStateChange(string currentMode, string newState, MatchSession? activeMatch)
    {
        if (newState == "ACTIVO" && activeMatch is null)
        {
            return "No hay un partido activo para activar el estadio.";
        }

        if (currentMode == newState)
        {
            return "El estado ya es ese.";
        }

        return null;
    }

    private static string FormatStateLabel(string state)
    {
        return state switch
        {
            "DISPONIBLE" => "Disponible (sin partidos activos)",
            "ACTIVO" => "Activo (partido en vivo)",
            "MANTENIMIENTO" => "Mantenimiento",
            _ => state
        };
    }

    private static (string StadiumMode, MatchSession? ActiveMatch) GetCurrentState()
    {
        try
        {
            using var db = new AppDbContext();

            var stadiumState = db.StadiumStates
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == 1);

            string mode = stadiumState?.Mode.ToString() ?? "DISPONIBLE";

            var activeMatch = db.Matches
                .AsNoTracking()
                .FirstOrDefault(m => m.IsActive);

            return (mode, activeMatch);
        }
        catch
        {
            return ("?", null);
        }
    }

    private static void RenderHeader()
    {
        AnsiConsole.Write(new FigletText("Control del Estadio").Centered().Color(Theme.HeaderColor));
        AnsiConsole.MarkupLine(string.Empty);
    }

    private static void RenderCurrentState(string mode, MatchSession? activeMatch)
    {
        string stateColor = mode switch
        {
            "ACTIVO" => "bold green",
            "DISPONIBLE" => "bold cyan",
            "MANTENIMIENTO" => "bold yellow",
            _ => "grey"
        };

        string matchInfo = activeMatch is null
            ? "[yellow]SIN PARTIDO ACTIVO[/]"
            : $"[green]{Markup.Escape(activeMatch.TeamLocal)}[/] vs [green]{Markup.Escape(activeMatch.TeamAway)}[/]";

        var status = new Markup(
            $"[{Theme.Current.Muted}]Modo:[/] [{stateColor}]{Markup.Escape(mode)}[/]   " +
            $"[{Theme.Current.Muted}]Partido:[/] {matchInfo}");

        AnsiConsole.Write(new Panel(status)
            .Border(BoxBorder.Rounded)
            .BorderStyle(new Style(Theme.Current.Muted))
            .Padding(1, 0, 1, 0));

        AnsiConsole.MarkupLine(string.Empty);
    }

    private static void RenderOptions(string[] options, int selected)
    {
        AnsiConsole.MarkupLine(Theme.Accent("Opciones"));

        for (int i = 0; i < options.Length; i++)
        {
            bool isSelected = i == selected;
            string prefix = isSelected ? ">" : " ";
            string color = isSelected ? Theme.Current.Accent.ToString() : Theme.Current.Muted.ToString();
            AnsiConsole.MarkupLine($"[{color}]{prefix} {options[i]}[/]");
        }

        AnsiConsole.MarkupLine(string.Empty);
    }

    private static void RenderHelp()
    {
        AnsiConsole.MarkupLine(Theme.Muted("Usa flechas para navegar, Enter para seleccionar, Esc para volver."));
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine(string.Empty);
        AnsiConsole.MarkupLine(Theme.Muted("Presiona cualquier tecla para volver..."));
        Console.ReadKey(true);
    }
}
