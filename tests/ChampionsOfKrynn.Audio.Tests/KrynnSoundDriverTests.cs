using ModernGoldBox.Emulation.Audio.Effects;
using ChampionsOfKrynn.Audio;

namespace ChampionsOfKrynn.Audio.Tests;

public sealed class KrynnSoundDriverTests
{
    public static TheoryData<SoundMode, int> Effects()
    {
        var data = new TheoryData<SoundMode, int>();
        foreach (var mode in new[] { SoundMode.PcSpeaker, SoundMode.Tandy })
        {
            // sounddrv.pas:66-70: commands 2-12 play sounds 1-11.
            for (var sound = 1; sound <= 11; sound++)
            {
                data.Add(mode, sound);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void EveryEffectSoundsAndEnds(SoundMode mode, int sound)
    {
        var player = KrynnSoundDriver.CreatePlayer(
            mode,
            sampleRate: 2_370);

        player.Program(sound);
        var samples = player.RenderSeconds(30);

        Assert.Contains(
            samples.Chunk(2),
            sample => BitConverter.ToInt16(sample) != 0);
        Assert.False(player.Active);
    }

    [Fact]
    public void SpeakerStepLastsItsEightScriptedTicks()
    {
        // soundsA (sounddrv.asm:166) gives sound 9 the script at linked
        // address 0B24h in voice 0 and the idle script, FF 0A 00 00
        // FF 00 00 00, in voices 1-3. Voice 0 sets level 3, pitch, slide and
        // vibrato, then ticks 8; eight ticks later it sets level 0 and
        // ticks 0. The idle scripts end their own voices on the first tick.
        // At 2,370 Hz a tick is 10 samples, so the effect ends on tick 9.
        var player = KrynnSoundDriver.CreatePlayer(
            SoundMode.PcSpeaker,
            sampleRate: 2_370);

        player.Program(9);
        var samples = player.RenderSeconds(2);

        Assert.Equal(90, samples.Length / 2);
        Assert.False(player.Active);
    }

    [Fact]
    public void LinkedAddressesSitOneHundredTwentyHexPastTheObject()
    {
        // The idle script both banks share for sound 0 (sounddrv.asm:162 and
        // 174): set the level to 0, then the ticks to 0.
        var image = new SoundDriverImage(
            KrynnSoundDriverData.Image,
            KrynnSoundDriverData.SpeakerTableOffset,
            KrynnSoundDriverData.TandyTableOffset,
            KrynnSoundDriverData.SpeakerFrequencyTableOffset,
            KrynnSoundDriverData.TandyFrequencyTableOffset,
            KrynnSoundDriver.LinkedBase);

        foreach (var mode in new[] { SoundMode.PcSpeaker, SoundMode.Tandy })
        {
            var idle = (ushort)image.GetScriptAddress(mode, 0, 0);
            var bytes = Enumerable.Range(0, 8)
                .Select(index => image.ReadLinkedByte((ushort)(idle + index)));
            Assert.Equal(
                [0xFF, 0x0A, 0x00, 0x00, 0xFF, 0x00, 0x00, 0x00],
                bytes);
        }
    }
}
