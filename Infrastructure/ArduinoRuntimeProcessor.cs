using StadiumSystem.Devices;
using StadiumSystem.Domain;
using StadiumSystem.Services;

namespace StadiumSystem.Infrastructure;

public class ArduinoRuntimeProcessor : IDisposable
{
    private readonly ArduinoConnection _connection;
    private readonly IDeviceRegistry _registry;
    private readonly DeviceFactory _factory;
    private readonly StadiumSystem.Services.ITerminalLogService? _logService;

    public static int LastLdrValue { get; private set; }

    public ArduinoRuntimeProcessor(ArduinoConnection connection, IDeviceRegistry registry, DeviceFactory factory, StadiumSystem.Services.ITerminalLogService? logService = null)
    {
        _connection = connection;
        _registry = registry;
        _factory = factory;
        _logService = logService;
        _connection.MessageReceived += OnMessageReceived;
    }

    private void OnMessageReceived(string message)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            if (message.StartsWith("SENSOR_TRIGGER:"))
            {
                var parts = message.Split(':');
                if (parts.Length >= 2)
                {
                    var sensorType = parts[1].Trim();
                    var sensor = _registry.GetSensorByType(sensorType);
                    if (sensor is Devices.Sensors.SensorPIR pir)
                    {
                        pir.UpdateValue(1.0);
                        Task.Delay(300).Wait();
                        pir.UpdateValue(0.0);
                    }
                }
                return;
            }

            if (message.StartsWith("SENSOR_UPDATE:"))
            {
                var parts = message.Split(':');
                if (parts.Length >= 3)
                {
                    var sensorType = parts[1].Trim();
                    if (double.TryParse(parts[2].Trim(), out var val))
                    {
                        var sensor = _registry.GetSensorByType(sensorType);
                        sensor?.UpdateValue(val);
                    }
                }
                return;
            }

            if (message.StartsWith("LDR_READ:"))
            {
                var parts = message.Split(':');
                if (parts.Length >= 2 && int.TryParse(parts[1].Trim(), out var ldrVal))
                {
                    LastLdrValue = ldrVal;
                }
                return;
            }
        }
        catch { }
    }

    public void Dispose()
    {
        try { _connection.MessageReceived -= OnMessageReceived; } catch { }
    }
}
