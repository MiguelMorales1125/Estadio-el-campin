using Microsoft.Extensions.DependencyInjection;
using StadiumSystem.Controllers;
using StadiumSystem.Infrastructure;
using StadiumSystem.Infrastructure.Data;
using StadiumSystem.Infrastructure.Events;
using StadiumSystem.Infrastructure.Security;
using StadiumSystem.Services;
using StadiumSystem.UI;
using StadiumSystem.UI.Theming;
using StadiumSystem.Devices;

DotNetEnv.Env.Load();
ThemeManager.ConfigureFromEnvironment();

var services = new ServiceCollection();
services.AddSingleton(EventBus.Instance);
services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
services.AddScoped<AppDbContext>();
services.AddScoped<AuditLogService>();
services.AddScoped<AuthService>();
services.AddScoped<UserService>();
services.AddScoped<AuthController>();
services.AddScoped<UserController>();
services.AddSingleton<ArduinoConnection>();
services.AddSingleton<DeviceFactory>();
services.AddSingleton<IDeviceRegistry, DeviceRegistry>();
services.AddSingleton<IDeviceDiscoveryService, DeviceDiscoveryService>();
services.AddScoped<LightController>();
services.AddSingleton<ArduinoRuntimeProcessor>();
services.AddScoped<ConsoleApp>();
services.AddScoped<ScoreController>(sp => new ScoreController(
    sp.GetRequiredService<IDeviceRegistry>(),
    sp.GetRequiredService<ArduinoConnection>(),
    sp.GetRequiredService<AppDbContext>(),
    sp.GetRequiredService<ITerminalLogService>()));
services.AddScoped<SoundController>();
services.AddSingleton<ITerminalLogService>(new TerminalLogService(LogLevel.Info));

using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();

var arduinoConnection = provider.GetRequiredService<ArduinoConnection>();
var discoveryService = provider.GetRequiredService<IDeviceDiscoveryService>();
var scoreController = scope.ServiceProvider.GetRequiredService<ScoreController>();
var runtimeProcessor = provider.GetRequiredService<ArduinoRuntimeProcessor>();
var app = scope.ServiceProvider.GetRequiredService<ConsoleApp>();

arduinoConnection.StartListening();

try
{
    var ok = await discoveryService.DiscoverDevicesAsync();
    Console.WriteLine(ok
        ? "[Startup] Dispositivos descubiertos exitosamente"
        : "[Startup] Advertencia: No se pudieron descubrir dispositivos");

    scoreController.SyncWithActiveMatch();
}
catch (Exception ex)
{
    Console.WriteLine($"[Startup] Error en discovery: {ex.Message}");
}

app.Run();
