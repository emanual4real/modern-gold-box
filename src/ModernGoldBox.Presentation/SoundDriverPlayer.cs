namespace ModernGoldBox.Presentation;

public sealed class SoundDriverPlayer
{
    public const int DriverTicksPerSecond = 237;

    private const int VoiceCount = 4;
    private const int VoiceSize = 48;
    private const int TicksField = 0;
    private const int ScriptField = 2;
    private const int FrequencyTableBase = 1_193_182;
    private readonly SoundDriverImage image;
    private readonly Voice[] voices =
        Enumerable.Range(0, VoiceCount)
            .Select(_ => new Voice())
            .ToArray();
    private readonly ushort[] frequencyTable =
        new ushort[12];
    private readonly SoundMode mode;
    private readonly bool preserveSpeakerIdleVoiceDefect;
    private int sampleRate;
    private double phase;
    private int tickRemainder;
    private int currentSound;
    private int returnAddress;
    private byte outputOn = 1;

    public SoundDriverPlayer(
        SoundDriverImage image,
        SoundMode mode,
        int sampleRate = 44_100,
        bool preserveSpeakerIdleVoiceDefect = false)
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
        this.preserveSpeakerIdleVoiceDefect =
            preserveSpeakerIdleVoiceDefect;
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

    public bool Active => voices.Any(
        voice => voice.Get(TicksField) != 0);

    public int SampleRate => sampleRate;

    public void Silence()
    {
        foreach (var voice in voices)
        {
            voice.Clear();
        }
        currentSound = 0;
        returnAddress = 0;
        phase = 0;
        tickRemainder = 0;
    }

    public void SetOutputEnabled(bool enabled) =>
        outputOn = enabled ? (byte)1 : (byte)0;

