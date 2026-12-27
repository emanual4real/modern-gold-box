using Krynn.Core.Characters;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Characters;

/// <summary>
/// Reads and writes the JSON character file of Death Knights of Krynn: the
/// shared header (<see cref="SaveEnvelope"/>) followed by a
/// <see cref="DeathKnightsCharacter"/>.
/// </summary>
public sealed class DeathKnightsCharacterFileCodec
{
    public const string GameId = "death-knights-of-krynn";
    public const int CurrentVersion = 1;

    /// <summary>The longest character file accepted, in bytes.</summary>
    public const int MaximumLength = 512 * 1024;

    // types.pas (DKK), line 133: name is String[15].
    private const int NameLength = 15;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public byte[] Write(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        Validate(character);
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.CharacterFormat, CurrentVersion, GameId),
            character,
            Options,
            MaximumLength);
    }

    /// <exception cref="InvalidDataException">The file is not a valid DKK character.</exception>
    public DeathKnightsCharacter Read(ReadOnlySpan<byte> data)
    {
        var (_, character) = SaveEnvelope.Read<DeathKnightsCharacter>(
            data,
            SaveEnvelope.CharacterFormat,
            GameId,
            CurrentVersion,
            Options,
            MaximumLength);
        Validate(character);
        return character;
    }

    private static void Validate(DeathKnightsCharacter character)
    {
        var identity = character.Identity;
        Require(identity.Name.Length <= NameLength, "name");
        Require(Enum.IsDefined(identity.Race), "race");
        Require(Enum.IsDefined(identity.CharacterClass), "character class");
        Require(Enum.IsDefined(character.Status), "status");
        Require(character.Abilities, 6, "abilities");
        Require(character.Progression.ClassLevels, 8, "class levels");
        Require(character.Progression.OldClassLevels, 8, "old class levels");
        Require(character.Combat.Unarmed, 2, "unarmed profiles");
        Require(character.Combat.Current, 2, "current profiles");
        Require(character.Combat.SavingThrows, 5, "saving throws");
        Require(character.Combat.ThiefSkills, 8, "thief skills");
        Require(character.Appearance.IconColors, 6, "icon colors");
        Require(character.Items.All(item => item is not null && item.Name.Length <= 40), "items");
        foreach (var item in character.Items)
        {
            Require(item.NameIds, 3, "item name ids");
            if (item.ScrollSpells is not null)
            {
                Require(item.ScrollSpells, 3, "scroll spells");
            }
        }

        Require(character.Effects.All(effect => effect is not null), "effects");
        if (character.Spells is not { } spells)
        {
            return;
        }

        Require(
            spells.Memorized.All(spell => spell is not null &&
                spell.Slot is >= 0 and < SpellBlock.MemorizedSlotCount &&
                spell.Spell is > 0 and <= SpellBlock.SpellCount) &&
            spells.Memorized.Select(spell => spell.Slot).Distinct().Count() ==
                spells.Memorized.Count,
            "memorized spells");
        Require(
            spells.Known is { Count: SpellBlock.SpellCount } && spells.Known.All(flag => flag <= 1),
            "known spells");
        Require(spells.Slots, SpellBlock.SpellClassCount, "spell slots");
        foreach (var levels in spells.Slots)
        {
            Require(levels, SpellBlock.SpellLevelCount, "spell slot levels");
        }
    }

    private static void Require(bool valid, string field)
    {
        if (!valid)
        {
            throw new InvalidDataException($"The character's {field} is not valid.");
        }
    }

    private static void Require<T>(IReadOnlyList<T>? values, int count, string field) =>
        Require(values?.Count == count, field);
}
