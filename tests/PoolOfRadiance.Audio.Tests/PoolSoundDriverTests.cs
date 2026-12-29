using ModernGoldBox.Emulation.Audio.Effects;
using PoolOfRadiance.Audio;

namespace PoolOfRadiance.Audio.Tests;

public sealed class PoolSoundDriverTests
{
    // RES03.PAS:PlaySound (84-116): every sound the game sends (POOLVARS.PAS:1566-1577) sounds on both devices.
    [Theory]
    [InlineData(SoundMode.PcSpeaker)]
    [InlineData(SoundMode.Tandy)]
    public void EverySoundTheGameSendsIsHeard(SoundMode mode)
    {
        for (ushort command = 2; command <= 11; command++)
        {
            var player = PoolSoundDriver.CreatePlayer(mode);
            Assert.True(PoolSoundDriver.Commands.IsSound(command));
            player.Program(command - 1);

            var pcm = player.RenderSeconds(0.1);

            Assert.Contains(pcm, value => value != 0);
        }
    }

    // RES03.PAS:89-101: 0 and 255 silence, 1 turns the output on.
    [Fact]
    public void TheOtherCommandsSilenceAndEnable()
    {
        Assert.True(PoolSoundDriver.Commands.IsSilence(0));
        Assert.True(PoolSoundDriver.Commands.IsSilence(255));
        Assert.True(PoolSoundDriver.Commands.IsEnable(1));
    }
}
