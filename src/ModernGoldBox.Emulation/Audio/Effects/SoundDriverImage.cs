namespace ModernGoldBox.Emulation.Audio.Effects;

/// <summary>
/// A sound driver's data segment as assembled, with the offsets of its tables. Table offsets index the image; the
/// addresses stored inside it (scripts, envelopes, waves, call and loop targets) are offsets in the segment the driver
/// was linked into, <see cref="LinkedBase"/> bytes past the image's first byte.
/// </summary>
public sealed class SoundDriverImage
{
    public SoundDriverImage(
        ReadOnlyMemory<byte> data,
        ushort speakerTableOffset,
        ushort tandyTableOffset,
        ushort speakerFrequencyTableOffset,
        ushort tandyFrequencyTableOffset,
        ushort linkedBase = 0,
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
        LinkedBase = linkedBase;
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

    /// <summary>The segment offset of the image's first byte in the linked program.</summary>
    public ushort LinkedBase { get; }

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

    /// <summary>The byte at a linked segment address.</summary>
    public byte ReadLinkedByte(ushort address)
    {
        var offset = address - LinkedBase;
        var span = Data.Span;
        if ((uint)offset >= (uint)span.Length)
        {
            throw new InvalidDataException(
                $"Driver address 0x{address:X4} is outside the image.");
        }
        return span[offset];
    }

    /// <summary>The word at a linked segment address.</summary>
    public ushort ReadLinkedWord(ushort address) =>
        (ushort)(ReadLinkedByte(address) |
            ReadLinkedByte(unchecked((ushort)(address + 1))) << 8);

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
