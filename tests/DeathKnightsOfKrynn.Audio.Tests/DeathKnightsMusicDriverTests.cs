using DeathKnightsOfKrynn.Audio;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Audio.Tests;

/// <summary>
/// Optional validation against the user's own MUSIC.DAX (read-only): the real driver image installs on each card the
/// host answers for and plays something. Skipped when the game files are not present.
/// </summary>
public sealed class DeathKnightsMusicDriverTests
{
    [Theory]
    [InlineData(DeathKnightsMusicCard.AdLib)]
    [InlineData(DeathKnightsMusicCard.Cms)]
    [InlineData(DeathKnightsMusicCard.Tandy)]
    [InlineData(DeathKnightsMusicCard.PcSpeaker)]
    public void TheRealDriverPlaysOnEachCard(DeathKnightsMusicCard card)
    {
        if (!TryLoad(out var driver, out var score))
        {
            return;
        }

        var player = new DeathKnightsMusicPlayer(driver, score, card, 44_100);
        player.Start();
        Assert.Equal(card switch
        {
            DeathKnightsMusicCard.PcSpeaker => 0,
            DeathKnightsMusicCard.Tandy => 1,
            DeathKnightsMusicCard.AdLib => 2,
            _ => 3,
        }, player.Driver.DetectedDevice);
        var samples = new short[44_100 * 4];
        player.Render(samples);

        Assert.Contains(samples, sample => sample != 0);
        player.Stop();
        var after = new short[256];
        player.Render(after);
        Assert.All(after, sample => Assert.Equal(0, sample));
    }

    private static bool TryLoad(out byte[] driver, out byte[] score)
    {
        driver = [];
        score = [];
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "original content")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            return false;
        }

        var path = Path.Combine(directory.FullName, "original content", "Death Knights of Krynn", "GAME", "DKK", "MUSIC.DAX");
        if (!File.Exists(path))
        {
            return false;
        }

        var archive = File.ReadAllBytes(path);
        var codec = new DaxArchiveCodec();
        driver = codec.ReadEntry(archive, 0, 0xFFFF).Data.ToArray();
        score = codec.ReadEntry(archive, 1, 0xFFFF).Data.ToArray();
        return true;
    }
}

/// <summary>The host's calling convention, on a stub image that returns the code it was called with (musdrv.pas:DriverCall).</summary>
public sealed class DeathKnightsMusicHostTests
{
    // push bp; mov bp,sp; mov ax,[bp+6]; pop bp; retf -- argSeg, argOfs, code are pushed in that order, so the code is at bp+6.
    private static readonly byte[] ReturnTheCode = [0x55, 0x8B, 0xEC, 0x8B, 0x46, 0x06, 0x5D, 0xCB];

    [Fact]
    public void InstallStartAndStopCallTheDriverWithCodes0And1And3()
    {
        var driver = new DeathKnightsMusicDriver(ReturnTheCode, [1, 2, 3], DeathKnightsMusicCard.PcSpeaker, new SilentDevice());
        Assert.Equal(0, driver.Status);

        driver.Start();
        Assert.Equal(1, driver.Status);

        driver.Stop();
        Assert.Equal(3, driver.Status);
    }

    [Fact]
    public void ATickBeforeTheDriverHooksTheTimerIsHarmless()
    {
        var driver = new DeathKnightsMusicDriver(ReturnTheCode, [1], DeathKnightsMusicCard.AdLib, new SilentDevice());

        driver.Tick();
        driver.Tick();

        Assert.Equal(0, driver.Status);
    }

    [Fact]
    public void TheTimerRunsAtAbout72HertzFromThePitReload()
    {
        Assert.Equal(72.8, DeathKnightsMusicDriver.TicksPerSecond, 1);
    }

    [Fact]
    public void AnEmptyImageOrScoreIsRefused()
    {
        Assert.Throws<ArgumentException>(() => new DeathKnightsMusicDriver([], [1], DeathKnightsMusicCard.AdLib, new SilentDevice()));
        Assert.Throws<ArgumentException>(() => new DeathKnightsMusicDriver(ReturnTheCode, [], DeathKnightsMusicCard.AdLib, new SilentDevice()));
    }

    private sealed class SilentDevice : ModernGoldBox.Emulation.Audio.IMusicDevice
    {
        public double SampleRate => 44_100;

        public byte In(ushort port) => 0xFF;

        public void Out(ushort port, byte value)
        {
        }

        public short Generate() => 0;
    }
}
