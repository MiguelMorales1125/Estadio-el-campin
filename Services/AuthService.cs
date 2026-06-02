using System;
using System.Linq;
using StadiumSystem.Domain.Entities;
using StadiumSystem.Domain.Enums;
using StadiumSystem.Infrastructure.Data;
using StadiumSystem.Infrastructure.Security;

namespace StadiumSystem.Services;

public class AuthService
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AuditLogService _auditLogService;

    public AuthService(AppDbContext dbContext, IPasswordHasher passwordHasher, AuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _auditLogService = auditLogService;
    }

    public void SeedAdminIfNotExists()
    {
        string env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Production";

        string? adminPassword = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");

        if (string.IsNullOrEmpty(adminPassword))
        {
            Console.WriteLine("ADMIN_PASSWORD no definida. Admin no creado.");
            return;
        }

        if (_dbContext.Users.Any(u => u.Role == Roles.ADMIN.ToString()))
            return;

        _dbContext.Users.Add(new User
        {
            Username = "admin",
            PasswordHash = _passwordHasher.HashPassword(adminPassword),
            Role = Roles.ADMIN.ToString()
        });
        _dbContext.SaveChanges();
        Console.WriteLine("Usuario admin creado.");
    }

    public User? Login(string username, string password)
    {
        var user = _dbContext.Users.FirstOrDefault(u => u.Username == username);
        if (user == null) return null;

        bool isValid = _passwordHasher.VerifyPassword(password, user.PasswordHash);
        if (isValid)
        {
            _auditLogService.Log(user, "LOGIN", CommandCategory.AUTH, $"Usuario '{user.Username}' inicio sesion");
        }

        return isValid ? user : null;
    }
}
