using StadiumSystem.Audio;
using StadiumSystem.Domain.Enums;

namespace StadiumSystem.Controllers;

public class SoundController
{
    public SoundTracks CurrentTrack { get; private set; }

    public void SetGlobalVolume(double volume) { }
    public void Play(SoundTracks track) { }
    public void Stop(SoundTracks track) { }
}
