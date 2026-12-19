using ModernGoldBox.Emulation.Audio;

namespace ModernGoldBox.Emulation.Tests;

/// <summary>
/// The SndLoad calling convention (sndload.asm:79-117, sndload.pas:85-110), checked with a synthetic driver: AH 1
/// starts the sound whose segment is in CX, AH 0 is a tick that writes the sound's next byte to OPL register B0h, and
/// AH 2 stops.
/// </summary>
public sealed class ResidentSoundDriverTests
{
    internal static readonly byte[] SyntheticDriver = BuildDriver();

    [Fact]
    public void TicksBeforePlayWriteNothing()
    {
        var (driver, recorder) = Create();
        driver.LoadSound(2, [0x11, 0x22]);

        driver.Tick();

        Assert.Empty(recorder.Writes);
    }

    [Fact]
    public void PlayPassesTheSlotSegmentWithTheSoundAtOffsetZero()
    {
        var (driver, recorder) = Create();
        driver.LoadSound(2, [0x11, 0x22, 0x33]);
        driver.PlaySound(2);

        for (var tick = 1; tick <= 3; tick++)
        {
            recorder.CurrentTick = tick;
            driver.Tick();
        }

        Assert.Equal(
            [new OplWrite(1, 0xB0, 0x11), new OplWrite(2, 0xB0, 0x22), new OplWrite(3, 0xB0, 0x33)],
            recorder.Writes);
    }

    [Fact]
    public void LoadSoundZeroesWhatTheSlotHeldBefore()
    {
        // sndload.pas:96 fills the new buffer with zeroes before copying the chunk.
        var (driver, recorder) = Create();
        driver.LoadSound(3, [0x44, 0x55, 0x66]);
        driver.LoadSound(3, [0x77]);
        driver.PlaySound(3);

        driver.Tick();
        driver.Tick();

        Assert.Equal([0x77, 0x00], recorder.Writes.Select(write => write.Value));
    }

    [Fact]
    public void StopEndsPlayback()
    {
        var (driver, recorder) = Create();
        driver.LoadSound(2, [0x11, 0x22]);
        driver.PlaySound(2);
        driver.Tick();

        driver.Stop();
        driver.Tick();

        Assert.Single(recorder.Writes);
    }

    [Fact]
    public void PlayingAnEmptySlotDoesNothing()
    {
        // sndload.pas:108: PlaySound exits when the slot holds nothing.
        var (driver, recorder) = Create();
        driver.LoadSound(2, [0x11]);
        driver.Shutdown();

        driver.PlaySound(2);
        driver.Tick();

        Assert.Empty(recorder.Writes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    public void SlotsOutsideTwoToFifteenAreRejected(byte slot)
    {
        var (driver, _) = Create();

        Assert.Throws<ArgumentOutOfRangeException>(() => driver.LoadSound(slot, [0x00]));
    }

    [Fact]
    public void TheTimerRateIsThePitClockOver5555h()
    {
        Assert.Equal(54.62, ResidentSoundDriver.TicksPerSecond, 2);
    }

    [Fact]
    public void OplRecorderLatchesTheRegisterBeforeEachValue()
    {
        var recorder = new OplPortRecorder { CurrentTick = 9 };

        recorder.Out(0x388, 0x20);
        recorder.Out(0x389, 0x01);
        recorder.Out(0x389, 0x02);
        recorder.Out(0x61, 0xFF);

        Assert.Equal([new OplWrite(9, 0x20, 0x01), new OplWrite(9, 0x20, 0x02)], recorder.Writes);
    }

    private static (ResidentSoundDriver Driver, OplPortRecorder Recorder) Create()
    {
        var recorder = new OplPortRecorder();
        return (new ResidentSoundDriver(SyntheticDriver, recorder), recorder);
    }

    private static byte[] BuildDriver()
    {
        // Variables at 100h: playing flag, sound segment (102h), read offset (104h).
        byte[] code =
        [
            0x1E,                               // 00 push ds
            0x0E,                               // 01 push cs
            0x1F,                               // 02 pop ds
            0x80, 0xFC, 0x01,                   // 03 cmp ah,1
            0x74, 0x2A,                         // 06 jz play (32h)
            0x80, 0xFC, 0x02,                   // 08 cmp ah,2
            0x74, 0x36,                         // 0B jz stop (43h)
            0x80, 0x3E, 0x00, 0x01, 0x00,       // 0D cmp byte [100h],0
            0x74, 0x34,                         // 12 jz done (48h)
            0x8E, 0x06, 0x02, 0x01,             // 14 mov es,[102h]
            0x8B, 0x36, 0x04, 0x01,             // 18 mov si,[104h]
            0x26, 0x8A, 0x04,                   // 1C mov al,es:[si]
            0x46,                               // 1F inc si
            0x89, 0x36, 0x04, 0x01,             // 20 mov [104h],si
            0x88, 0xC4,                         // 24 mov ah,al
            0xBA, 0x88, 0x03,                   // 26 mov dx,388h
            0xB0, 0xB0,                         // 29 mov al,0B0h
            0xEE,                               // 2B out dx,al
            0x42,                               // 2C inc dx
            0x88, 0xE0,                         // 2D mov al,ah
            0xEE,                               // 2F out dx,al
            0xEB, 0x16,                         // 30 jmp done (48h)
            0x89, 0x0E, 0x02, 0x01,             // 32 play: mov [102h],cx
            0xC7, 0x06, 0x04, 0x01, 0x00, 0x00, // 36 mov word [104h],0
            0xC6, 0x06, 0x00, 0x01, 0x01,       // 3C mov byte [100h],1
            0xEB, 0x05,                         // 41 jmp done (48h)
            0xC6, 0x06, 0x00, 0x01, 0x00,       // 43 stop: mov byte [100h],0
            0x1F,                               // 48 done: pop ds
            0xCB,                               // 49 retf
        ];
        var image = new byte[0x110];
        code.CopyTo(image, 0);
        return image;
    }
}
