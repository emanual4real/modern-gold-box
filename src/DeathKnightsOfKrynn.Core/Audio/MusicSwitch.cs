namespace DeathKnightsOfKrynn.Core.Audio;

/// <summary>What the speaker is driven by (GDVars.soundActive).</summary>
public enum ActiveSoundDriver : byte
{
    None = 0,
    Effects = 1,
    Music = 2,
}

/// <summary>The two drivers MUSIC.PAS switches between: sounddrv.pas (effects) and musdrv.pas (music), with MUSIC.DAX behind them.</summary>
public interface ISoundDrivers
{
    /// <summary>SoundDrv.StartSound: installs the effects driver.</summary>
    void StartEffectsDriver();

    /// <summary>SoundDrv.SoundCommand.</summary>
    void EffectsCommand(ushort command);

    /// <summary>MusDrv.StopHook: removes the music driver.</summary>
    void StopMusicDriver();

    /// <summary>Music.LoadMusicBank and MusDrv.StartDriver: loads a parameter block of MUSIC.DAX and installs the music driver with it.</summary>
    void StartMusicDriver(ushort block);

    /// <summary>MusDrv.StartPlayback(0).</summary>
    void StartPlayback();
}

/// <summary>music.pas (DKK): which driver owns the speaker, and the switches between them.</summary>
/// <param name="drivers">The drivers.</param>
/// <param name="soundReset">GDConsts.soundReset: the effects command that resets the effects driver.</param>
// The drivers behind ISoundDrivers run the original code in the 8086 host of ModernGoldBox.Emulation: DkkSoundEffects (effects) and DkkMusic
// (MUSIC.DAX, DeathKnightsMusicDriver) in DeathKnightsOfKrynn.MonoGame (decided 2026-12-23: keep the original drivers).
public sealed class MusicSwitch(ISoundDrivers drivers, ushort soundReset)
{
    /// <summary>GDVars.soundActive.</summary>
    public ActiveSoundDriver Active { get; private set; }

    /// <summary>GDVars.currentMusic: the block the music driver was installed with.</summary>
    public ushort CurrentMusic { get; private set; }

    /// <summary>GDVars.soundMode = C_Sound.OFF.</summary>
    public bool Muted { get; set; }

    /// <summary>music.pas:SendSoundCommand (11): stops the music driver, installs the effects driver if none is, then plays the command.</summary>
    // The source's drivers set GDVars.soundActive themselves (sounddrv.pas:62, 80; musdrv.pas:43, 65); this class records it as the calls
    // are made, which is the same state without the shared global.
    public void SendSoundCommand(ushort command)
    {
        if (Active == ActiveSoundDriver.Music)
        {
            drivers.StopMusicDriver();
            Active = ActiveSoundDriver.None;
        }

        if (Active == ActiveSoundDriver.None)
        {
            drivers.StartEffectsDriver();
            Active = ActiveSoundDriver.Effects;
        }

        drivers.EffectsCommand(command);
    }

    /// <summary>music.pas:RestoreSoundDriver (14): stops the music driver, then starts the effects driver.</summary>
    public void RestoreSoundDriver()
    {
        if (Active == ActiveSoundDriver.Music)
        {
            drivers.StopMusicDriver();
        }

        drivers.StartEffectsDriver();
        Active = ActiveSoundDriver.Effects;
    }

    /// <summary>
    /// music.pas:StartMusic (20): nothing while sound is off. The effects driver is reset; a music driver installed with another block is
    /// shut down; with no driver installed the block is loaded and the music driver installed. Then playback starts.
    /// </summary>
    // The reset command (GDConsts.soundReset, 255) makes the effects driver remove itself and clear soundActive (sounddrv.pas:58-65), so the
    // music driver is then installed; here the reset is recorded as doing so.
    public void StartMusic(ushort block)
    {
        if (Muted)
        {
            return;
        }

        if (Active == ActiveSoundDriver.Effects)
        {
            drivers.EffectsCommand(soundReset);
            Active = ActiveSoundDriver.None;
        }

        if (CurrentMusic != block && Active == ActiveSoundDriver.Music)
        {
            drivers.StopMusicDriver();
            Active = ActiveSoundDriver.None;
        }

        if (Active == ActiveSoundDriver.None)
        {
            CurrentMusic = block;
            drivers.StartMusicDriver(block);
            Active = ActiveSoundDriver.Music;
        }

        drivers.StartPlayback();
    }

    /// <summary>music.pas:StopMusic (23): shuts down the music driver if it is installed.</summary>
    public void StopMusic()
    {
        if (Active == ActiveSoundDriver.Music)
        {
            drivers.StopMusicDriver();
            Active = ActiveSoundDriver.None;
        }
    }
}
