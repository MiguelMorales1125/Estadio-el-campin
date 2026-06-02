using Microsoft.EntityFrameworkCore;
using StadiumSystem.Domain.Entities;

namespace StadiumSystem.Infrastructure.Data;

public class AppDbContext : DbContext
{
    private static readonly object _envLock = new();
    private static bool _envLoaded;

    public DbSet<User> Users { get; set; }
    public DbSet<CommandAuditLog> AuditLogs { get; set; }
    public DbSet<StadiumState> StadiumStates { get; set; }
    public DbSet<MatchSession> Matches { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        LoadEnvOnce();

        string host = System.Environment.GetEnvironmentVariable("DB_HOST")
            ?? throw new InvalidOperationException("DB_HOST no definida en .env");
        string dbName = System.Environment.GetEnvironmentVariable("DB_NAME")
            ?? throw new InvalidOperationException("DB_NAME no definida en .env");
        string user = System.Environment.GetEnvironmentVariable("DB_USER")
            ?? throw new InvalidOperationException("DB_USER no definida en .env");
        string pass = System.Environment.GetEnvironmentVariable("DB_PASSWORD")
            ?? throw new InvalidOperationException("DB_PASSWORD no definida en .env");

        var connString = $"Host={host};Database={dbName};Username={user};Password={pass}";
        optionsBuilder.UseNpgsql(connString);
    }

    private static void LoadEnvOnce()
    {
        if (_envLoaded) return;
        lock (_envLock)
        {
            if (_envLoaded) return;

            string envFromExeDir = Path.Combine(AppContext.BaseDirectory, ".env");
            if (File.Exists(envFromExeDir))
                DotNetEnv.Env.Load(envFromExeDir);
            else
                DotNetEnv.Env.Load();

            _envLoaded = true;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StadiumState>()
            .Property(s => s.Mode)
            .HasConversion<string>();
    }
}
