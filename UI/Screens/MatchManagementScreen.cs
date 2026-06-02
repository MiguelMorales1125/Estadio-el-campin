using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Spectre.Console;
using StadiumSystem.Controllers;
using StadiumSystem.Domain.Entities;
using StadiumSystem.Domain.Enums;
using StadiumSystem.Infrastructure.Data;
using StadiumSystem.Services;
using StadiumSystem.UI.Theming;

namespace StadiumSystem.UI.Screens;

public static class MatchManagementScreen
{
    public static void Show(User currentUser, ScoreController scoreController)
    {
        bool running = true;

        while (running)
        {
            AnsiConsole.Clear();
            RenderHeader();

            var activeMatch = GetActiveMatch();
            RenderMatchStatus(activeMatch);

            var options = new[] { "Ver partido actual", "Crear nuevo partido", "Actualizar marcador", "Terminar partido actual", "Ver historial de partidos", "Volver" };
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
                        RenderMatchStatus(GetActiveMatch());
                        break;
                    case ConsoleKey.DownArrow:
                        selected = (selected + 1) % options.Length;
                        AnsiConsole.Clear();
                        RenderHeader();
                        RenderMatchStatus(GetActiveMatch());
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
                    ViewCurrentMatch();
                    break;
                case 1:
                    CreateNewMatch(currentUser, scoreController);
                    break;
                case 2:
                    UpdateScore(currentUser, scoreController);
                    break;
                case 3:
                    FinishMatch(currentUser, scoreController);
                    break;
                case 4:
                    ViewMatchHistory();
                    break;
                case 5:
                    running = false;
                    break;
            }
        }
    }

    private static void ViewCurrentMatch()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Partido Actual").Centered().Color(Theme.HeaderColor));

        var match = GetActiveMatch();

        if (match is null)
        {
            AnsiConsole.MarkupLine(Theme.Muted("No hay un partido activo en este momento."));
            Pause();
            return;
        }

        var table = new Table()
            .AddColumn(Theme.Accent("Campo"))
            .AddColumn(Theme.Accent("Valor"))
            .Border(TableBorder.Rounded)
            .BorderStyle(new Style(Theme.Current.Accent));

        table.AddRow(Theme.Muted("Equipo Local"), $"[bold]{Markup.Escape(match.TeamLocal)}[/]");
        table.AddRow(Theme.Muted("Equipo Visitante"), $"[bold]{Markup.Escape(match.TeamAway)}[/]");
        table.AddRow(Theme.Muted("Marcador Local"), $"[bold]{match.ScoreLocal}[/]");
        table.AddRow(Theme.Muted("Marcador Visitante"), $"[bold]{match.ScoreAway}[/]");
        table.AddRow(Theme.Muted("Iniciado"), $"[bold]{match.CreatedAt:yyyy-MM-dd HH:mm:ss}[/]");
        table.AddRow(Theme.Muted("Estado"), "[bold green]EN VIVO[/]");

        AnsiConsole.Write(new Panel(table)
            .Border(BoxBorder.Rounded)
            .BorderStyle(new Style(Theme.Current.Accent))
            .Padding(1, 1, 1, 1));

        Pause();
    }

    private static void CreateNewMatch(User currentUser, ScoreController scoreController)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Nuevo Partido").Centered().Color(Theme.HeaderColor));

        var existingMatch = GetActiveMatch();
        if (existingMatch is not null)
        {
            AnsiConsole.MarkupLine(Theme.Danger("Error: Ya existe un partido activo."));
            AnsiConsole.MarkupLine(Theme.Muted("Debe terminar el partido actual antes de crear uno nuevo."));
            Pause();
            return;
        }

        var category = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"{Theme.Accent("Categoria de equipos")}")
                .AddChoices(new[] { "Selecciones del mundo", "Futbol Colombiano", "Escribir manual" }));

        string teamLocal;
        string teamAway;

        if (category == "Escribir manual")
        {
            teamLocal = AnsiConsole.Prompt(
                new TextPrompt<string>($"{Theme.Accent("Equipo Local")}: ")
                    .Validate(v => !string.IsNullOrWhiteSpace(v)
                        ? ValidationResult.Success()
                        : ValidationResult.Error("El equipo no puede estar vacio.")));

            teamAway = AnsiConsole.Prompt(
                new TextPrompt<string>($"{Theme.Accent("Equipo Visitante")}: ")
                    .Validate(v => !string.IsNullOrWhiteSpace(v)
                        ? ValidationResult.Success()
                        : ValidationResult.Error("El equipo no puede estar vacio.")));
        }
        else
        {
            var teams = category == "Selecciones del mundo"
                ? TeamPresets.Countries
                : TeamPresets.ColombianTeams;

            teamLocal = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"{Theme.Accent("Equipo Local")}")
                    .PageSize(10)
                    .AddChoices(teams));

            teamAway = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"{Theme.Accent("Equipo Visitante")}")
                    .PageSize(10)
                    .AddChoices(teams.Where(t => t != teamLocal)));
        }

        if (string.IsNullOrWhiteSpace(teamLocal) || string.IsNullOrWhiteSpace(teamAway))
        {
            AnsiConsole.MarkupLine(Theme.Muted("Operacion cancelada."));
            Pause();
            return;
        }

        try
        {
            using var db = new AppDbContext();
            var auditLogService = new AuditLogService(db);

            var newMatch = new MatchSession
            {
                TeamLocal = teamLocal.Trim(),
                TeamAway = teamAway.Trim(),
                ScoreLocal = 0,
                ScoreAway = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            db.Matches.Add(newMatch);

            var stadiumState = db.StadiumStates.FirstOrDefault(s => s.Id == 1);
            if (stadiumState is not null)
            {
                stadiumState.Mode = StadiumStates.ACTIVO;
            }
            else
            {
                db.StadiumStates.Add(new StadiumState { Id = 1, Mode = StadiumStates.ACTIVO });
            }

            db.SaveChanges();
            auditLogService.Log(currentUser, "CREATE_MATCH", CommandCategory.DATABASE, $"Partido creado: {teamLocal.Trim()} vs {teamAway.Trim()}");

            AnsiConsole.MarkupLine(Theme.Success("Partido creado exitosamente."));
            AnsiConsole.MarkupLine(Theme.Muted($"  {Markup.Escape(teamLocal)} vs {Markup.Escape(teamAway)}"));
            AnsiConsole.MarkupLine(Theme.Muted("  El estado del estadio fue cambiado a: ACTIVO"));

            scoreController.SetTeams(teamLocal.Trim(), teamAway.Trim());
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine(Theme.Danger($"Error al crear el partido: {Markup.Escape(ex.Message)}"));
        }

        Pause();
    }

    private static void UpdateScore(User currentUser, ScoreController scoreController)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Actualizar Marcador").Centered().Color(Theme.HeaderColor));

        var match = GetActiveMatch();

        if (match is null)
        {
            AnsiConsole.MarkupLine(Theme.Danger("Error: No hay un partido activo."));
            Pause();
            return;
        }

        AnsiConsole.MarkupLine($"Marcador actual: {Markup.Escape(match.TeamLocal)} {match.ScoreLocal} - {match.ScoreAway} {Markup.Escape(match.TeamAway)}");
        AnsiConsole.MarkupLine(string.Empty);

        var teamOptions = new[] { match.TeamLocal, match.TeamAway };
        string selectedTeam = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"{Theme.Accent("¿Cuál equipo anotó?")}")
                .AddChoices(teamOptions)
                .UseConverter(t => Markup.Escape(t)));

        if (string.IsNullOrEmpty(selectedTeam))
        {
            AnsiConsole.MarkupLine(Theme.Muted("Operación cancelada."));
            Pause();
            return;
        }

        int goalsToAdd = AnsiConsole.Prompt(
            new TextPrompt<int>($"{Theme.Accent("¿Cuántos goles?")}: ")
                .Validate(v => v > 0
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Debe ser un número mayor a 0.")));

        try
        {
            using var db = new AppDbContext();
            var auditLogService = new AuditLogService(db);
            var matchToUpdate = db.Matches.FirstOrDefault(m => m.Id == match.Id && m.IsActive);

            if (matchToUpdate is null)
            {
                AnsiConsole.MarkupLine(Theme.Danger("Error: No se encontró el partido."));
                Pause();
                return;
            }

            if (selectedTeam == match.TeamLocal)
            {
                matchToUpdate.ScoreLocal += goalsToAdd;
            }
            else
            {
                matchToUpdate.ScoreAway += goalsToAdd;
            }

            db.SaveChanges();
            auditLogService.Log(currentUser, "UPDATE_SCORE", CommandCategory.DATABASE, $"{matchToUpdate.TeamLocal} {matchToUpdate.ScoreLocal} - {matchToUpdate.ScoreAway} {matchToUpdate.TeamAway}. Equipo que anotó: {selectedTeam}. Goles agregados: {goalsToAdd}");

            AnsiConsole.MarkupLine(Theme.Success("✓ Marcador actualizado."));
            AnsiConsole.MarkupLine(Theme.Muted($"  Nuevo marcador: {Markup.Escape(matchToUpdate.TeamLocal)} {matchToUpdate.ScoreLocal} - {matchToUpdate.ScoreAway} {Markup.Escape(matchToUpdate.TeamAway)}"));

            scoreController.SyncWithActiveMatch();
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine(Theme.Danger($"Error al actualizar el marcador: {Markup.Escape(ex.Message)}"));
        }

        Pause();
    }

    private static void FinishMatch(User currentUser, ScoreController scoreController)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Terminar Partido").Centered().Color(Theme.HeaderColor));

        var match = GetActiveMatch();

        if (match is null)
        {
            AnsiConsole.MarkupLine(Theme.Danger("Error: No hay un partido activo."));
            Pause();
            return;
        }

        AnsiConsole.MarkupLine($"Marcador final: {Markup.Escape(match.TeamLocal)} {match.ScoreLocal} - {match.ScoreAway} {Markup.Escape(match.TeamAway)}");
        AnsiConsole.MarkupLine(string.Empty);

        bool confirm = AnsiConsole.Confirm(
            Theme.Accent("¿Deseas finalizar este partido?"),
            false);

        if (!confirm)
        {
            AnsiConsole.MarkupLine(Theme.Muted("Operación cancelada."));
            Pause();
            return;
        }

        try
        {
            using var db = new AppDbContext();
            var auditLogService = new AuditLogService(db);
            var matchToFinish = db.Matches.FirstOrDefault(m => m.Id == match.Id && m.IsActive);

            if (matchToFinish is not null)
            {
                matchToFinish.IsActive = false;
                matchToFinish.FinishedAt = DateTime.UtcNow;

                var stadiumState = db.StadiumStates.FirstOrDefault(s => s.Id == 1);
                if (stadiumState is not null)
                {
                    stadiumState.Mode = StadiumStates.DISPONIBLE;
                }

                db.SaveChanges();
                auditLogService.Log(currentUser, "FINISH_MATCH", CommandCategory.DATABASE, $"Partido finalizado: {matchToFinish.TeamLocal} {matchToFinish.ScoreLocal} - {matchToFinish.ScoreAway} {matchToFinish.TeamAway}");

                AnsiConsole.MarkupLine(Theme.Success("✓ Partido finalizado exitosamente."));
                AnsiConsole.MarkupLine(Theme.Muted($"  Resultado final: {Markup.Escape(matchToFinish.TeamLocal)} {matchToFinish.ScoreLocal} - {matchToFinish.ScoreAway} {Markup.Escape(matchToFinish.TeamAway)}"));
                AnsiConsole.MarkupLine(Theme.Muted("  El estado del estadio fue cambiado a: DISPONIBLE"));

                scoreController.ShowMatchEnd();
            }
            else
            {
                AnsiConsole.MarkupLine(Theme.Danger("Error: No se encontró el partido."));
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine(Theme.Danger($"Error al finalizar el partido: {Markup.Escape(ex.Message)}"));
        }

        Pause();
    }

    private static void ViewMatchHistory()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("Historial de Partidos").Centered().Color(Theme.HeaderColor));

        try
        {
            using var db = new AppDbContext();
            var finishedMatches = db.Matches
                .AsNoTracking()
                .Where(m => !m.IsActive && m.FinishedAt.HasValue)
                .OrderByDescending(m => m.FinishedAt)
                .ToList();

            if (!finishedMatches.Any())
            {
                AnsiConsole.MarkupLine(Theme.Muted("No hay partidos finalizados aún."));
                Pause();
                return;
            }

            var table = new Table()
                .AddColumn(Theme.Accent("Fecha"))
                .AddColumn(Theme.Accent("Equipo Local"))
                .AddColumn(Theme.Accent("Marcador"))
                .AddColumn(Theme.Accent("Equipo Visitante"))
                .AddColumn(Theme.Accent("Duración"))
                .Border(TableBorder.Rounded)
                .BorderStyle(new Style(Theme.Current.Accent));

            foreach (var match in finishedMatches)
            {
                string fecha = match.FinishedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "N/A";
                string duracion = "";

                if (match.FinishedAt.HasValue)
                {
                    var diff = match.FinishedAt.Value - match.CreatedAt;
                    duracion = $"{diff.Hours}h {diff.Minutes}m";
                }

                table.AddRow(
                    fecha,
                    $"[bold]{Markup.Escape(match.TeamLocal)}[/]",
                    $"[bold green]{match.ScoreLocal}[/] [dim]-[/] [bold green]{match.ScoreAway}[/]",
                    $"[bold]{Markup.Escape(match.TeamAway)}[/]",
                    duracion);
            }

            AnsiConsole.Write(new Panel(table)
                .Border(BoxBorder.Rounded)
                .BorderStyle(new Style(Theme.Current.Accent))
                .Padding(1, 1, 1, 1));

            AnsiConsole.MarkupLine(string.Empty);
            AnsiConsole.MarkupLine(Theme.Muted($"Total de partidos jugados: {finishedMatches.Count}"));
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine(Theme.Danger($"Error al cargar el historial: {Markup.Escape(ex.Message)}"));
        }

        Pause();
    }

    private static MatchSession? GetActiveMatch()
    {
        try
        {
            using var db = new AppDbContext();
            return db.Matches
                .AsNoTracking()
                .FirstOrDefault(m => m.IsActive);
        }
        catch
        {
            return null;
        }
    }

    private static void RenderHeader()
    {
        AnsiConsole.Write(new FigletText("Gestión de Partidos").Centered().Color(Theme.HeaderColor));
        AnsiConsole.MarkupLine(string.Empty);
    }

    private static void RenderMatchStatus(MatchSession? match)
    {
        if (match is null)
        {
            var noMatch = new Markup($"[{Theme.Current.Muted}]Estado:[/] [yellow]SIN PARTIDO ACTIVO[/]");
            AnsiConsole.Write(new Panel(noMatch)
                .Border(BoxBorder.Rounded)
                .BorderStyle(new Style(Theme.Current.Muted))
                .Padding(1, 0, 1, 0));
        }
        else
        {
            var matchInfo = new Markup(
                $"[{Theme.Current.Muted}]{Markup.Escape(match.TeamLocal)}[/] [bold green]{match.ScoreLocal}[/] " +
                $"[{Theme.Current.Muted}]-[/] " +
                $"[bold green]{match.ScoreAway}[/] [{Theme.Current.Muted}]{Markup.Escape(match.TeamAway)}[/]");
            AnsiConsole.Write(new Panel(matchInfo)
                .Border(BoxBorder.Rounded)
                .BorderStyle(new Style(Theme.Current.Accent))
                .Padding(1, 0, 1, 0));
        }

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
        AnsiConsole.MarkupLine(Theme.Muted("Usa ↑/↓ para navegar, Enter para seleccionar, Esc para volver."));
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine(string.Empty);
        AnsiConsole.MarkupLine(Theme.Muted("Presiona cualquier tecla para volver..."));
        Console.ReadKey(true);
    }
}
