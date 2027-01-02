using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Formats;
using PoolOfRadiance.Core;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Formats.Characters;

/// <summary>
/// Pool of Radiance's characters on disk, <c>NAME.por-character.json</c>, in the shared <see cref="SaveEnvelope"/>.
/// </summary>
// DECIDED (user, 2026-12-29): OVL17.PAS:236 (SaveCharacter) writes .CHA, .ITM and .SPC files; the port writes one JSON file of its own
// and reads no original ones (docs/dev/PoR/PLAN.md, D6).
public sealed class PoolCharacterFiles(string directory)
{
    public const string Suffix = ".por-character.json";
    // Version 2 writes the shared Item as it is; a version 1 file is refused.
    private const int Version = 2;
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
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.CharacterFormat, Version, PoolOfRadianceModule.GameId), ToRecord(c));
    }

    // A character as a character file and a saved game hold it.
    internal static Record ToRecord(PoolCharacter c) =>
        new(
            c.Name, c.RandomTag, c.Race, c.Sex, c.Classes, c.Alignment, c.Age, Numbers(c.Abilities),
            c.ExceptionalStrength, Numbers(c.ClassLevels), c.HighestLevel, c.MaximumHitPoints, c.CurrentHitPoints,
            c.RolledHitPoints, [.. c.Coins.Select(value => (int)value)], c.ToHit, c.BaseArmorClass, c.Attacks,
            c.BaseDamageSides, c.Movement, c.CombatSize, c.ItemBits, c.IconSize, Numbers(c.SavingThrows),
            Numbers(c.ThiefSkills), Numbers(c.SpellSlots[0]), Numbers(c.SpellSlots[1]),
            [.. Enumerable.Range(1, PoolCharacter.SpellCount).Where(spell => c.KnownSpells[spell])],
            [.. c.Effects.Select(e => new EffectRecord(e.Id, e.Duration, e.Strength, e.OnRemove))], c.LayOnHandsWait,
            [.. c.Items], c.Experience,
            [.. c.MemorizedSpells.Select(held => held.Spell | (held.Pending ? PendingSpell : 0))], c.RestHours, c.Head, c.Body, c.IconHead, c.IconBody, Numbers(c.IconColors), c.Npc, c.HirelingShare,
            c.BaseDamageRolls, c.BaseDamageModifier, c.UsesStrength, c.SecondaryAttacks, c.SecondaryDamageRolls,
            c.SecondaryDamageSides, c.SecondaryDamageModifier, c.CreatureType, c.Side, c.ExperienceValue,
            c.ExperiencePerHitPoint, c.Status, c.QuickFight, c.DrainedLevels, c.LostHitPoints, CureWaits: [.. c.CureWaits]);

    public static PoolCharacter Decode(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var (header, r) = SaveEnvelope.Read<Record>(
            data, SaveEnvelope.CharacterFormat, PoolOfRadianceModule.GameId, Version, maximumLength: MaximumLength);
        return header.Version == Version
            ? FromRecord(r)
            : throw new InvalidDataException("The character file is of an earlier version.");
    }

    internal static PoolCharacter FromRecord(Record r)
    {
        if (r is null || r.Name is null || !Enum.IsDefined(r.Race) ||
            // Only a companion has the monsters' race.
            (r.Race == Race.Monster && r.Npc < PartyAdditionRules.NonPlayer) || !Enum.IsDefined(r.Sex) ||
            r.Head > PortraitRules.HeadCount || r.Body > PortraitRules.BodyCount || r.IconHead > 13 || r.IconBody > 31 ||
            !Enum.IsDefined(r.Classes) || !Enum.IsDefined(r.Alignment) || r.Effects is null || r.KnownSpells is null ||
            r.KnownSpells.Any(spell => spell is < 1 or > PoolCharacter.SpellCount) || !Enum.IsDefined(r.Status))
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
            Movement = r.Movement, CombatSize = r.CombatSize, ItemBits = r.ItemBits, IconSize = r.IconSize, LayOnHandsWait = r.LayOnHandsWait, CureWaits = [.. r.CureWaits ?? []], Experience = r.Experience,
            RestHours = r.RestHours, Head = r.Head, Body = r.Body, IconHead = r.IconHead, IconBody = r.IconBody,
            QuickFight = r.QuickFight, Npc = r.Npc, HirelingShare = r.HirelingShare, BaseDamageRolls = r.BaseDamageRolls,
            BaseDamageModifier = r.BaseDamageModifier, UsesStrength = r.UsesStrength,
            SecondaryAttacks = r.SecondaryAttacks, SecondaryDamageRolls = r.SecondaryDamageRolls,
            SecondaryDamageSides = r.SecondaryDamageSides, SecondaryDamageModifier = r.SecondaryDamageModifier,
            CreatureType = r.CreatureType, Side = r.Side, ExperienceValue = r.ExperienceValue,
            ExperiencePerHitPoint = r.ExperiencePerHitPoint, Status = r.Status,
            DrainedLevels = r.DrainedLevels, LostHitPoints = r.LostHitPoints
        };
        // The tables are indexed by these, so each has a limit.
        Fill(c.Abilities, r.Abilities, 19);
        Fill(c.ClassLevels, r.ClassLevels, ThiefLevels);
        if (Enumerable.Range(0, c.ClassLevels.Length).Any(index =>
            index != (int)CharacterClass.Thief && c.ClassLevels[index] >= ThiefLevels))
        {
            throw new InvalidDataException("The character file has a class level that is too high.");
        }
        if (r.IconColors is not null)
        {
            Fill(c.IconColors, r.IconColors, byte.MaxValue);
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
        var memorized = r.Memorized ?? [];
        if (memorized.Length > PoolCharacter.MemorizedSlotCount ||
            memorized.Any(value => value is < 0 or > byte.MaxValue || (value & ~PendingSpell) > PoolCharacter.SpellCount))
        {
            throw new InvalidDataException("The character file has a memorized spell that is not valid.");
        }
        for (var slot = 0; slot < memorized.Length; slot++)
        {
            c.MemorizedSpells[slot] = new((byte)(memorized[slot] & ~PendingSpell), (memorized[slot] & PendingSpell) != 0);
        }
        c.Items.AddRange((r.Items ?? []).Select(Checked));
        c.Effects.AddRange(r.Effects.Select(e => new Effect(e.Id, e.Duration, e.Strength, e.OnRemove)));
        return c;
    }

    private const int PendingSpell = 0x80;

    // A thief trains to level 9, a level past the other classes' tables.
    private const int ThiefLevels = 9;

    private static Item Checked(Item item)
    {
        // The base-item table is indexed by the type.
        if (item?.Name is null || item.Type >= BaseItemTable.Count || item.NameIds is not { Count: 3 } ||
            item.ScrollSpells is { } spells && (spells.Count != 3 || spells.Any(spell => spell is null)))
        {
            throw new InvalidDataException("The character file has an item that is not valid.");
        }
        return item;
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

    internal sealed record EffectRecord(byte Id, ushort Duration, byte Strength, byte OnRemove);

    internal sealed record Record(
        string Name, byte RandomTag, Race Race, Sex Sex, ClassCombination Classes, Alignment Alignment, int Age,
        int[] Abilities, byte ExceptionalStrength, int[] ClassLevels, byte HighestLevel, byte MaximumHitPoints,
        byte CurrentHitPoints, byte RolledHitPoints, int[] Coins, byte ToHit, byte BaseArmorClass, byte Attacks,
        byte BaseDamageSides, byte Movement, byte CombatSize, byte ItemBits, byte IconSize, int[] SavingThrows,
        int[] ThiefSkills, int[] ClericSlots, int[] MagicUserSlots, int[] KnownSpells, EffectRecord[] Effects,
        ushort LayOnHandsWait, Item[]? Items, int Experience = 0, int[]? Memorized = null, byte RestHours = 0,
        byte Head = 0, byte Body = 0, byte IconHead = 0, byte IconBody = 0, int[]? IconColors = null,
        byte Npc = 0, byte HirelingShare = 0, byte BaseDamageRolls = 1, sbyte BaseDamageModifier = 0,
        bool UsesStrength = true, byte SecondaryAttacks = 0, byte SecondaryDamageRolls = 0,
        byte SecondaryDamageSides = 0, sbyte SecondaryDamageModifier = 0, byte CreatureType = 0, byte Side = 0,
        ushort ExperienceValue = 0, byte ExperiencePerHitPoint = 0,
        CreatureStatus Status = CreatureStatus.Okay, bool QuickFight = false,
        byte DrainedLevels = 0, byte LostHitPoints = 0, ushort[]? CureWaits = null);
}
