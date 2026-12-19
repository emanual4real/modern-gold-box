using ModernGoldBox.Emulation.Audio.Effects;

namespace ChampionsOfKrynn.Audio;

public static class KrynnSoundDriver
{
    /// <summary>
    /// Where SOUNDDRV.OBJ starts in the SoundDrv unit's code segment, which is also the driver's data segment
    /// (sounddrv.asm:399-400 and 468-469, <c>mov ax,CODE</c> then <c>mov ds,ax</c>). The pointers in sounddrv.asm's tables and scripts are linked
    /// addresses: bank A's sound 10 (soundsA, sounddrv.asm:167) points at 0918h, the first byte of <c>scripts</c>,
    /// which is 07F8h in the object, and every other table, script, envelope and wave pointer lands on a script, an
    /// envelope or a wave table with the same 120h difference.
    /// </summary>
    public const ushort LinkedBase = 0x0120;

    // sounddrv.pas:66-70: commands 2-12 load bank B in Tandy mode and bank A
    // otherwise.
    public static SoundDriverPlayer CreatePlayer(
        SoundMode mode,
        int sampleRate = 44_100) =>
        new(
            new(
                KrynnSoundDriverData.Image,
                KrynnSoundDriverData.SpeakerTableOffset,
                KrynnSoundDriverData.TandyTableOffset,
                KrynnSoundDriverData.SpeakerFrequencyTableOffset,
                KrynnSoundDriverData.TandyFrequencyTableOffset,
                LinkedBase),
            mode,
            sampleRate);
}
