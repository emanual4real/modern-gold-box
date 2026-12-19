namespace ModernGoldBox.Emulation.Audio.Effects;

public sealed class SoundDriverImage
{
    public SoundDriverImage(
        ReadOnlyMemory<byte> data,
        ushort speakerTableOffset,
        ushort tandyTableOffset,
        ushort speakerFrequencyTableOffset,
        ushort tandyFrequencyTableOffset,
        ushort waveTableOffset,
        int soundCount = 21)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            soundCount);
        if (data.Length < 2)
        {
            throw new InvalidDataException(
                "The sound driver image does not contain a complete word.");
        }
        Data = data.ToArray();
        SpeakerTableOffset = speakerTableOffset;
        TandyTableOffset = tandyTableOffset;
        SpeakerFrequencyTableOffset =
            speakerFrequencyTableOffset;
        TandyFrequencyTableOffset =
            tandyFrequencyTableOffset;
        WaveTableOffset = waveTableOffset;
        SoundCount = soundCount;

        var requiredPointerBytes = soundCount * 4 * 2;
        if (speakerTableOffset + requiredPointerBytes >
                data.Length ||
            tandyTableOffset + requiredPointerBytes >
                data.Length)
        {
            throw new InvalidDataException(
                "The sound pointer tables exceed the driver image.");
        }
    }

    public ReadOnlyMemory<byte> Data { get; }

    public ushort SpeakerTableOffset { get; }

    public ushort TandyTableOffset { get; }

    public ushort SpeakerFrequencyTableOffset { get; }

    public ushort TandyFrequencyTableOffset { get; }

    public ushort WaveTableOffset { get; }

    public int SoundCount { get; }

    public int GetScriptAddress(
        SoundMode mode,
        int sound,
        int voice)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            sound);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            sound,
            SoundCount);
        ArgumentOutOfRangeException.ThrowIfNegative(
            voice);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            voice,
            4);
        var table = mode switch
        {
            SoundMode.PcSpeaker => SpeakerTableOffset,
            SoundMode.Tandy => TandyTableOffset,
            _ => throw new ArgumentOutOfRangeException(
                nameof(mode),
                mode,
                "A sound driver image requires PC speaker or Tandy mode."),
        };
        return ReadWord(table + (sound * 4 + voice) * 2);
    }

    public ushort ReadWord(int offset)
    {
        var span = Data.Span;
        if ((uint)offset > (uint)(span.Length - 2))
        {
            throw new InvalidDataException(
                $"Driver word offset {offset} is outside the image.");
        }
        return (ushort)(span[offset] |
            span[offset + 1] << 8);
    }
}
