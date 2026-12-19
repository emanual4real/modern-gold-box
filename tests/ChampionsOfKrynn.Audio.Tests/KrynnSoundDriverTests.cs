using ModernGoldBox.Emulation.Audio.Effects;
using ChampionsOfKrynn.Audio;

namespace ChampionsOfKrynn.Audio.Tests;

public sealed class KrynnSoundDriverTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void EmbeddedPcSpeakerEffectRenders(int sound)
    {
        var player = KrynnSoundDriver.CreatePlayer(
            SoundMode.PcSpeaker,
            sampleRate: 2_370);

        player.Program(sound);
        var samples = player.RenderSeconds(30);

        Assert.NotEmpty(samples);
        Assert.False(player.Active);
    }

    [Fact]
    public void SourceStepEffectRendersAudiblePcm()
    {
        var player = KrynnSoundDriver.CreatePlayer(
            SoundMode.PcSpeaker,
            sampleRate: 2_370);

        player.Program(9);
        var samples = player.RenderSeconds(2);

        Assert.Contains(
            samples.Chunk(2),
            sample =>
                BitConverter.ToInt16(sample) != 0);
    }

    [Fact]
    public void SpeakerCompatibilityModePreservesIdleVoiceDefect()
    {
        var player = KrynnSoundDriver.CreatePlayer(
            SoundMode.PcSpeaker,
            sampleRate: 2_370,
            preserveSpeakerIdleVoiceDefect: true);

        player.Program(9);
        var samples = player.RenderSeconds(1);

        // sounddrv.asm:556-581: updateSpeaker gives the speaker to voice 0
        // right after voice 0's own step, before the idle scripts in voices
        // 1-3 clear its duration, so the effect is a single 1/237 s tick
        // instead of its tone.
        Assert.False(player.Active);
        Assert.InRange(
            samples.Length / 2,
            1,
            2_370 / SoundDriverPlayer.DriverTicksPerSecond);
    }

    [Fact]
    public void EmbeddedBankRejectsUnverifiedTandyPlayback()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => KrynnSoundDriver.CreatePlayer(
                SoundMode.Tandy));
    }
}
