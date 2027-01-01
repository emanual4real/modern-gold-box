using DeathKnightsOfKrynn.Audio;
using ModernGoldBox.Emulation.Audio.Effects;

namespace DeathKnightsOfKrynn.Audio.Tests;

// Expectations come from sounddrv.pas (DKK) SoundCommand 46-74, which starts sound cmd - 1 for the commands 2 to 14, and from
// sounddrv.asm (DKK), whose data region this reads.
public sealed class DeathKnightsSoundDriverTests
{
    public static TheoryData<SoundMode, int> Effects()
    {
        var data = new TheoryData<SoundMode, int>();
        foreach (var mode in new[] { SoundMode.PcSpeaker, SoundMode.Tandy })
        {
            for (var command = DeathKnightsSoundDriver.FirstSoundCommand; command <= DeathKnightsSoundDriver.LastSoundCommand; command++)
            {
                data.Add(mode, command - 1);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void EveryCommandedSoundIsReadAndRuns(SoundMode mode, int sound)
    {
        var player = DeathKnightsSoundDriver.CreatePlayer(mode, sampleRate: 2_370);

        player.Program(sound);
        var samples = player.RenderSeconds(30);

        Assert.Contains(samples.Chunk(2), sample => BitConverter.ToInt16(sample) != 0);
        Assert.False(player.Active);
    }

    // sounddrv.pas:31-37: tune 0 silences the voices. Lines 39-41: while the voice byte is 0 they are kept quiet, and
    // SoundCommand 0 (lines 57-58) sets it to 1.
    [Theory]
    [InlineData(SoundMode.PcSpeaker)]
    [InlineData(SoundMode.Tandy)]
    public void TheVoicesCanBeSilencedAndKeptQuiet(SoundMode mode)
    {
        var sound = DeathKnightsSoundDriver.FirstSoundCommand - 1;
        var player = DeathKnightsSoundDriver.CreatePlayer(mode, sampleRate: 2_370);

        player.SetOutputEnabled(false);
        player.Program(sound);
        Assert.All(player.RenderSeconds(0.05).Chunk(2), sample => Assert.Equal(0, BitConverter.ToInt16(sample)));

        player.SetOutputEnabled(true);
        player.Program(sound);
        Assert.Contains(player.RenderSeconds(0.05).Chunk(2), sample => BitConverter.ToInt16(sample) != 0);

        player.Program(sound);
        player.Silence();
        Assert.False(player.Active);
    }
}

public sealed class DeathKnightsSoundDeviceTests
{
    [Theory]
    [InlineData("Off", SoundMode.Off)]
    [InlineData("tandy", SoundMode.Tandy)]
    [InlineData("PcSpeaker", SoundMode.PcSpeaker)]
    [InlineData("AdLib", SoundMode.PcSpeaker)] // sounddrv.pas:69-70: every mode but Tandy plays the effects on the speaker
    public void TheEffectsDeviceFollowsTheSoundCard(string value, SoundMode expected) =>
        Assert.Equal(expected, DeathKnightsSoundDevice.Parse(value));

    [Theory]
    [InlineData("AdLib", DeathKnightsMusicCard.AdLib)]
    [InlineData("cms", DeathKnightsMusicCard.Cms)]
    [InlineData("Tandy", DeathKnightsMusicCard.Tandy)]
    [InlineData("PcSpeaker", DeathKnightsMusicCard.PcSpeaker)]
    [InlineData("Roland", DeathKnightsMusicCard.PcSpeaker)] // MUSIC.DAX has no Roland driver: only the speaker would answer
    public void TheMusicCardFollowsTheSetting(string value, DeathKnightsMusicCard expected) =>
        Assert.Equal(expected, DeathKnightsSoundDevice.ParseMusic(value));

    [Fact]
    public void OffPlaysNoMusic() => Assert.Null(DeathKnightsSoundDevice.ParseMusic("off"));

    [Fact]
    public void AnUnknownCardIsRefused() =>
        Assert.Throws<ArgumentException>(() => DeathKnightsSoundDevice.Parse("Gravis"));
}
