using StadiumSystem.Domain.Events;
using StadiumSystem.Infrastructure.Events;
using StadiumSystem.Services;

namespace StadiumSystem.Devices.Sensors;

public class SensorPIR : ISensor
{
    private bool _detected;
    public int Pin { get; set; }
    public string SensorType { get; set; } = "PIR";

    public ITerminalLogService? LogService { get; set; }

    public double Read()
    {
        return _detected ? 1.0 : 0.0;
    }

    public void UpdateValue(double value)
    {
        bool newState = value > 0.5;
        if (newState && !_detected)
        {
            _detected = true;
            EventBus.Instance.Publish(new MovementDetectedEvent(SensorType));
        }
        else if (!newState && _detected)
        {
            _detected = false;
        }
    }

    public bool IsDetected() => _detected;
}
