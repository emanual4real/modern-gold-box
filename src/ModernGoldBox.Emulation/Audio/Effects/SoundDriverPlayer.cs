using ModernGoldBox.Emulation.Audio.Speaker;
using ModernGoldBox.Emulation.Audio.Tandy;

namespace ModernGoldBox.Emulation.Audio.Effects;

/// <summary>
/// The sound-effect half of sounddrv.asm: a bank of four voices that run note scripts at 237 ticks a second and
/// drive the PC speaker (bank A) or the Tandy sound chip (bank B).
/// </summary>
/// <remarks>
/// Voice fields are byte offsets into a voice, as the scripts name them (sounddrv.asm:17-56): ticks 0, script 2,
/// pitch 4, slide 6, divisor 8, level 10, levelStep 12, tempo 14, release 16, transpose 18, gateTicks 20, envelope
/// 22, envIndex 24, envTicks 26, wave 28, phase 30, phaseStep 32, depth 34, waveLength 36, then 10 reserved bytes.
/// </remarks>
public sealed class SoundDriverPlayer
{
    public const int DriverTicksPerSecond = 237;

    private const int VoiceCount = 4;
    private const int VoiceSize = 48;

    // sounddrv.asm:104-127 and 134-157: each bank reserves 384 bytes, room for eight voices, though only the first
    // four run. Scripts keep loop counters in the spare four, as fields past the end of a voice (field C0h is the
    // same field of the voice four slots on).
    private const int BankSize = 384;

    private const int Ticks = 0;
    private const int Script = 2;
    private const int Pitch = 4;
    private const int Slide = 6;
    private const int Divisor = 8;
    private const int Level = 10;
    private const int LevelStep = 12;
    private const int Tempo = 14;
    private const int Transpose = 18;
    private const int GateTicks = 20;
    private const int Envelope = 22;
    private const int EnvIndex = 24;
    private const int EnvTicks = 26;
    private const int Wave = 28;
    private const int Phase = 30;
    private const int PhaseStep = 32;
    private const int Depth = 34;
    private const int WaveLength = 36;

    // sounddrv.asm:786-801 opClearVoice: the fields it zeroes. Ticks, script, tempo and gateTicks are kept.
    private static readonly int[] ClearedFields =
    [
        Pitch, Slide, Divisor, Level, LevelStep, 16, Transpose, Envelope, EnvIndex, EnvTicks, Wave, Phase,
        PhaseStep, Depth, WaveLength,
    ];

    private readonly SoundDriverImage image;
    private readonly byte[] bank = new byte[BankSize];
    private readonly ushort[] frequencyTable = new ushort[12];
    private readonly SoundMode mode;
    private readonly PcSpeakerDevice? speaker;
    private readonly TandySoundDevice? tandy;
    private readonly int sampleRate;
    private int tickRemainder;
    private int currentSound;
    private int returnAddress;
    private byte outputOn = 1;

    public SoundDriverPlayer(
        SoundDriverImage image,
        SoundMode mode,
        int sampleRate = 44_100)
    {
        this.image =
            image ?? throw new ArgumentNullException(nameof(image));
        if (mode is not
            (SoundMode.PcSpeaker or SoundMode.Tandy))
        {
            throw new ArgumentOutOfRangeException(
                nameof(mode),
                mode,
                "Native sound playback requires PC speaker or Tandy mode.");
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            sampleRate);
        this.mode = mode;
        this.sampleRate = sampleRate;
        if (mode == SoundMode.PcSpeaker)
        {
            // sounddrv.asm:414-417: InstallSoundTimer puts PIT channel 2 in
            // square-wave mode, low byte then high byte.
            speaker = new PcSpeakerDevice(sampleRate);
            speaker.Out(PcSpeakerDevice.ControlPort, 0xB6);
        }
        else
        {
            tandy = new TandySoundDevice(sampleRate);
        }
        var tableOffset = mode == SoundMode.PcSpeaker
            ? image.SpeakerFrequencyTableOffset
            : image.TandyFrequencyTableOffset;
        for (var index = 0; index < frequencyTable.Length;
             index++)
        {
            frequencyTable[index] =
                image.ReadWord(tableOffset + index * 2);
        }
    }