    public void Program(int sound)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            sound);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            sound,
            image.SoundCount);
        Silence();
        currentSound = sound;
        if (sound == 0)
        {
            return;
        }
        var idleSpeakerScript =
            image.GetScriptAddress(
                mode,
                0,
                0);
        for (var voiceIndex = 0;
             voiceIndex < voices.Length;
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
            if (mode == SoundMode.PcSpeaker &&
                !preserveSpeakerIdleVoiceDefect &&
                voiceIndex > 0 &&
                script == idleSpeakerScript)
            {
                // SOURCE DEFECT: the 0-length idle script in voices 1-3
                // clears voice 0's active duration immediately after voice 0
                // starts. Native output skips only that exact idle script.
                continue;
            }
            voices[voiceIndex].Set(
                ScriptField,
                unchecked((ushort)script));
            voices[voiceIndex].Set(TicksField, 1);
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

    private short CurrentSample()
    {
        if (outputOn == 0 || !Active)
        {
            phase = 0;
            return 0;
        }
        if (mode == SoundMode.Tandy)
        {
            return TandySample();
        }
        return SpeakerSample();
    }

    private short SpeakerSample()
    {
        var voice = voices.FirstOrDefault(
            candidate =>
                candidate.Get(10) != 0 &&
                candidate.Get(TicksField) != 0);
        if (voice is null)
        {
            phase = 0;
            return 0;
        }
        var divisor = voice.Get(8);
        if (divisor == 0 ||
            (voice.Get(10) & 3) == 0)
        {
            return 0;
        }
        var frequency =
            (double)FrequencyTableBase / divisor;
        phase += frequency * 2 / sampleRate;
        if (phase >= 1)
        {
            phase -= Math.Floor(phase);
        }
        return (short)(phase < 0.5 ? 10_000 : -10_000);
    }

    private short TandySample()
    {
        var mixed = 0.0;
        var activeVoices = 0;
        for (var voiceIndex = 0;
             voiceIndex < voices.Length;
             voiceIndex++)
        {
            var voice = voices[voiceIndex];
            var level = voice.Get(10);
            var divisor = voice.Get(8) >> 5;
            if (level == 0 ||
                divisor == 0 ||
                voice.Get(TicksField) == 0)
            {
                continue;
            }
            var frequency =
                3_579_545.0 / (32 * divisor);
            var voicePhase =
                phase + voiceIndex * 0.173;
            mixed += Math.Sin(
                    voicePhase * frequency *
                    2 * Math.PI / sampleRate) *
                (level / (double)ushort.MaxValue);
            activeVoices++;
        }
        phase++;
        if (activeVoices == 0)
        {
            phase = 0;
            return 0;
        }
        return (short)Math.Clamp(
            mixed / activeVoices * 12_000,
            short.MinValue,
            short.MaxValue);
    }

    private void StepTick()
    {
        if (currentSound == 0)
        {
            return;
        }
        for (var voiceIndex = 0;
             voiceIndex < voices.Length;
             voiceIndex++)
        {
            var voice = voices[voiceIndex];
            if (voice.Get(TicksField) != 0)
            {
                StepVoice(voiceIndex);
            }
        }
    }

    private void StepVoice(int voiceIndex)
    {
        var voice = voices[voiceIndex];
        voice.Add(10, voice.Get(12));
        voice.Add(4, voice.Get(6));
        ApplyVibrato(voice);
        if (voice.Get(20) != 0 &&
            voice.AddSigned(20, -1) == 0)
        {
            voice.Set(24, 16);
            voice.Set(26, 1);
        }
        if (voice.AddSigned(TicksField, -1) == 0)
        {
            RunScript(voiceIndex);
        }
        StepEnvelope(voice);
    }

    private void ApplyVibrato(Voice voice)
    {
        var phaseValue = voice.Get(30);
        var next = unchecked((ushort)(
            phaseValue + voice.Get(32)));
        var waveLength = voice.Get(36);
        if (next != 0 &&
            waveLength != 0 &&
            next >= waveLength)
        {
            next -= waveLength;
        }
        voice.Set(30, next);
        var divisor = voice.Get(4);
        if (next != 0)
        {
            var waveIndex =
                image.WaveTableOffset + (next >> 4);
            if (waveIndex >= 0 &&
                waveIndex < image.Data.Length)
            {
                var sample =
                    unchecked((sbyte)image.Data.Span[waveIndex]);
                var product = sample *
                    unchecked((short)voice.Get(34));
                divisor = unchecked((ushort)(
                    divisor + (product >> 8)));
            }
        }
        voice.Set(8, divisor);
    }

    private void StepEnvelope(Voice voice)
    {
        if (voice.Get(26) == 0 ||
            voice.AddSigned(26, -1) != 0)
        {
            return;
        }
        while (true)
        {
            var address = voice.Get(22) +
                voice.Get(24);
            var value = image.ReadWord(address);
            var count = image.ReadWord(address + 2);
            if (count == ushort.MaxValue)
            {
                voice.Set(10, value);
                if (value == 0)
                {
                    voice.Set(12, 0);
                }
                voice.Add(24, 4);
                continue;
            }
            voice.Set(12, value);
            voice.Set(26, count);
            voice.Add(24, 4);
            return;
        }
    }

    private void RunScript(int voiceIndex)
    {
        var originalVoice = voices[voiceIndex];
        var currentVoice = originalVoice;
        var cursor = currentVoice.Get(ScriptField);
        if (cursor == 0)
        {
            return;
        }
        while (true)
        {
            var opcode = ReadByte(ref cursor);
            if (opcode < 0xFA)
            {
                PlayNote(
                    originalVoice,
                    opcode,
                    ref cursor);
                originalVoice.Set(
                    ScriptField,
                    originalVoice.Get(TicksField) == 0
                        ? (ushort)0
                        : cursor);
                return;
            }
            switch (opcode)
            {
                case 0xFA:
                    currentVoice.Clear();
                    break;
                case 0xFB:
                    cursor = unchecked((ushort)returnAddress);
                    break;
                case 0xFC:
                    returnAddress = cursor + 2;
                    cursor = image.ReadWord(cursor);
                    break;
                case 0xFD:
                    var offset = image.ReadWord(cursor);
                    cursor += 2;
                    if (offset % VoiceSize != 0 ||
                        offset >= VoiceSize * VoiceCount)
                    {
                        throw new InvalidDataException(
                            $"Sound voice offset 0x{offset:X4} is invalid.");
                    }
                    currentVoice = voices[offset / VoiceSize];
                    currentVoice.Clear();
                    break;
                case 0xFE:
                    var field = ReadByte(ref cursor);
                    var target = image.ReadWord(cursor);
                    cursor += 2;
                    var value = originalVoice.Get(field);
                    if (value == 0)
                    {
                        cursor = target;
                    }
                    else
                    {
                        value = unchecked((ushort)(value - 1));
                        originalVoice.Set(field, value);
                        if (value != 0)
                        {
                            cursor = target;
                        }
                    }
                    break;
                case 0xFF:
                    field = ReadByte(ref cursor);
                    var fieldValue = image.ReadWord(cursor);
                    cursor += 2;
                    currentVoice.Set(field, fieldValue);
                    if (field == TicksField)
                    {
                        originalVoice.Set(
                            ScriptField,
                            originalVoice.Get(TicksField) == 0
                                ? (ushort)0
                                : cursor);
                        return;
                    }
                    break;
            }
        }
    }

    private void PlayNote(
        Voice sourceVoice,
        byte opcode,
        ref ushort cursor)
    {
        var chord = opcode;
        do
        {
            var semitoneAndLast =
                ReadByte(ref cursor);
            var length = ReadByte(ref cursor);
            var target = chord >> 5;
            var scaledLength =
                sourceVoice.Get(14) > 1
                    ? unchecked((ushort)(
                        sourceVoice.Get(14) * length))
                    : length;
            sourceVoice.Set(0, scaledLength);
            var semitone =
                semitoneAndLast & 0x7F;
            if (semitone != 0x7F &&
                target == 0)
            {
                var destination = voices[0];
                destination.Set(0, scaledLength);
                destination.Set(20, scaledLength);
                destination.Add(
                    18,
                    semitone);
                destination.Set(24, 0);
                destination.Set(26, 1);
                var transposed =
                    destination.Get(18);
                var octave = 0;
                while (transposed >= 12)
                {
                    transposed -= 12;
                    octave++;
                }
                var divisor = frequencyTable[
                    transposed];
                destination.Set(
                    4,
                    unchecked((ushort)(
                        divisor >> octave)));
                destination.Set(
                    8,
                    unchecked((ushort)(
                        divisor >> octave)));
            }
            if ((semitoneAndLast & 0x80) != 0)
            {
                return;
            }
            chord = ReadByte(ref cursor);
        }
        while (true);
    }

    private byte ReadByte(ref ushort offset)
    {
        if (offset >= image.Data.Length)
        {
            throw new InvalidDataException(
                $"Sound script offset 0x{offset:X4} is outside the driver image.");
        }
        return image.Data.Span[offset++];
    }

    private sealed class Voice
    {
        private readonly ushort[] fields =
            new ushort[VoiceSize / 2];

        public ushort Get(int offset) =>
            fields[offset / 2];

        public void Set(int offset, ushort value)
        {
            if ((offset & 1) != 0 ||
                offset < 0 ||
                offset >= VoiceSize)
            {
                throw new InvalidDataException(
                    $"Sound voice field offset 0x{offset:X2} is invalid.");
            }
            fields[offset / 2] = value;
        }

        public void Add(int offset, int value)
        {
            Set(
                offset,
                unchecked((ushort)(
                    Get(offset) + value)));
        }

        public ushort AddSigned(
            int offset,
            int value) =>
            SetAndGet(
                offset,
                unchecked((ushort)(
                    (short)Get(offset) + value)));

        private ushort SetAndGet(
            int offset,
            ushort value)
        {
            Set(offset, value);
            return value;
        }

        public void Clear() =>
            Array.Clear(fields);
    }
}
