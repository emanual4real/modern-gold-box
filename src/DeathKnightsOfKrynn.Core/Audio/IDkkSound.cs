namespace DeathKnightsOfKrynn.Core.Audio;

/// <summary>The sound the game loop asks for (music.pas's procedures, and gameio.pas's direct calls of the effects driver).</summary>
public interface IDkkSound
{
    /// <summary>Music.SendSoundCommand: a sound effect, which stops the music.</summary>
    void SendSoundCommand(ushort command);

    /// <summary>Music.StartMusic: a block of MUSIC.DAX.</summary>
    void StartMusic(ushort block);

    /// <summary>Music.StopMusic.</summary>
    void StopMusic();

    /// <summary>SoundDrv.SoundCommand called directly, as for Ctrl-S: it neither stops the music nor installs the effects driver.</summary>
    void EffectsCommand(ushort command);

    /// <summary>GDVars.soundActive = 1: the effects driver is the one resident.</summary>
    bool EffectsResident { get; }

    /// <summary>GDVars.soundMode = C_Sound.OFF.</summary>
    bool Muted { set; }
}
