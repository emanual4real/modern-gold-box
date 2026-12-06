using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Presentation.Audio;

namespace ModernGoldBox.Presentation.Tests;

public sealed class SoundDriverPlayerTests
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

        Assert.All(
            samples.Chunk(2),
            sample => Assert.Equal(
                0,
                BitConverter.ToInt16(sample)));
    }

    [Fact]
    public void EmbeddedBankRejectsUnverifiedTandyPlayback()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => KrynnSoundDriver.CreatePlayer(
                SoundMode.Tandy));
    }

    [Fact]
    public void RendersSyntheticScriptDeterministically()
    {
        var player = new SoundDriverPlayer(
            CreateImage(),
            SoundMode.PcSpeaker,
            sampleRate: 2_370);

        player.Program(1);

        var first = player.RenderSeconds(1);
        var secondPlayer = new SoundDriverPlayer(
            CreateImage(),
            SoundMode.PcSpeaker,
            sampleRate: 2_370);
        secondPlayer.Program(1);
        var second = secondPlayer.RenderSeconds(1);

        Assert.Equal(first, second);
        Assert.Contains(first.Chunk(2), sample =>
            BitConverter.ToInt16(sample) != 0);
        Assert.False(player.Active);
    }

    [Fact]
    public void SilenceReturnsAZeroBuffer()
    {
        var player = new SoundDriverPlayer(
            CreateImage(),
            SoundMode.PcSpeaker,
            sampleRate: 2_370);

        var samples = player.RenderSeconds(0.01);

        Assert.All(
            samples.Chunk(2),
            sample => Assert.Equal(
                0,
                BitConverter.ToInt16(sample)));
        Assert.False(player.Active);
    }

    private static SoundDriverImage CreateImage()
    {
        var image = new byte[416];
        WriteWord(image, 8, 128);
        WriteWord(image, 16, 0x0D91);
        WriteWord(image, 40, 0x0FF0);
        new byte[]
        {
            0xFF, 0x16, 0x80, 0x01,
            0xFF, 0x0E, 0x01, 0x00,
            0xFF, 0x00, 0x01, 0x00,
        }.CopyTo(image, 128);
        new byte[]
        {
            0x00, 0x80, 0x04,
            0xFA,
            0xFF, 0x00, 0x00, 0x00,
        }.CopyTo(image, 140);
        WriteWord(image, 384, 0x4003);
        WriteWord(image, 386, 0xFFFF);
        WriteWord(image, 388, 0);
        WriteWord(image, 390, 4);
        return new(
            image,
            speakerTableOffset: 0,
            tandyTableOffset: 84,
            speakerFrequencyTableOffset: 16,
            tandyFrequencyTableOffset: 40,
            waveTableOffset: 64,
            soundCount: 2);
    }

    private static void WriteWord(
        byte[] target,
        int offset,
        ushort value)
    {
        target[offset] = (byte)value;
        target[offset + 1] = (byte)(value >> 8);
    }
}
