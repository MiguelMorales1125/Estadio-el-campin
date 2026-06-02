using StadiumSystem.Audio;
using StadiumSystem.Infrastructure;

namespace StadiumSystem.Devices.Actuators;

public class Buzzer : IActuator, IAudioDevice
{
    public int Pin { get; set; }
    public bool IsOn { get; private set; }

    public void On() => IsOn = true;
    public void Off() => IsOn = false;
    public void Tone(int hz) => IsOn = true;
    public void NoTone() => IsOn = false;
    public void SetVolume(double volume) { }
    public void Play(Domain.Enums.SoundTracks track) => IsOn = true;
    public void Stop(Domain.Enums.SoundTracks track) => IsOn = false;
}
