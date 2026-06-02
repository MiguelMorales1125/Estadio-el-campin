using StadiumSystem.Devices;
using StadiumSystem.Domain;
using StadiumSystem.Commands;

namespace StadiumSystem.Infrastructure;

public interface IDeviceDiscoveryService
{
    Task<bool> DiscoverDevicesAsync();
}

public class DeviceDiscoveryService : IDeviceDiscoveryService
{
    private readonly ArduinoConnection _arduinoConnection;
    private readonly DeviceFactory _deviceFactory;
    private readonly IDeviceRegistry _deviceRegistry;
    private readonly ArduinoInventoryParser _parser;
    private string _inventoryMessage = "";
    private bool _inventoryReceived = false;
    private readonly object _lock = new();

    public DeviceDiscoveryService(
        ArduinoConnection arduinoConnection,
        DeviceFactory deviceFactory,
        IDeviceRegistry deviceRegistry)
    {
        _arduinoConnection = arduinoConnection;
        _deviceFactory = deviceFactory;
        _deviceRegistry = deviceRegistry;
        _parser = new ArduinoInventoryParser();
    }

    public async Task<bool> DiscoverDevicesAsync()
    {
        var mergedInv = new ArduinoInventoryMessage();

        Action<string> handler = msg =>
        {
            if (msg.StartsWith("INVENTORY:"))
            {
                lock (_lock)
                {
                    _inventoryMessage = msg;
                    _inventoryReceived = true;
                }
            }
        };

        _arduinoConnection.MessageReceived += handler;

        try
        {
            var globalStart = DateTime.UtcNow;
            var maxGlobal = TimeSpan.FromSeconds(30);
            int collected = 0;
            int target = 3;

            while (collected < target && DateTime.UtcNow - globalStart < maxGlobal)
            {
                _inventoryReceived = false;
                _inventoryMessage = "";
                _arduinoConnection.SendCommand(new RequestInventoryCommand());

                var reqStart = DateTime.UtcNow;
                while (!_inventoryReceived && DateTime.UtcNow - reqStart < TimeSpan.FromSeconds(2))
                    await Task.Delay(200);

                if (_inventoryReceived)
                {
                    var inv = _parser.Parse(_inventoryMessage);
                    MergeInto(mergedInv, inv);
                    collected++;
                }
            }

            CreateDevicesFromInventory(mergedInv);
            return mergedInv.Sensors.Count > 0 || mergedInv.Leds.Count > 0 || mergedInv.Actuators.Count > 0;
        }
        finally
        {
            _arduinoConnection.MessageReceived -= handler;
        }
    }

    private static void MergeInto(ArduinoInventoryMessage target, ArduinoInventoryMessage source)
    {
        foreach (var s in source.Sensors)
        {
            if (!target.Sensors.Any(x => x.Type == s.Type))
                target.Sensors.Add(s);
        }
        foreach (var l in source.Leds)
        {
            if (!target.Leds.Any(x => x.Type == l.Type))
                target.Leds.Add(l);
        }
        foreach (var a in source.Actuators)
        {
            if (!target.Actuators.Any(x => x.Type == a.Type))
                target.Actuators.Add(a);
        }
    }

    private void CreateDevicesFromInventory(ArduinoInventoryMessage inventory)
    {
        foreach (var ledInfo in inventory.Leds)
        {
            var led = _deviceFactory.CreateLed(ledInfo.Pin, ledInfo.Type);
            if (led != null)
                _deviceRegistry.RegisterLed(led);
        }

        foreach (var sensorInfo in inventory.Sensors)
        {
            var sensor = _deviceFactory.CreateSensor(sensorInfo.Type, sensorInfo.Pin);
            if (sensor != null)
                _deviceRegistry.RegisterSensor(sensor, sensorInfo.Type);
        }

        foreach (var actuatorInfo in inventory.Actuators)
        {
            var actuator = _deviceFactory.CreateActuator(actuatorInfo.Type, actuatorInfo.Pin);
            if (actuator != null)
                _deviceRegistry.RegisterActuator(actuator, actuatorInfo.Type);
        }
    }
}
