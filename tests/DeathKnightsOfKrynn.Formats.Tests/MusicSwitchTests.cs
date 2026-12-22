using DeathKnightsOfKrynn.Core.Audio;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from music.pas (DKK) SendSoundCommand 36, RestoreSoundDriver 43, StartMusic 48, StopMusic and sounddrv.pas SoundCommand.
public sealed class MusicSwitchTests
{
    private sealed class Log : ISoundDrivers
    {
        public List<string> Calls { get; } = [];
        public void StartEffectsDriver() => Calls.Add("startfx");
        public void EffectsCommand(ushort command) => Calls.Add($"fx{command}");
        public void StopMusicDriver() => Calls.Add("stopmusic");
        public void StartMusicDriver(ushort block) => Calls.Add($"music{block}");
        public void StartPlayback() => Calls.Add("play");
    }

    private static (MusicSwitch Switch, Log Log) Make()
    {
        var log = new Log();
        return (new MusicSwitch(log, 255), log);
    }

    [Fact]
    public void ASoundCommandInstallsTheEffectsDriverOnce()
    {
        var (sw, log) = Make();
        sw.SendSoundCommand(5);
        sw.SendSoundCommand(6);
        Assert.Equal(["startfx", "fx5", "fx6"], log.Calls);
        Assert.Equal(ActiveSoundDriver.Effects, sw.Active);
    }

    [Fact]
    public void ASoundCommandStopsMusicFirst()
    {
        var (sw, log) = Make();
        sw.StartMusic(3);
        log.Calls.Clear();
        sw.SendSoundCommand(5);
        Assert.Equal(["stopmusic", "startfx", "fx5"], log.Calls);
    }

    [Fact]
    public void StartMusicInstallsTheDriverAndPlays()
    {
        var (sw, log) = Make();
        sw.StartMusic(3);
        Assert.Equal(["music3", "play"], log.Calls);
        Assert.Equal((ActiveSoundDriver.Music, (ushort)3), (sw.Active, sw.CurrentMusic));
    }

    [Fact]
    public void StartMusicResetsTheEffectsDriverFirst()
    {
        var (sw, log) = Make();
        sw.SendSoundCommand(5);
        log.Calls.Clear();
        sw.StartMusic(2);
        Assert.Equal(["fx255", "music2", "play"], log.Calls);
    }

    [Fact]
    public void ANewBlockReplacesTheMusicDriver()
    {
        var (sw, log) = Make();
        sw.StartMusic(2);
        log.Calls.Clear();
        sw.StartMusic(4);
        Assert.Equal(["stopmusic", "music4", "play"], log.Calls);
    }

    [Fact]
    public void TheSameBlockOnlyRestartsPlayback()
    {
        var (sw, log) = Make();
        sw.StartMusic(2);
        log.Calls.Clear();
        sw.StartMusic(2);
        Assert.Equal(["play"], log.Calls);
    }

    [Fact]
    public void MutedSoundDoesNothing()
    {
        var (sw, log) = Make();
        sw.Muted = true;
        sw.StartMusic(2);
        Assert.Empty(log.Calls);
    }

    [Fact]
    public void RestoreAndStopHandBackTheSpeaker()
    {
        var (sw, log) = Make();
        sw.StartMusic(2);
        sw.RestoreSoundDriver();
        Assert.Equal(ActiveSoundDriver.Effects, sw.Active);
        sw.StartMusic(2);
        sw.StopMusic();
        Assert.Equal(ActiveSoundDriver.None, sw.Active);
        Assert.Equal("stopmusic", log.Calls[^1]);
    }
}
