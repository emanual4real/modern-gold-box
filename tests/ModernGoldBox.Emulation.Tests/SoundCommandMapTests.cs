using ModernGoldBox.Emulation.Audio.Effects;

namespace ModernGoldBox.Emulation.Tests;

public sealed class SoundCommandMapTests
{
    private static readonly SoundCommandMap Map = new([0, 255], [1], FirstSound: 2, LastSound: 12);

    [Theory]
    [InlineData(0, true, false, false)]
    [InlineData(255, true, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(2, false, false, true)]
    [InlineData(12, false, false, true)]
    [InlineData(13, false, false, false)]
    [InlineData(15, false, false, false)]
    public void ClassifiesCommands(ushort command, bool silence, bool enable, bool sound)
    {
        Assert.Equal(silence, Map.IsSilence(command));
        Assert.Equal(enable, Map.IsEnable(command));
        Assert.Equal(sound, Map.IsSound(command));
    }

    [Fact]
    public void ADriverBuildsPlayersFromItsImage()
    {
        var table = new byte[64];
        var driver = new SoundEffectsDriver(new SoundDriverImage(table, 0, 0, 0, 0, soundCount: 1), Map);

        var player = driver.CreatePlayer(SoundMode.PcSpeaker, 8000);

        Assert.Equal(8000, player.SampleRate);
        Assert.Same(Map, driver.Commands);
    }
}
