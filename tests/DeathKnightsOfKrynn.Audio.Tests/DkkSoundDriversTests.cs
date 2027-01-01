using DeathKnightsOfKrynn.Core.Audio;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Audio.Tests;

// sounddrv.pas:StartSound (DKK 76-84), music.pas (DKK 35-96).
public sealed class DkkSoundDriversTests
{
    private sealed class Outputs : IEffectsOutput, IMusicOutput
    {
        public List<string> Calls { get; } = [];
        public void Send(ushort command) => Calls.Add($"effect {command}");
        public void StartDriver(byte bank) => Calls.Add($"driver {bank}");
        public void StartPlayback() => Calls.Add("play");
        public void StopHook() => Calls.Add("stop");
    }

    // sounddrv.pas:76-84: installing the effects driver silences both voices (command 1) before the sound asked for.
    [Fact]
    public void StartingTheEffectsDriverSilencesItsVoices()
    {
        var outputs = new Outputs();
        var drivers = new DkkSoundDrivers(outputs, outputs);

        drivers.SendSoundCommand(SoundCommands.Step);

        Assert.Equal(["effect 1", "effect 10"], outputs.Calls);
        Assert.True(drivers.EffectsResident);
    }

    // sounddrv.pas:78 and music.pas:50: with sound off the driver is not installed and no music starts.
    [Fact]
    public void WithSoundOffNothingIsSent()
    {
        var outputs = new Outputs();
        var drivers = new DkkSoundDrivers(outputs, outputs) { Muted = true };

        drivers.SendSoundCommand(SoundCommands.Step);
        drivers.StartMusic(2);

        Assert.Empty(outputs.Calls);
    }

    [Fact]
    public void MusicLoadsItsBlockAndPlaysAndAnEffectStopsIt()
    {
        var outputs = new Outputs();
        var drivers = new DkkSoundDrivers(outputs, outputs);

        drivers.StartMusic(2);
        drivers.SendSoundCommand(SoundCommands.Step);

        Assert.Equal(["driver 2", "play", "stop", "effect 1", "effect 10"], outputs.Calls);
    }

    // music.pas:LoadDriverCode reads entry 0 of MUSIC.DAX, LoadMusicBank (85-96) the entry asked for.
    [Fact]
    public void TheDriverIsEntryZeroAndABlockIsItsOwnEntry()
    {
        var file = new DkkMusicFile(Archive((0, [1, 2, 3]), (2, [4, 5])));

        Assert.Equal([1, 2, 3], file.Driver!);
        Assert.Equal([4, 5], file.Bank(2)!);
        Assert.Null(file.Bank(9));
    }

    // A DAX archive with each entry stored as one literal run.
    private static byte[] Archive(params (byte Id, byte[] Data)[] entries)
    {
        using var archive = new MemoryStream();
        using var writer = new BinaryWriter(archive);
        writer.Write((ushort)(entries.Length * DaxArchiveCodec.EntrySize));
        var position = 0u;
        foreach (var (id, data) in entries)
        {
            writer.Write(id);
            writer.Write(position);
            writer.Write((ushort)data.Length);
            writer.Write((ushort)(data.Length + 1));
            position += (uint)data.Length + 1;
        }
        foreach (var (_, data) in entries)
        {
            writer.Write((byte)(data.Length - 1));
            writer.Write(data);
        }
        return archive.ToArray();
    }
}