    public bool Active
    {
        get
        {
            for (var voice = 0; voice < VoiceCount; voice++)
            {
                if (Get(voice * VoiceSize, Ticks) != 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public int SampleRate => sampleRate;

    public void Silence()
    {
        // PORT DEFECT: sounddrv.pas:52-56 silences with ProgramTandyVoices(0)
        // and ProgramSpeakerVoices(0), which load sound 0's idle scripts and
        // set soundId to 0 (sounddrv.asm:905-939); the voices then stop
        // stepping. Here every voice is cleared instead, which sounds the
        // same.
        Array.Clear(bank);
        currentSound = 0;
        returnAddress = 0;
        tickRemainder = 0;
        // PORT DEFECT: sounddrv.asm:539-543, 577-581, 587-589 and 640-649
        // clear the speaker gate and attenuate the Tandy channels on the
        // next timer tick after soundId becomes 0; here it happens at once.
        SetSpeakerGate(0);
        SilenceTandy();
    }

    public void SetOutputEnabled(bool enabled) =>
        outputOn = enabled ? (byte)1 : (byte)0;

    // sounddrv.asm:905-939 ProgramSpeakerVoices and 949-983
    // ProgramTandyVoices: each voice with a script for the sound is cleared
    // and starts it on the next tick; the other voices carry on.
    public void Program(int sound)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            sound);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            sound,
            image.SoundCount);
        if (sound == 0)
        {
            Silence();
            return;
        }
        currentSound = sound;
        for (var voiceIndex = 0;
             voiceIndex < VoiceCount;
             voiceIndex++)
        {
            var script = image.GetScriptAddress(
                mode,
                sound,
                voiceIndex);
            if (script == 0)
            {
                continue;
            }
            var voice = voiceIndex * VoiceSize;
            Array.Clear(bank, voice, VoiceSize);
            Set(voice, Script, unchecked((ushort)script));
            Set(voice, Ticks, 1);
        }
    }

    public byte[] RenderSeconds(
        double maximumSeconds,
        int minimumTickCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            maximumSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(
            minimumTickCount);
        var maximumSamples = checked((int)(
            sampleRate * maximumSeconds));
        var samples = new byte[maximumSamples * 2];
        var samplesWritten = RenderSamples(
            samples,
            minimumTickCount);
        if (samplesWritten == samples.Length)
        {
            return samples;
        }
        return samples[..samplesWritten];
    }

    public int RenderSamples(
        Span<byte> pcm16Bytes,
        int minimumTickCount = 0)
    {
        if ((pcm16Bytes.Length & 1) != 0)
        {
            throw new ArgumentException(
                "PCM sample buffers must contain complete 16-bit samples.",
                nameof(pcm16Bytes));
        }
        var sampleCount = pcm16Bytes.Length / 2;
        var ticks = 0;
        var byteIndex = 0;
        for (var sample = 0; sample < sampleCount;
             sample++)
        {
            tickRemainder += DriverTicksPerSecond;
            while (tickRemainder >= sampleRate)
            {
                tickRemainder -= sampleRate;
                StepTick();
                ticks++;
            }
            var value = CurrentSample();
            pcm16Bytes[byteIndex++] = (byte)value;
            pcm16Bytes[byteIndex] = (byte)(value >> 8);
            byteIndex++;
            if (!Active &&
                ticks >= minimumTickCount)
            {
                break;
            }
        }
        return byteIndex;
    }

    // The bank's device sounds whatever the last tick programmed.
    private short CurrentSample() =>
        speaker is not null
            ? speaker.Generate()
            : tandy!.Generate();

    // sounddrv.asm:506-512: the timer handler runs bank A then bank B. Only
    // the bank this player's mode loads is modelled; the other bank's voices
    // are idle, so its device stays silent (sounddrv.pas:66-70).
    private void StepTick()
    {
        if (speaker is not null)
        {
            UpdateSpeaker();
            return;
        }
        UpdateTandy();
    }

    // sounddrv.asm:536-582 updateSpeaker: step each sounding voice, give the
    // speaker to the first one still sounding after its own step, and send
    // its divisor to PIT channel 2 and its level's low bits to port 61h.
    private void UpdateSpeaker()
    {
        if (currentSound == 0)
        {
            SetSpeakerGate(0);
            return;
        }
        var speakerVoice = -1;
        for (var voiceIndex = 0;
             voiceIndex < VoiceCount;
             voiceIndex++)
        {
            var voice = voiceIndex * VoiceSize;
            if (Get(voice, Ticks) == 0)
            {
                continue;
            }
            StepVoice(voice);
            if (speakerVoice < 0 &&
                Get(voice, Level) != 0 &&
                Get(voice, Ticks) != 0)
            {
                speakerVoice = voice;
            }
        }
        if (outputOn == 0 || speakerVoice < 0)
        {
            SetSpeakerGate(0);
            return;
        }
        var divisor = Get(speakerVoice, Divisor);
        speaker!.Out(PcSpeakerDevice.CounterPort, (byte)divisor);
        speaker.Out(PcSpeakerDevice.CounterPort, (byte)(divisor >> 8));
        SetSpeakerGate(Get(speakerVoice, Level) & 3);
    }

    // sounddrv.asm:577-581 setSpeakerGate: keep port 61h's other bits.
    private void SetSpeakerGate(int bits)
    {
        if (speaker is null)
        {
            return;
        }
        var value = speaker.In(PcSpeakerDevice.SpeakerPort);
        speaker.Out(
            PcSpeakerDevice.SpeakerPort,
            (byte)((value & 0xFC) | bits));
    }

    // sounddrv.asm:584-638 updateTandy: step each sounding voice, then send
    // every voice to its chip channel: the divisor's bits 6-15 as the
    // ten-bit count (the noise channel takes only its low bits) and the top
    // four bits of the level, inverted, as the attenuation.
    private void UpdateTandy()
    {
        if (currentSound == 0)
        {
            SilenceTandy();
            return;
        }
        for (var voiceIndex = 0;
             voiceIndex < VoiceCount;
             voiceIndex++)
        {
            var voice = voiceIndex * VoiceSize;
            if (Get(voice, Ticks) != 0)
            {
                StepVoice(voice);
            }
        }
        if (outputOn == 0)
        {
            SilenceTandy();
            return;
        }
        var channel = 0x80;
        for (var voiceIndex = 0;
             voiceIndex < VoiceCount;
             voiceIndex++)
        {
            var voice = voiceIndex * VoiceSize;
            var divisor = Get(voice, Divisor) >> 2;
            tandy!.Out(
                TandySoundDevice.Port,
                (byte)(((divisor & 0xFF) >> 4) ^ channel));
            if (channel != 0xE0)
            {
                tandy.Out(TandySoundDevice.Port, (byte)(divisor >> 8));
            }
            var attenuation =
                (ushort)(0xFFFF - Get(voice, Level)) >> 12;
            tandy.Out(
                TandySoundDevice.Port,
                (byte)((attenuation ^ channel) + 0x10));
            channel += 0x20;
        }
    }

    // sounddrv.asm:640-649 silenceTandy: every channel to full attenuation.
    private void SilenceTandy()
    {
        if (tandy is null)
        {
            return;
        }
        foreach (var latch in (byte[])[0x9F, 0xBF, 0xDF, 0xFF])
        {
            tandy.Out(TandySoundDevice.Port, latch);
        }
    }

    // sounddrv.asm:655-728 stepVoice.
    private void StepVoice(int voice)
    {
        Add(voice, Level, Get(voice, LevelStep));
        Add(voice, Pitch, Get(voice, Slide));

        // Vibrato: step the phase through the wave and scale the wave's
        // sample by the depth; the high word of the product is the offset
        // added to the pitch. A phase that steps to exactly zero is not
        // stored and adds nothing.
        var offset = 0;
        var phase = unchecked((ushort)(Get(voice, Phase) + Get(voice, PhaseStep)));
        if (phase != 0)
        {
            if (phase >= Get(voice, WaveLength))
            {
                phase = unchecked((ushort)(phase - Get(voice, WaveLength)));
            }
            Set(voice, Phase, phase);
            var sample = unchecked((sbyte)ReadImageByte(
                unchecked((ushort)(((short)phase >> 4) + Get(voice, Wave)))));
            offset = (sample * 256 * (short)Get(voice, Depth)) >> 16;
        }
        Set(voice, Divisor, unchecked((ushort)(offset + Get(voice, Pitch))));

        // When the note's gate runs out, the envelope jumps to its release
        // entries.
        if (Get(voice, GateTicks) != 0 &&
            Add(voice, GateTicks, -1) == 0)
        {
            Set(voice, EnvIndex, 16);
            Set(voice, EnvTicks, 1);
        }
        if (Add(voice, Ticks, -1) == 0)
        {
            RunScript(voice);
        }
        StepEnvelope(voice);
    }

    // sounddrv.asm:700-723: an entry with a count of -1 sets the level
    // outright, and a level of zero also stops the ramp; the next entry
    // follows at once. Any other entry ramps the level by its value for its
    // count of ticks.
    private void StepEnvelope(int voice)
    {
        if (Get(voice, EnvTicks) == 0 ||
            Add(voice, EnvTicks, -1) != 0)
        {
            return;
        }
        while (true)
        {
            var address = Get(voice, Envelope) + Get(voice, EnvIndex);
            var value = image.ReadLinkedWord(unchecked((ushort)address));
            var count = image.ReadLinkedWord(unchecked((ushort)(address + 2)));
            Add(voice, EnvIndex, 4);
            if (count == ushort.MaxValue)
            {
                Set(voice, Level, value);
                if (value == 0)
                {
                    Set(voice, LevelStep, 0);
                }
                continue;
            }
            Set(voice, LevelStep, value);
            Set(voice, EnvTicks, count);
            return;
        }
    }

    // sounddrv.asm:730-826 runScript: run the voice's script up to its next
    // wait: a chord of notes, or an opSetField that sets the ticks.
    private void RunScript(int originalVoice)
    {
        var cursor = Get(originalVoice, Script);
        if (cursor == 0)
        {
            return;
        }
        var current = originalVoice;
        while (true)
        {
            var opcode = ReadByte(ref cursor);
            if (opcode < 0xFA)
            {
                PlayNote(current, opcode, ref cursor);
                Suspend(originalVoice, cursor);
                return;
            }
            switch (opcode)
            {
                case 0xFA:
                    ClearVoice(current);
                    break;
                case 0xFB:
                    cursor = unchecked((ushort)returnAddress);
                    break;
                case 0xFC:
                    returnAddress = cursor + 2;
                    cursor = image.ReadLinkedWord(cursor);
                    break;
                case 0xFD:
                    current = image.ReadLinkedWord(cursor);
                    cursor += 2;
                    ClearVoice(current);
                    break;
                case 0xFE:
                    var field = ReadByte(ref cursor);
                    var target = image.ReadLinkedWord(cursor);
                    cursor += 2;
                    var count = Get(current, field);
                    if (count == 0 ||
                        Add(current, field, -1) != 0)
                    {
                        cursor = target;
                    }
                    break;
                case 0xFF:
                    field = ReadByte(ref cursor);
                    var value = image.ReadLinkedWord(cursor);
                    cursor += 2;
                    Set(current, field, value);
                    if (field == Ticks)
                    {
                        Suspend(originalVoice, cursor);
                        return;
                    }
                    break;
            }
        }
    }

    // sounddrv.asm:804-812 suspendScript: keep the script's place, or end it
    // when the voice was given no ticks.
    private void Suspend(int voice, ushort cursor) =>
        Set(voice, Script, Get(voice, Ticks) == 0 ? (ushort)0 : cursor);

    private void ClearVoice(int voice)
    {
        foreach (var field in ClearedFields)
        {
            Set(voice, field, 0);
        }
    }

    // sounddrv.asm:827-893 playNote: the note byte's top three bits pick the
    // voice in the bank. The next byte holds the semitone, 7Fh for a rest,
    // with bit 7 set on the last note of a chord; the byte after it is the
    // length, multiplied by the current voice's tempo when that is above
    // one. A note for any voice but the bank's first only sets the length.
    private void PlayNote(int current, byte opcode, ref ushort cursor)
    {
        var note = opcode;
        while (true)
        {
            var semitoneAndLast = ReadByte(ref cursor);
            var length = ReadByte(ref cursor);
            // Only the tempo's low byte counts (cmp al,1 and mul byte).
            var tempo = Get(current, Tempo) & 0xFF;
            var ticks = tempo > 1 ? (ushort)(tempo * length) : length;
            Set(current, Ticks, ticks);
            var semitone = semitoneAndLast & 0x7F;
            if (semitone != 0x7F && note >> 5 == 0)
            {
                const int destination = 0;
                Set(destination, Ticks, ticks);
                Set(destination, GateTicks, ticks);
                Set(destination, EnvIndex, 0);
                Set(destination, EnvTicks, 1);
                // The transpose is added to the semitone, not stored.
                var transposed = unchecked((ushort)(semitone + Get(destination, Transpose)));
                var octave = transposed / 12;
                var divisor = octave >= 16
                    ? (ushort)0
                    : (ushort)(frequencyTable[transposed % 12] >> octave);
                Set(destination, Pitch, divisor);
                Set(destination, Divisor, divisor);
            }
            if ((semitoneAndLast & 0x80) != 0)
            {
                return;
            }
            note = ReadByte(ref cursor);
        }
    }

    private byte ReadByte(ref ushort offset)
    {
        var value = ReadImageByte(offset);
        offset++;
        return value;
    }

    private byte ReadImageByte(ushort address) =>
        image.ReadLinkedByte(address);

    private ushort Get(int voice, int field)
    {
        var offset = BankOffset(voice, field);
        return (ushort)(bank[offset] | (bank[offset + 1] << 8));
    }

    private void Set(int voice, int field, ushort value)
    {
        var offset = BankOffset(voice, field);
        bank[offset] = (byte)value;
        bank[offset + 1] = (byte)(value >> 8);
    }

    private ushort Add(int voice, int field, int value)
    {
        var result = unchecked((ushort)(Get(voice, field) + value));
        Set(voice, field, result);
        return result;
    }

    // A voice is its byte offset in the bank; a field is a byte offset from
    // it, and may reach the spare voices after the four that run.
    private static int BankOffset(int voice, int field)
    {
        var offset = voice + field;
        if (offset < 0 || offset > BankSize - 2)
        {
            // Unimplemented: sounddrv.asm lets a script reach the frequency
            // table and code after the bank; no shipped script does.
            throw new InvalidDataException(
                $"Sound voice field 0x{field:X2} at voice offset 0x{voice:X3} is outside the voice bank.");
        }
        return offset;
    }
}
