using ChampionsOfKrynn.Formats.Saves;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>
/// Reads and writes the roster character file of Champions of Krynn: the
/// shared header (<see cref="SaveEnvelope"/>) followed by a
/// <see cref="KrynnCharacterSave"/>.
/// </summary>
public sealed class KrynnCharacterFileCodec
{
    public const int CurrentVersion = 2;

    /// <summary>The longest character file accepted, in bytes.</summary>
    public const int MaximumLength = 512 * 1024;

    private readonly KrynnCharacterSaveMapper mapper = new();

    public byte[] Write(KrynnCharacterSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        // Refuse a character that could not be loaded again.
        mapper.ToDomain(save, new(1), index => new(index + 1));
        return SaveEnvelope.Write(
            new SaveHeader(
                SaveEnvelope.CharacterFormat,
                CurrentVersion,
                KrynnSaveFileCodec.GameId),
            save,
            maximumLength: MaximumLength);
    }

    public KrynnCharacterSave Read(ReadOnlySpan<byte> data)
    {
        var (_, save) = SaveEnvelope.Read<KrynnCharacterSave>(
            data,
            SaveEnvelope.CharacterFormat,
            KrynnSaveFileCodec.GameId,
            CurrentVersion,
            maximumLength: MaximumLength,
            upgrade: KrynnSaveUpgrades.Upgrade);
        mapper.ToDomain(save, new(1), index => new(index + 1));
        return save;
    }
}
