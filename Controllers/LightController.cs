using StadiumSystem.Domain;
using StadiumSystem.Domain.Events;
using StadiumSystem.Infrastructure;
using StadiumSystem.Infrastructure.Events;

namespace StadiumSystem.Controllers;

public class LightController
{
    private readonly List<Light> _lights;
    private readonly IDeviceRegistry _deviceRegistry;

    public LightController(IDeviceRegistry deviceRegistry)
    {
        _deviceRegistry = deviceRegistry;
        _lights = new List<Light>();
        InitializeLights();
        EventBus.Instance.Subscribe("MovementDetected", e =>
        {
            if (e is MovementDetectedEvent)
                _ = BlinkLightsAsync(3, 300);
        });
    }

    private void InitializeLights()
    {
        var leds = _deviceRegistry.GetAllLeds();
        foreach (var led in leds)
        {
            var light = new Light();
            light.SetLed(led);
            _lights.Add(light);
        }
    }

    public void TurnLightsOn()
    {
        foreach (var light in _lights) light.On();
    }

    public void TurnLightsOff()
    {
        foreach (var light in _lights) light.Off();
    }

    public async Task BlinkLightsAsync(int times = 1, int delayMs = 500)
    {
        var tasks = _lights.Select(light => light.BlinkAsync(times, delayMs)).ToList();
        await Task.WhenAll(tasks);
    }
}
