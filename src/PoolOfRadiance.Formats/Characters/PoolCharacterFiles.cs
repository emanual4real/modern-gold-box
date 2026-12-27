using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using PoolOfRadiance.Core;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Formats.Characters;

/// <summary>
/// Pool of Radiance's characters on disk, <c>NAME.por-character.json</c>, in the shared <see cref="SaveEnvelope"/>.
/// </summary>
// PORT DEFECT: OVL17.PAS:236 (SaveCharacter) writes .CHA, .ITM and .SPC files; the port writes one JSON file of its own
// and reads no original ones (docs/PoR/PLAN.md, D6).
public sealed class PoolCharacterFiles(string directory)
{
    public const string Suffix = ".por-character.json";
    private const int Version = 1;
    private const int MaximumLength = 256 * 1024;

    private readonly CharacterFiles files = new(directory, Suffix, MaximumLength);

    /// <summary>The characters on disk with their file stems; a file that cannot be read is left out.</summary>
    public IReadOnlyList<(string Stem, PoolCharacter Character)> List()
    {
        var found = new List<(string, PoolCharacter)>();
        foreach (var stem in files.List().Where(CharacterFileStem.IsValid))
        {
            try
            {
                if (files.Read(stem) is { } data)
                {
                    found.Add((stem, Decode(data)));
                }
            }
            catch (InvalidDataException)
            {
            }
        }
        return found;
    }

    /// <summary>
    /// Saves the character under its name. Returns the name in the way, having written nothing, when there is a file and
    /// <paramref name="overwrite"/> is false; else null.
    /// </summary>
    public string? Save(PoolCharacter character, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(character);
        var stem = CharacterFileStem.Create(character.Name);
        if (!overwrite && files.Exists(stem))
        {
            return character.Name;
        }
        files.Write(stem, Encode(character));
        return null;
    }

    /// <summary>Removes the character's file, unless it holds another character.</summary>
    public void Delete(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var stem = CharacterFileStem.Create(character.Name);
        if (files.Read(stem) is not { } data)
        {
            return;
        }
        var saved = Decode(data);
        if (saved.Name != character.Name || saved.RandomTag != character.RandomTag)
        {
            throw new IOException("The saved character does not match the selected character.");
        }
        files.Delete(stem);
    }

    public static byte[] Encode(PoolCharacter c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var record = new Record(
            c.Name, c.RandomTag, c.Race, c.Sex, c.Classes, c.Alignment, c.Age, Numbers(c.Abilities),
            c.ExceptionalStrength, Numbers(c.ClassLevels), c.HighestLevel, c.MaximumHitPoints, c.CurrentHitPoints,
            c.RolledHitPoints, [.. c.Coins.Select(value => (int)value)], c.ToHit, c.BaseArmorClass, c.Attacks,
            c.BaseDamageSides, c.Movement, c.CombatSize, c.ItemBits, c.IconSize, Numbers(c.SavingThrows),
            Numbers(c.ThiefSkills), Numbers(c.SpellSlots[0]), Numbers(c.SpellSlots[1]),
            [.. Enumerable.Range(1, PoolCharacter.SpellCount).Where(spell => c.KnownSpells[spell])],
            [.. c.Effects.Select(e => new EffectRecord(e.Id, e.Duration, e.Strength, e.OnRemove))], c.LayOnHandsWait);
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.CharacterFormat, Version, PoolOfRadianceModule.GameId), record);
    }

    public static PoolCharacter Decode(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var (_, r) = SaveEnvelope.Read<Record>(
            data, SaveEnvelope.CharacterFormat, PoolOfRadianceModule.GameId, Version, maximumLength: MaximumLength);
        if (r.Name is null || !Enum.IsDefined(r.Race) || r.Race == Race.Monster || !Enum.IsDefined(r.Sex) ||
            !Enum.IsDefined(r.Classes) || !Enum.IsDefined(r.Alignment) || r.Effects is null || r.KnownSpells is null ||
            r.KnownSpells.Any(spell => spell is < 1 or > PoolCharacter.SpellCount))
        {
            throw new InvalidDataException("The character file has a value out of range.");
        }
        var c = new PoolCharacter
        {
            Name = r.Name, RandomTag = r.RandomTag, Race = r.Race, Sex = r.Sex, Classes = r.Classes,
            Alignment = r.Alignment, Age = r.Age, ExceptionalStrength = r.ExceptionalStrength,
            HighestLevel = r.HighestLevel, MaximumHitPoints = r.MaximumHitPoints,
            CurrentHitPoints = r.CurrentHitPoints, RolledHitPoints = r.RolledHitPoints, ToHit = r.ToHit,
            BaseArmorClass = r.BaseArmorClass, Attacks = r.Attacks, BaseDamageSides = r.BaseDamageSides,
            Movement = r.Movement, CombatSize = r.CombatSize, ItemBits = r.ItemBits, IconSize = r.IconSize, LayOnHandsWait = r.LayOnHandsWait
        };
        // The tables are indexed by these, so each has a limit.
        Fill(c.Abilities, r.Abilities, 19);
        Fill(c.ClassLevels, r.ClassLevels, 8);
        Fill(c.SavingThrows, r.SavingThrows, byte.MaxValue);
        Fill(c.ThiefSkills, r.ThiefSkills, byte.MaxValue);
        Fill(c.SpellSlots[0], r.ClericSlots, byte.MaxValue);
        Fill(c.SpellSlots[1], r.MagicUserSlots, byte.MaxValue);
        if (r.Coins is not { Length: 7 } || r.Coins.Any(value => value is < 0 or > ushort.MaxValue))
        {
            throw new InvalidDataException("The character file's money is not valid.");
        }
        for (var kind = 0; kind < r.Coins.Length; kind++)
        {
            c.Coins[kind] = (ushort)r.Coins[kind];
        }
        foreach (var spell in r.KnownSpells)
        {
            c.KnownSpells[spell] = true;
        }
        c.Effects.AddRange(r.Effects.Select(e => new Effect(e.Id, e.Duration, e.Strength, e.OnRemove)));
        return c;
    }

    private static int[] Numbers(byte[] values) => [.. values.Select(value => (int)value)];

    private static void Fill(byte[] target, int[]? values, int maximum)
    {
        if (values is null || values.Length != target.Length || values.Any(value => value < 0 || value > maximum))
        {
            throw new InvalidDataException("The character file has a list of the wrong length or value.");
        }
        for (var index = 0; index < values.Length; index++)
        {
            target[index] = (byte)values[index];
        }
    }

    private sealed record EffectRecord(byte Id, ushort Duration, byte Strength, byte OnRemove);

    private sealed record Record(
        string Name, byte RandomTag, Race Race, Sex Sex, ClassCombination Classes, Alignment Alignment, int Age,
        int[] Abilities, byte ExceptionalStrength, int[] ClassLevels, byte HighestLevel, byte MaximumHitPoints,
        byte CurrentHitPoints, byte RolledHitPoints, int[] Coins, byte ToHit, byte BaseArmorClass, byte Attacks,
        byte BaseDamageSides, byte Movement, byte CombatSize, byte ItemBits, byte IconSize, int[] SavingThrows,
        int[] ThiefSkills, int[] ClericSlots, int[] MagicUserSlots, int[] KnownSpells, EffectRecord[] Effects,
        ushort LayOnHandsWait);
}
