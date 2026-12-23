using DeathKnightsOfKrynn.Audio;
using DeathKnightsOfKrynn.Core.Audio;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// The two drivers of music.pas behind <see cref="MusicSwitch"/>: the effects driver (<see cref="DkkSoundEffects"/>) and the
/// music driver (<see cref="DkkMusic"/>). The speaker belongs to one at a time: a sound effect stops the music, and music
/// resets the effects.
/// </summary>
public sealed class DkkAudio : ISoundDrivers, IDisposable
{
    private readonly DkkSoundEffects? effects;
    private readonly DkkMusic? music;

    public DkkAudio(DkkSoundEffects? effects, DkkMusic? music)
    {
        this.effects = effects;
        this.music = music;
        Switch = new MusicSwitch(this, SoundCommands.Reset) { Muted = music is null };
    }

    private bool muted;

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

    /// <summary>music.pas: SendSoundCommand, StartMusic, StopMusic.</summary>
    public MusicSwitch Switch { get; }

    /// <summary>
    /// Opens MUSIC.DAX in the content directory for <paramref name="card"/>; null when there is no card to play on or the file is
    /// missing.
    /// </summary>
    // PORT DEFECT: a missing MUSIC.DAX stops the original game with "unable to load com file" (music.pas:LoadDriverCode,
    // 80-84); here the game plays without music.
    public static DkkMusic? OpenMusic(string contentDirectory, DeathKnightsMusicCard? card)
    {
        if (card is null)
        {
            return null;
        }

        var path = Path.Combine(contentDirectory, "MUSIC.DAX");
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("MUSIC.DAX was not found: there is no music.");
            return null;
        }

        var archive = File.ReadAllBytes(path);
        var codec = new DaxArchiveCodec();
        var driver = ReadBlock(codec, archive, 0);
        if (driver is null)
        {
            Console.Error.WriteLine("MUSIC.DAX has no driver: there is no music.");
            return null;
        }

        return new DkkMusic(card.Value, driver, bank => ReadBlock(codec, archive, bank));
    }

    // SoundDrv.StartSound silences both voices (sounddrv.pas:76-84).
    /// <summary>
    /// SoundDrv.SoundCommand called directly, as gameio.pas:129-139 does for Ctrl-S: it neither stops the music nor installs the effects
    /// driver. The caller has applied the sound mode, which is what gates the source's SoundCommand.
    /// </summary>
    public void EffectsCommand(ushort command) => effects?.Send(command);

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

    public void Dispose()
    {
        effects?.Dispose();
        music?.Dispose();
    }

    private static byte[]? ReadBlock(DaxArchiveCodec codec, byte[] archive, byte id)
    {
        try
        {
            return codec.ReadEntry(archive, id, 0xFFFF).Data;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }
}
