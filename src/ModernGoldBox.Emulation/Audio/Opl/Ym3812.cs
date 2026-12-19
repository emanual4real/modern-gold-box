// A C# port of the YM3812 (OPL2) parts of ymfm by Aaron Giles:
// https://github.com/aaronsgiles/ymfm, commit 7c14828549bcfc0fde5347aa32518eb25386d68b
// (ymfm.h, ymfm_fm.h, ymfm_fm.ipp, ymfm_opl.h, ymfm_opl.cpp).
//
// BSD 3-Clause License
//
// Copyright (c) 2021, Aaron Giles
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// 1. Redistributions of source code must retain the above copyright notice, this
//    list of conditions and the following disclaimer.
//
// 2. Redistributions in binary form must reproduce the above copyright notice,
//    this list of conditions and the following disclaimer in the documentation
//    and/or other materials provided with the distribution.
//
// 3. Neither the name of the copyright holder nor the names of its
//    contributors may be used to endorse or promote products derived from
//    this software without specific prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
// DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
// FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
// DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
// SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
// CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
// OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
// OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
//
// Differences from ymfm: only the OPL2 revision is kept, specialised from the
// templates; the timers, IRQ and CSM key-on are not emulated (see the
// Unimplemented note on WriteMode), and save states and debug logging are left
// out.

using System.Numerics;

namespace ModernGoldBox.Emulation.Audio.Opl;

/// <summary>
/// The Yamaha YM3812 (OPL2) FM synthesizer on the AdLib card: nine two-operator channels, or six plus five rhythm
/// voices. Write registers through <see cref="WriteAddress"/> and <see cref="WriteData"/>, then call
/// <see cref="Generate"/> once per output sample at <see cref="SampleRate"/>.
/// </summary>
public sealed class Ym3812
{
    /// <summary>The AdLib card's crystal: the NTSC colour-burst 14.31818 MHz divided by four.</summary>
    public const int AdLibClockHertz = 3_579_545;

    internal const int Channels = 9;
    internal const int Operators = 18;
    internal const int WaveformLength = 0x400;

    private const int RegisterMode = 0x04;
    private const int Prescale = 4;
    private const uint AllChannels = (1u << Channels) - 1;
    private const int KeyOnNormal = 0;
    private const int KeyOnRhythm = 1;
    private const int KeyOnCsm = 2;

    private readonly byte[] registers = new byte[0x100];
    private readonly ushort[][] waveforms = new ushort[4][];
    private readonly Operator[] operators = new Operator[Operators];
    private readonly Channel[] channels = new Channel[Channels];

    private byte address;
    private uint envelopeCounter;
    private uint activeChannels = AllChannels;
    private uint modifiedChannels = AllChannels;
    private uint prepareCount;
    private ushort lfoAmCounter;
    private ushort lfoPmCounter;
    private uint noiseLfsr = 1;
    private byte lfoAm;

    public Ym3812(int clockHertz = AdLibClockHertz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clockHertz);
        SampleRate = (double)clockHertz / (Prescale * Operators);
        BuildWaveforms();
        for (var index = 0; index < Operators; index++)
        {
            operators[index] = new Operator(this, index + (2 * (index / 6)));
        }

