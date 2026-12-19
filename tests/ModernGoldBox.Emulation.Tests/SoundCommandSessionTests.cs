using ModernGoldBox.Emulation.Audio.Effects;

namespace ModernGoldBox.Emulation.Tests;

public sealed class SoundCommandSessionTests
{
    [Fact]
    public void SourceCommandsGateOffAndDisabledModes()
    {
        var sink = new RecordingSoundSink();
        var sound = new SoundCommandSession(
            SoundMode.Off,
            sink);

        sound.Start();
        sound.Send(4);
        sound.Send(15);
        sound.Disabled = true;
        sound.Send(15);

        Assert.True(sound.Active);
        Assert.Equal([15], sink.Commands);
    }

    [Fact]
    public void StopDispatchesAndClearsActiveState()
    {
        var sink = new RecordingSoundSink();
        var sound = new SoundCommandSession(
            SoundMode.PcSpeaker,
            sink);

        sound.Start();
        sound.Send(255);
        sound.Send(16);

        Assert.False(sound.Active);
        Assert.Equal([0, 255], sink.Commands);
    }

    private sealed class RecordingSoundSink :
        ISoundCommandSink
    {
        public List<ushort> Commands { get; } = [];

        public void SendSoundCommand(
            ushort commandId) =>
            Commands.Add(commandId);
    }
}
