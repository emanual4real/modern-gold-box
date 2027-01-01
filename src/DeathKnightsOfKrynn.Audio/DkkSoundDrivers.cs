using DeathKnightsOfKrynn.Core.Audio;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>Where the effects driver's commands go (sounddrv.pas:SoundCommand).</summary>
public interface IEffectsOutput
{
    void Send(ushort command);
}

/// <summary>Where the music driver's calls go (musdrv.pas).</summary>
public interface IMusicOutput
{
    void StartDriver(byte bank);

    void StartPlayback();

    void StopHook();
}

/// <summary>
/// The two drivers of music.pas behind <see cref="MusicSwitch"/>: the effects driver and the music driver. The speaker belongs to one at
/// a time: a sound effect stops the music, and music resets the effects.
/// </summary>
public sealed class DkkSoundDrivers : ISoundDrivers, IDkkSound
{
    private readonly IEffectsOutput? effects;
    private readonly IMusicOutput? music;
    private bool muted;

    public DkkSoundDrivers(IEffectsOutput? effects, IMusicOutput? music)
    {
        this.effects = effects;
        this.music = music;
        Switch = new MusicSwitch(this, SoundCommands.Reset) { Muted = music is null };
    }

    /// <summary>music.pas: SendSoundCommand, StartMusic, StopMusic.</summary>
    public MusicSwitch Switch { get; }

    /// <summary>
    /// GDVars.soundMode = C_Sound.OFF, as Ctrl-S leaves it: SoundCommand and StartSound do nothing (sounddrv.pas:46-84) and StartMusic
    /// returns (music.pas:50). Music already playing goes on, and a sound effect still stops it (music.pas:36-41).
    /// </summary>
    public bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            Switch.Muted = value || music is null;
        }
    }

    public bool EffectsResident => Switch.Active == ActiveSoundDriver.Effects;

    public void SendSoundCommand(ushort command) => Switch.SendSoundCommand(command);

    public void StartMusic(ushort block) => Switch.StartMusic(block);

    public void StopMusic() => Switch.StopMusic();

    public void EffectsCommand(ushort command) => effects?.Send(command);

    // SoundDrv.StartSound installs the effects driver and silences both voices (sounddrv.pas:76-84).
    void ISoundDrivers.StartEffectsDriver()
    {
        if (!muted)
        {
            effects?.Send(SoundCommands.Silence);
        }
    }

    void ISoundDrivers.EffectsCommand(ushort command)
    {
        if (!muted)
        {
            effects?.Send(command);
        }
    }

    void ISoundDrivers.StopMusicDriver() => music?.StopHook();

    void ISoundDrivers.StartMusicDriver(ushort block) => music?.StartDriver((byte)block);

    void ISoundDrivers.StartPlayback() => music?.StartPlayback();
}
