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

    [Fact]
    public void AnUnknownCardIsRefused() =>
        Assert.Throws<ArgumentException>(() => DeathKnightsSoundDevice.Parse("Gravis"));
}
