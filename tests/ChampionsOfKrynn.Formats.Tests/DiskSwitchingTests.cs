using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DiskSwitchingTests
{
    // daxio.pas:PushState, line 370: (side + 1) shr 1.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(6, 3)]
    public void WritingTheDiskRegisterSelectsTheDisk(ushort side, byte disk)
    {
        var memory = new GbvmMemory { Disk = new GameDisk() };

        memory.WriteWord(0x7F12, side);

        Assert.Equal(disk, memory.Disk.Number);
        // eclmenu.pas:SpecialReadZ1, line 565 reads the disk, not the word.
        Assert.Equal(disk, memory.ReadWord(0x7F12));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 1)]
    public void RestoringASaveTakesItsDisk(byte saved, byte disk)
    {
        var gameDisk = new GameDisk();

        gameDisk.Restore(saved);

        Assert.Equal(disk, gameDisk.Number);
    }

    [Fact]
    public void ArchivesFollowTheDisk()
    {
        var disk = new GameDisk();
        var archives = new DiskArchives(disk, path => new[] { (byte)path[^5] });
        var geo = archives.Follow("GEO1.DAX");
        var demo = archives.Follow("ECL2.DAX");

        disk.Restore(3);

        Assert.Equal((byte)'3', geo().Span[0]);
        Assert.Equal((byte)'2', demo().Span[0]);
    }

    // saveload.pas:527-557: MON<disk>CHA, MON<disk>SPC and MON<disk>ITM.
    [Theory]
    [InlineData("MON1CHA.DAX", "MON2CHA.DAX")]
    [InlineData("MON1SPC.DAX", "MON2SPC.DAX")]
    [InlineData("MON1ITM.DAX", "MON2ITM.DAX")]
    public void MonsterArchivesFollowTheDisk(string diskOne, string diskTwo)
    {
        var disk = new GameDisk();
        string? read = null;
        var archives = new DiskArchives(disk, path =>
        {
            read = path;
            return ReadOnlyMemory<byte>.Empty;
        });
        var follow = archives.Follow(diskOne);

        disk.Restore(2);
        follow();

        Assert.Equal(diskTwo, read);
    }

    [Fact]
    public void AMissingDiskArchiveIsAMissingEntry()
    {
        var archives = new DiskArchives(
            new GameDisk(),
            path => throw new FileNotFoundException(path));

        Assert.Throws<KeyNotFoundException>(() => archives.Follow("HEAD1.DAX")());
    }

    // eclvm.pas:EclArithmetic, lines 127-135: Word results wrap.
    [Theory]
    [InlineData(0x04, 0xFFFF, 2, 1)]
    [InlineData(0x05, 3, 1, 0xFFFE)]
    [InlineData(0x07, 0x8000, 2, 0)]
    public void ArithmeticWrapsLikeAWord(
        byte opcode,
        ushort left,
        ushort right,
        ushort expected)
    {
        byte[] code =
        [
            opcode,
            0x02, (byte)left, (byte)(left >> 8),
            0x02, (byte)right, (byte)(right >> 8),
            0x01, 0x00, 0x4C,
        ];
        var session = new EclSession(new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            code,
            0));

        new EclVirtualMachine(new SystemRandom()).Execute(session);

        Assert.Equal(expected, session.Memory.ReadWord(0x4C00));
    }
}