        // The fixed OPL2 operator map (opl_registers_base::operator_map).
        int[][] map =
        [
            [0, 3], [1, 4], [2, 5], [6, 9], [7, 10], [8, 11], [12, 15], [13, 16], [14, 17],
        ];
        for (var index = 0; index < Channels; index++)
        {
            channels[index] = new Channel(this, index, operators[map[index][0]], operators[map[index][1]]);
        }
    }

    /// <summary>Output samples per second: the clock over 72, 49,716 Hz on an AdLib.</summary>
    public double SampleRate { get; }

    /// <summary>The status port: no timer flags, with the OPL2's fixed low bits (ym3812::read_status).</summary>
    public byte ReadStatus() => 0x06;

    public void WriteAddress(byte value) => address = value;

    public void WriteData(byte value) => Write(address, value);

    /// <summary>fm_engine_base::write.</summary>
    public void Write(byte register, byte value)
    {
        if (register == RegisterMode)
        {
            WriteMode(value);
            return;
        }

        modifiedChannels = AllChannels;
        registers[register] = value;
        if (register == 0xBD)
        {
            var mask = Bit(value, 5) != 0 ? Bits(value, 0, 5) : 0;
            channels[6].KeyOnOff(Bit(mask, 4) != 0 ? 3u : 0u, KeyOnRhythm);
            channels[7].KeyOnOff(Bit(mask, 0) | (Bit(mask, 3) << 1), KeyOnRhythm);
            channels[8].KeyOnOff(Bit(mask, 2) | (Bit(mask, 1) << 1), KeyOnRhythm);
            return;
        }

        if ((register & 0xF0) == 0xB0 && (register & 0x0F) < Channels)
        {
            channels[register & 0x0F].KeyOnOff(Bit(value, 5) != 0 ? 15u : 0u, KeyOnNormal);
        }
    }

    /// <summary>Advances the chip one sample and returns it (ym3812::generate).</summary>
    public short Generate()
    {
        Clock();
        var output = 0;
        Output(ref output, 1, 32767);
        return RoundTripFloatingPoint(output);
    }

    internal byte Register(int index) => registers[index];

    internal ushort[] Waveform(int index) => waveforms[index];

    internal uint LfoAm => lfoAm;

    internal uint NoiseState => noiseLfsr >> 23;

    internal bool RhythmEnabled => Bit(registers[0xBD], 5) != 0;

    internal static uint Bit(uint value, int start) => (value >> start) & 1;

    internal static uint Bits(uint value, int start, int length) =>
        (value >> start) & ((1u << length) - 1);

    internal static int Clamp(int value, int minimum, int maximum) =>
        value < minimum ? minimum : value > maximum ? maximum : value;

    /// <summary>ymfm's roundtrip_fp: the precision the YM3014 DAC's 3.10 floating-point format keeps.</summary>
    internal static short RoundTripFloatingPoint(int value)
    {
        if (value < -32768)
        {
            return -32768;
        }

        if (value > 32767)
        {
            return 32767;
        }

        var scan = value ^ (value >> 31);
        var exponent = 7 - BitOperations.LeadingZeroCount(unchecked((uint)(scan << 17)));
        exponent = Math.Max(exponent, 1) - 1;
        var mask = (1 << exponent) - 1;
        return (short)(value & ~mask);
    }

    /// <summary>abs_sin_attenuation: the attenuation of |sin| over a quarter wave, in 4.8 format.</summary>
    internal static uint AbsSinAttenuation(uint input)
    {
        if (Bit(input, 8) != 0)
        {
            input = ~input;
        }

        return SinTable[input & 0xFF];
    }

    /// <summary>attenuation_to_volume: converts a 4.8 attenuation to a linear 13-bit volume.</summary>
    internal static uint AttenuationToVolume(uint input) =>
        PowerTable[input & 0xFF] >> (int)(input >> 8);

    // Unimplemented: register 04h's timer loads, timer masks and IRQ reset, and the CSM key-on that timer A drives
    // (fm_engine_base::engine_mode_write and engine_timer_expired). The status read never shows a timer flag.
    private void WriteMode(byte value)
    {
        modifiedChannels = AllChannels;
        if (Bit(value, 7) != 0)
        {
            registers[RegisterMode] |= 0x80;
        }
        else
        {
            registers[RegisterMode] = value;
        }
    }

    private void BuildWaveforms()
    {
        for (var index = 0; index < waveforms.Length; index++)
        {
            waveforms[index] = new ushort[WaveformLength];
        }

        for (uint index = 0; index < WaveformLength; index++)
        {
            waveforms[0][index] = (ushort)(AbsSinAttenuation(index) | (Bit(index, 9) << 15));
        }

        var zero = waveforms[0][0];
        for (uint index = 0; index < WaveformLength; index++)
        {
            waveforms[1][index] = Bit(index, 9) != 0 ? zero : waveforms[0][index];
            waveforms[2][index] = (ushort)(waveforms[0][index] & 0x7FFF);
            waveforms[3][index] = Bit(index, 8) != 0 ? zero : (ushort)(waveforms[0][index] & 0x7FFF);
        }
    }

    private void Clock()
    {
        if (modifiedChannels != 0 || prepareCount++ >= 4096)
        {
            activeChannels = 0;
            for (var index = 0; index < Channels; index++)
            {
                if (channels[index].Prepare())
                {
                    activeChannels |= 1u << index;
                }
            }

            modifiedChannels = 0;
            prepareCount = 0;
        }

        envelopeCounter += 4;
        var lfoRawPm = ClockNoiseAndLfo();
        foreach (var channel in channels)
        {
            channel.Clock(envelopeCounter, lfoRawPm);
        }
    }

    private void Output(ref int output, int rightShift, int clipMaximum)
    {
        var mask = AllChannels & activeChannels;
        if (RhythmEnabled)
        {
            var op13Phase = operators[13].Phase;
            var op17Phase = operators[17].Phase;
            var phaseSelect = (Bit(op13Phase, 2) ^ Bit(op13Phase, 7)) | Bit(op13Phase, 3) |
                (Bit(op17Phase, 5) ^ Bit(op17Phase, 3));
            for (var index = 0; index < Channels; index++)
            {
                if (Bit(mask, index) == 0)
                {
                    continue;
                }

                switch (index)
                {
                    case 6: channels[index].OutputRhythmChannel6(ref output, rightShift); break;
                    case 7: channels[index].OutputRhythmChannel7(phaseSelect, ref output, rightShift, clipMaximum); break;
                    case 8: channels[index].OutputRhythmChannel8(phaseSelect, ref output, rightShift, clipMaximum); break;
                    default: channels[index].OutputTwoOperator(ref output, rightShift, clipMaximum); break;
                }
            }
        }
        else
        {
            for (var index = 0; index < Channels; index++)
            {
                if (Bit(mask, index) != 0)
                {
                    channels[index].OutputTwoOperator(ref output, rightShift, clipMaximum);
                }
            }
        }
    }

    /// <summary>opl_clock_noise_and_lfo: steps the rhythm noise and both LFOs, returning the raw PM value.</summary>
    private int ClockNoiseAndLfo()
    {
        noiseLfsr <<= 1;
        noiseLfsr |= Bit(noiseLfsr, 23) ^ Bit(noiseLfsr, 9) ^ Bit(noiseLfsr, 8) ^ Bit(noiseLfsr, 1);

        uint amCounter = lfoAmCounter++;
        if (amCounter >= (210 * 64) - 1)
        {
            lfoAmCounter = 0;
        }

        var shift = 9 - (2 * (int)Bit(registers[0xBD], 7));
        lfoAm = (byte)((amCounter < 105 * 64 ? amCounter : (210 * 64) + 63 - amCounter) >> shift);

        uint pmCounter = lfoPmCounter++;
        return PmScale[Bits(pmCounter, 10, 3)] >> (int)(Bit(registers[0xBD], 6) ^ 1);
    }

    private static readonly int[] PmScale = [8, 4, 0, -4, -8, -4, 0, 4];

    private static readonly ushort[] SinTable =
    [
        0x859, 0x6c3, 0x607, 0x58b, 0x52e, 0x4e4, 0x4a6, 0x471, 0x443, 0x41a, 0x3f5, 0x3d3, 0x3b5, 0x398, 0x37e, 0x365,
        0x34e, 0x339, 0x324, 0x311, 0x2ff, 0x2ed, 0x2dc, 0x2cd, 0x2bd, 0x2af, 0x2a0, 0x293, 0x286, 0x279, 0x26d, 0x261,
        0x256, 0x24b, 0x240, 0x236, 0x22c, 0x222, 0x218, 0x20f, 0x206, 0x1fd, 0x1f5, 0x1ec, 0x1e4, 0x1dc, 0x1d4, 0x1cd,
        0x1c5, 0x1be, 0x1b7, 0x1b0, 0x1a9, 0x1a2, 0x19b, 0x195, 0x18f, 0x188, 0x182, 0x17c, 0x177, 0x171, 0x16b, 0x166,
        0x160, 0x15b, 0x155, 0x150, 0x14b, 0x146, 0x141, 0x13c, 0x137, 0x133, 0x12e, 0x129, 0x125, 0x121, 0x11c, 0x118,
        0x114, 0x10f, 0x10b, 0x107, 0x103, 0x0ff, 0x0fb, 0x0f8, 0x0f4, 0x0f0, 0x0ec, 0x0e9, 0x0e5, 0x0e2, 0x0de, 0x0db,
        0x0d7, 0x0d4, 0x0d1, 0x0cd, 0x0ca, 0x0c7, 0x0c4, 0x0c1, 0x0be, 0x0bb, 0x0b8, 0x0b5, 0x0b2, 0x0af, 0x0ac, 0x0a9,
        0x0a7, 0x0a4, 0x0a1, 0x09f, 0x09c, 0x099, 0x097, 0x094, 0x092, 0x08f, 0x08d, 0x08a, 0x088, 0x086, 0x083, 0x081,
        0x07f, 0x07d, 0x07a, 0x078, 0x076, 0x074, 0x072, 0x070, 0x06e, 0x06c, 0x06a, 0x068, 0x066, 0x064, 0x062, 0x060,
        0x05e, 0x05c, 0x05b, 0x059, 0x057, 0x055, 0x053, 0x052, 0x050, 0x04e, 0x04d, 0x04b, 0x04a, 0x048, 0x046, 0x045,
        0x043, 0x042, 0x040, 0x03f, 0x03e, 0x03c, 0x03b, 0x039, 0x038, 0x037, 0x035, 0x034, 0x033, 0x031, 0x030, 0x02f,
        0x02e, 0x02d, 0x02b, 0x02a, 0x029, 0x028, 0x027, 0x026, 0x025, 0x024, 0x023, 0x022, 0x021, 0x020, 0x01f, 0x01e,
        0x01d, 0x01c, 0x01b, 0x01a, 0x019, 0x018, 0x017, 0x017, 0x016, 0x015, 0x014, 0x014, 0x013, 0x012, 0x011, 0x011,
        0x010, 0x00f, 0x00f, 0x00e, 0x00d, 0x00d, 0x00c, 0x00c, 0x00b, 0x00a, 0x00a, 0x009, 0x009, 0x008, 0x008, 0x007,
        0x007, 0x007, 0x006, 0x006, 0x005, 0x005, 0x005, 0x004, 0x004, 0x004, 0x003, 0x003, 0x003, 0x002, 0x002, 0x002,
        0x002, 0x001, 0x001, 0x001, 0x001, 0x001, 0x001, 0x001, 0x000, 0x000, 0x000, 0x000, 0x000, 0x000, 0x000, 0x000,
    ];

    private static readonly uint[] PowerTable = BuildPowerTable(
    [
        0x3fa, 0x3f5, 0x3ef, 0x3ea, 0x3e4, 0x3df, 0x3da, 0x3d4, 0x3cf, 0x3c9, 0x3c4, 0x3bf, 0x3b9, 0x3b4, 0x3ae, 0x3a9,
        0x3a4, 0x39f, 0x399, 0x394, 0x38f, 0x38a, 0x384, 0x37f, 0x37a, 0x375, 0x370, 0x36a, 0x365, 0x360, 0x35b, 0x356,
        0x351, 0x34c, 0x347, 0x342, 0x33d, 0x338, 0x333, 0x32e, 0x329, 0x324, 0x31f, 0x31a, 0x315, 0x310, 0x30b, 0x306,
        0x302, 0x2fd, 0x2f8, 0x2f3, 0x2ee, 0x2e9, 0x2e5, 0x2e0, 0x2db, 0x2d6, 0x2d2, 0x2cd, 0x2c8, 0x2c4, 0x2bf, 0x2ba,
        0x2b5, 0x2b1, 0x2ac, 0x2a8, 0x2a3, 0x29e, 0x29a, 0x295, 0x291, 0x28c, 0x288, 0x283, 0x27f, 0x27a, 0x276, 0x271,
        0x26d, 0x268, 0x264, 0x25f, 0x25b, 0x257, 0x252, 0x24e, 0x249, 0x245, 0x241, 0x23c, 0x238, 0x234, 0x230, 0x22b,
        0x227, 0x223, 0x21e, 0x21a, 0x216, 0x212, 0x20e, 0x209, 0x205, 0x201, 0x1fd, 0x1f9, 0x1f5, 0x1f0, 0x1ec, 0x1e8,
        0x1e4, 0x1e0, 0x1dc, 0x1d8, 0x1d4, 0x1d0, 0x1cc, 0x1c8, 0x1c4, 0x1c0, 0x1bc, 0x1b8, 0x1b4, 0x1b0, 0x1ac, 0x1a8,
        0x1a4, 0x1a0, 0x19c, 0x199, 0x195, 0x191, 0x18d, 0x189, 0x185, 0x181, 0x17e, 0x17a, 0x176, 0x172, 0x16f, 0x16b,
        0x167, 0x163, 0x160, 0x15c, 0x158, 0x154, 0x151, 0x14d, 0x149, 0x146, 0x142, 0x13e, 0x13b, 0x137, 0x134, 0x130,
        0x12c, 0x129, 0x125, 0x122, 0x11e, 0x11b, 0x117, 0x114, 0x110, 0x10c, 0x109, 0x106, 0x102, 0x0ff, 0x0fb, 0x0f8,
        0x0f4, 0x0f1, 0x0ed, 0x0ea, 0x0e7, 0x0e3, 0x0e0, 0x0dc, 0x0d9, 0x0d6, 0x0d2, 0x0cf, 0x0cc, 0x0c8, 0x0c5, 0x0c2,
        0x0be, 0x0bb, 0x0b8, 0x0b5, 0x0b1, 0x0ae, 0x0ab, 0x0a8, 0x0a4, 0x0a1, 0x09e, 0x09b, 0x098, 0x094, 0x091, 0x08e,
        0x08b, 0x088, 0x085, 0x082, 0x07e, 0x07b, 0x078, 0x075, 0x072, 0x06f, 0x06c, 0x069, 0x066, 0x063, 0x060, 0x05d,
        0x05a, 0x057, 0x054, 0x051, 0x04e, 0x04b, 0x048, 0x045, 0x042, 0x03f, 0x03c, 0x039, 0x036, 0x033, 0x030, 0x02d,
        0x02a, 0x028, 0x025, 0x022, 0x01f, 0x01c, 0x019, 0x016, 0x014, 0x011, 0x00e, 0x00b, 0x008, 0x006, 0x003, 0x000,
    ]);

    private static uint[] BuildPowerTable(int[] values) =>
        values.Select(value => (uint)((value | 0x400) << 2)).ToArray();

    private static readonly uint[] IncrementTable =
    [
        0x00000000, 0x00000000, 0x10101010, 0x10101010,
        0x10101010, 0x10101010, 0x11101110, 0x11101110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x11111111, 0x21112111, 0x21212121, 0x22212221,
        0x22222222, 0x42224222, 0x42424242, 0x44424442,
        0x44444444, 0x84448444, 0x84848484, 0x88848884,
        0x88888888, 0x88888888, 0x88888888, 0x88888888,
    ];

    private static readonly byte[] KeyScaleTable = [0, 24, 32, 37, 40, 43, 45, 47, 48, 50, 51, 52, 53, 54, 55, 56];

    internal static uint AttenuationIncrement(uint rate, uint index) =>
        Bits(IncrementTable[rate], 4 * (int)index, 4);

    internal static uint KeyScaleAttenuation(uint block, uint fnumTopBits) =>
        (uint)Math.Max(0, KeyScaleTable[fnumTopBits] - (8 * (int)(block ^ 7)));

    private enum EnvelopeState
    {
        Attack = 1,
        Decay = 2,
        Sustain = 3,
        Release = 4,
    }

    /// <summary>fm_operator, specialised for OPL2.</summary>
    private sealed class Operator(Ym3812 chip, int offset)
    {
        private const uint EnvelopeMaximum = 0x3FF;
        private const uint EnvelopeQuiet = 0x380;
        private const uint AttackFull = 62;

        private readonly uint[] envelopeRates = new uint[5];
        private uint phase;
        private uint envelopeAttenuation = EnvelopeMaximum;
        private EnvelopeState envelopeState = EnvelopeState.Release;
        private uint keyState;
        private uint keyOnLive;

        private ushort[] waveform = chip.Waveform(0);
        private uint phaseStep;
        private bool dynamicPhaseStep;
        private uint totalLevel;
        private uint blockFrequency;
        private uint multiple;
        private uint sustainLevel;

        public int ChannelOffset { get; set; }

        public uint Phase => phase >> 10;

        public bool Prepare()
        {
            CacheOperatorData();
            ClockKeyState(keyOnLive != 0 ? 1u : 0u);
            keyOnLive &= ~(1u << KeyOnCsm);
            return envelopeState != EnvelopeState.Release || envelopeAttenuation < EnvelopeQuiet;
        }

        public void Clock(uint envelopeCounter, int lfoRawPm)
        {
            if (Bits(envelopeCounter, 0, 2) == 0)
            {
                ClockEnvelope(envelopeCounter >> 2);
            }

            var step = dynamicPhaseStep ? ComputePhaseStep(lfoRawPm) : phaseStep;
            phase += step;
        }

        public int ComputeVolume(uint phaseValue, uint amOffset)
        {
            if (envelopeAttenuation > EnvelopeQuiet)
            {
                return 0;
            }

            uint sinAttenuation = waveform[phaseValue & (WaveformLength - 1)];
            var envelope = EnvelopeAttenuation(amOffset) << 2;
            var result = (int)AttenuationToVolume((sinAttenuation & 0x7FFF) + envelope);
            return Bit(sinAttenuation, 15) != 0 ? -result : result;
        }

        public void KeyOnOff(uint on, int type) =>
            keyOnLive = (keyOnLive & ~(1u << type)) | (Bit(on, 0) << type);

        private void CacheOperatorData()
        {
            var channel = ChannelOffset;
            var waveformEnabled = Bit(chip.Register(0x01), 5) != 0;
            waveform = chip.Waveform(waveformEnabled ? (int)Bits(chip.Register(0xE0 + offset), 0, 2) : 0);
            blockFrequency = (Bits(chip.Register(0xB0 + channel), 0, 5) << 8) | chip.Register(0xA0 + channel);
            var noteSelect = Bit(chip.Register(0x08), 6);
            var keyCode = (Bits(blockFrequency, 10, 3) << 1) | Bit(blockFrequency, 9 - (int)noteSelect);

            var rawMultiple = Bits(chip.Register(0x20 + offset), 0, 4);
            multiple = ((rawMultiple & 0x0E) | Bit(0xC2AA, (int)rawMultiple)) * 2;
            if (multiple == 0)
            {
                multiple = 1;
            }

            dynamicPhaseStep = Bit(chip.Register(0x20 + offset), 6) != 0;
            phaseStep = ComputePhaseStep(0);

            totalLevel = Bits(chip.Register(0x40 + offset), 0, 6) << 3;
            var rawKsl = Bits(chip.Register(0x40 + offset), 6, 2);
            var ksl = Bit(rawKsl, 1) | (Bit(rawKsl, 0) << 1);
            if (ksl != 0)
            {
                totalLevel += KeyScaleAttenuation(Bits(blockFrequency, 10, 3), Bits(blockFrequency, 6, 4)) << (int)ksl;
            }

            sustainLevel = Bits(chip.Register(0x80 + offset), 4, 4);
            sustainLevel |= (sustainLevel + 1) & 0x10;
            sustainLevel <<= 5;

            var ksr = keyCode >> (int)(2 * (Bit(chip.Register(0x20 + offset), 4) ^ 1));
            var attack = Bits(chip.Register(0x60 + offset), 4, 4);
            var decay = Bits(chip.Register(0x60 + offset), 0, 4);
            var release = Bits(chip.Register(0x80 + offset), 0, 4);
            var sustained = Bit(chip.Register(0x20 + offset), 5) != 0;
            envelopeRates[(int)EnvelopeState.Attack] = EffectiveRate(attack * 4, ksr);
            envelopeRates[(int)EnvelopeState.Decay] = EffectiveRate(decay * 4, ksr);
            envelopeRates[(int)EnvelopeState.Sustain] = sustained ? 0 : EffectiveRate(release * 4, ksr);
            envelopeRates[(int)EnvelopeState.Release] = EffectiveRate(release * 4, ksr);
        }

        /// <summary>opl_compute_phase_step.</summary>
        private uint ComputePhaseStep(int lfoRawPm)
        {
            var pm = Bit(chip.Register(0x20 + offset), 6) != 0 ? lfoRawPm : 0;
            var fnum = (int)(Bits(blockFrequency, 0, 10) << 2);
            fnum += (pm * (int)Bits(blockFrequency, 7, 3)) >> 1;
            fnum &= 0xFFF;
            var block = (int)Bits(blockFrequency, 10, 3);
            var step = ((uint)fnum << block) >> 2;
            return (step * multiple) >> 1;
        }

        private static uint EffectiveRate(uint rawRate, uint ksr) =>
            rawRate == 0 ? 0 : Math.Min(rawRate + ksr, 63);

        private void ClockKeyState(uint state)
        {
            if ((state ^ keyState) == 0)
            {
                return;
            }

            keyState = state;
            if (state != 0)
            {
                StartAttack();
            }
            else if (envelopeState < EnvelopeState.Release)
            {
                envelopeState = EnvelopeState.Release;
            }
        }

        private void StartAttack()
        {
            if (envelopeState == EnvelopeState.Attack)
            {
                return;
            }

            envelopeState = EnvelopeState.Attack;
            phase = 0;
            if (envelopeRates[(int)EnvelopeState.Attack] >= AttackFull)
            {
                envelopeAttenuation = 0;
            }
        }

        private void ClockEnvelope(uint counter)
        {
            if (envelopeState == EnvelopeState.Attack && envelopeAttenuation == 0)
            {
                envelopeState = EnvelopeState.Decay;
            }

            if (envelopeState == EnvelopeState.Decay && envelopeAttenuation >= sustainLevel)
            {
                envelopeState = EnvelopeState.Sustain;
            }

            var rate = envelopeRates[(int)envelopeState];
            var rateShift = (int)(rate >> 2);
            counter <<= rateShift;
            if (Bits(counter, 0, 11) != 0)
            {
                return;
            }

            var relevantBits = Bits(counter, rateShift <= 11 ? 11 : rateShift, 3);
            var increment = AttenuationIncrement(rate, relevantBits);
            if (envelopeState == EnvelopeState.Attack)
            {
                if (rate < AttackFull)
                {
                    // uint16_t promotes to int in C++, so the complement is a negative int and the shift is arithmetic.
                    var attenuation = (int)envelopeAttenuation;
                    attenuation += (~attenuation * (int)increment) >> 4;
                    envelopeAttenuation = (ushort)attenuation;
                }
            }
            else
            {
                envelopeAttenuation += increment;
                if (envelopeAttenuation >= 0x400)
                {
                    envelopeAttenuation = 0x3FF;
                }
            }
        }

        private uint EnvelopeAttenuation(uint amOffset)
        {
            var result = envelopeAttenuation;
            if (Bit(chip.Register(0x20 + offset), 7) != 0)
            {
                result += amOffset;
            }

            result += totalLevel;
            return Math.Min(result, EnvelopeMaximum);
        }
    }

    /// <summary>fm_channel, specialised for OPL2 (one output, modulator delay).</summary>
    private sealed class Channel
    {
        private readonly Ym3812 chip;
        private readonly int offset;
        private readonly Operator first;
        private readonly Operator second;
        private readonly short[] feedback = new short[2];
        private short feedbackIn;

        public Channel(Ym3812 chip, int offset, Operator first, Operator second)
        {
            this.chip = chip;
            this.offset = offset;
            this.first = first;
            this.second = second;
            first.ChannelOffset = offset;
            second.ChannelOffset = offset;
        }

        private uint Feedback => Bits(chip.Register(0xC0 + offset), 1, 3);

        private bool Additive => Bit(chip.Register(0xC0 + offset), 0) != 0;

        public void KeyOnOff(uint states, int type)
        {
            first.KeyOnOff(Bit(states, 0), type);
            second.KeyOnOff(Bit(states, 1), type);
        }

        public bool Prepare()
        {
            var firstActive = first.Prepare();
            var secondActive = second.Prepare();
            return firstActive || secondActive;
        }

        public void Clock(uint envelopeCounter, int lfoRawPm)
        {
            feedback[0] = feedback[1];
            feedback[1] = feedbackIn;
            first.Clock(envelopeCounter, lfoRawPm);
            second.Clock(envelopeCounter, lfoRawPm);
        }

        public void OutputTwoOperator(ref int output, int rightShift, int clipMaximum)
        {
            var am = chip.LfoAm;
            var modulation = FeedbackModulation();
            feedbackIn = (short)first.ComputeVolume(Add(first.Phase, modulation), am);
            int result;
            if (!Additive)
            {
                // OPL2 modulates the carrier with the modulator's previous sample (MODULATOR_DELAY).
                modulation = feedback[1] >> 1;
                result = second.ComputeVolume(Add(second.Phase, modulation), am) >> rightShift;
            }
            else
            {
                result = feedback[1] >> rightShift;
                result += second.ComputeVolume(second.Phase, am) >> rightShift;
                result = Clamp(result, -clipMaximum - 1, clipMaximum);
            }

            output += result;
        }

        public void OutputRhythmChannel6(ref int output, int rightShift)
        {
            var am = chip.LfoAm;
            var modulation = FeedbackModulation();
            var first1 = feedbackIn = (short)first.ComputeVolume(Add(first.Phase, modulation), am);
            modulation = Additive ? 0 : first1 >> 1;
            var result = second.ComputeVolume(Add(second.Phase, modulation), am) >> rightShift;
            output += result * 2;
        }

        public void OutputRhythmChannel7(uint phaseSelect, ref int output, int rightShift, int clipMaximum)
        {
            var am = chip.LfoAm;
            var noise = Bit(chip.NoiseState, 0);
            var phase = (phaseSelect << 9) | (0xD0u >> (int)(2 * (noise ^ phaseSelect)));
            var result = first.ComputeVolume(phase, am) >> rightShift;
            var op13Phase = first.Phase;
            phase = (0x100u << (int)Bit(op13Phase, 8)) ^ (noise << 8);
            result += second.ComputeVolume(phase, am) >> rightShift;
            result = Clamp(result, -clipMaximum - 1, clipMaximum);
            output += result * 2;
        }

        public void OutputRhythmChannel8(uint phaseSelect, ref int output, int rightShift, int clipMaximum)
        {
            var am = chip.LfoAm;
            var result = first.ComputeVolume(first.Phase, am) >> rightShift;
            var phase = 0x100u | (phaseSelect << 9);
            result += second.ComputeVolume(phase, am) >> rightShift;
            result = Clamp(result, -clipMaximum - 1, clipMaximum);
            output += result * 2;
        }

        private int FeedbackModulation()
        {
            var level = Feedback;
            return level == 0 ? 0 : (feedback[0] + feedback[1]) >> (10 - (int)level);
        }

        private static uint Add(uint phase, int modulation) => unchecked(phase + (uint)modulation);
    }
}
