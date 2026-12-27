using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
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

    private readonly CharacterRoster<PoolCharacter> roster = new(
        new CharacterFiles(directory, Suffix, MaximumLength), Encode, Decode,
        character => CharacterFileStem.Create(character.Name),
        (one, other) => one.Name == other.Name && one.RandomTag == other.RandomTag);

    /// <summary>The characters on disk with their file stems; a file that cannot be read is left out.</summary>
    public IReadOnlyList<(string Stem, PoolCharacter Character)> List() => roster.Readable();

    /// <summary>
    /// Saves the character under its name. Returns the name in the way, having written nothing, when there is a file and
    /// <paramref name="overwrite"/> is false; else null.
    /// </summary>
    public string? Save(PoolCharacter character, bool overwrite) =>
        roster.Save(character, overwrite) is null ? character.Name : null;

    /// <summary>Removes the character's file, unless it holds another character.</summary>
    public void Delete(PoolCharacter character) => roster.Delete(character);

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
            [.. c.Effects.Select(e => new EffectRecord(e.Id, e.Duration, e.Strength, e.OnRemove))], c.LayOnHandsWait,
            [.. c.Items.Select(i => new ItemData(
                i.Name, i.Type, Numbers([.. i.NameIds]), i.Plus, i.SaveBonus, i.Equipped, i.UnidentifiedMask, i.Cursed,
                i.Weight, i.Quantity, i.Value, i.Charges, i.Effect, i.Special, i.ScrollSpells is not null))], c.Experience);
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
            Movement = r.Movement, CombatSize = r.CombatSize, ItemBits = r.ItemBits, IconSize = r.IconSize, LayOnHandsWait = r.LayOnHandsWait, Experience = r.Experience
        };
        // The tables are indexed by these, so each has a limit.
        Fill(c.Abilities, r.Abilities, 19);
        Fill(c.ClassLevels, r.ClassLevels, ThiefLevels);
        if (Enumerable.Range(0, c.ClassLevels.Length).Any(index =>
            index != (int)CharacterClass.Thief && c.ClassLevels[index] >= ThiefLevels))
        {
            throw new InvalidDataException("The character file has a class level that is too high.");
        }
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
        c.Items.AddRange((r.Items ?? []).Select(Item));
        c.Effects.AddRange(r.Effects.Select(e => new Effect(e.Id, e.Duration, e.Strength, e.OnRemove)));
        return c;
    }

    // A thief trains to level 9, a level past the other classes' tables.
    private const int ThiefLevels = 9;

    private static Item Item(ItemData data)
    {
        // The base-item table is indexed by the type.
        if (data is null || data.Name is null || data.Type >= BaseItemTable.Count || data.NameIds is not { Length: 3 } ||
            data.NameIds.Any(id => id is < 0 or > byte.MaxValue))
        {
            throw new InvalidDataException("The character file has an item that is not valid.");
        }
        byte[] spells = [data.Charges, data.Effect, data.Special];
        return new Item(
            data.Name, data.Type, [.. data.NameIds.Select(id => (byte)id)], data.Plus, data.SaveBonus, data.Readied,
            data.HiddenNames, data.Cursed, data.Weight, data.Count, data.Value, data.Charges, data.Effect, data.Special,
            data.Scroll ? [.. spells.Select(value => new ScrollSpell((byte)(value & 0x7F), value > 0x7F))] : null);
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
        ushort LayOnHandsWait, ItemData[]? Items, int Experience = 0);

    private sealed record ItemData(
        string Name, byte Type, int[] NameIds, sbyte Plus, sbyte SaveBonus, bool Readied, byte HiddenNames, bool Cursed,
        ushort Weight, byte Count, ushort Value, byte Charges, byte Effect, byte Special, bool Scroll);
}
