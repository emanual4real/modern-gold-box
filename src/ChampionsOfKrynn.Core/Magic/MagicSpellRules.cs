using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using Krynn.Core.Spells;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public static class MagicSpellRules
{
    public static bool SpellKnown(Character character, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        var definition = KnownSpellDefinitions.Find(spell);
        if (definition is null ||
            definition.CastClass != 2)
        {
            return false;
        }

        // SOURCE DEFECT: magic.pas:449-453 (SpellKnown) scans memorized[1..57]
        // of array[0..57] (types.pas:283), so slot 0 is never checked. The
        // last slot is checked, and sorting puts the highest spell IDs there.
        return character.Spells.Memorized
            .Skip(1)
            .Any(slot => slot is not null &&
                         (slot.Spell.ChampionsNumber & 0x7F) == spell.ChampionsNumber);
    }

    public static bool ClassCanCastSpell(
        Character character,
        SpellId spell,
        bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(character);
        var definition = KnownSpellDefinitions.Find(spell);
        if (definition is null)
        {
            return false;
        }

        return KrynnCastingRules.ClassCanCast(
            definition.CastClass,
            character.Progression.ClassLevels,
            character.Abilities[Ability.Wisdom].Current,
            character.Abilities[Ability.Intelligence].Current,
            character.Identity.Race,
            wearsBodyArmor: character.Runtime.Equipped[2] is not null,
            inCombat);
    }

    public static byte CalculateSpellRange(
        Character character,
        SpellId spell,
        bool castByItem = false,
        IRobeMoonSource? moon = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var definition = KnownSpellDefinitions.Find(spell);
        return definition is null ? (byte)0 : CalculateSpellRange(character, definition, castByItem, moon);
    }

    public static byte CalculateSpellRange(
        Character character,
        SpellDefinition definition,
        bool castByItem = false,
        IRobeMoonSource? moon = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definition);
        return SpellRangeRules.Calculate(
            definition.RangeBase,
            definition.RangePerLevel,
            definition.Area,
            castByItem ? SpellRangeRules.ItemCasterLevel : unchecked((byte)CasterLevelRules.Calculate(character, definition, moon)));
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellId spell,
        IRobeMoonSource? moon = null,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var definition = KnownSpellDefinitions.Find(spell);
        if (definition is null)
        {
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                $"Spell {spell.ChampionsNumber} has no source definition.");
        }

        EnsureDeterministicDuration(definition);
        if (spell.ChampionsNumber == 26)
        {
            return 3780;
        }

        if (spell.ChampionsNumber == 67)
        {
            return 1440;
        }

        var casterLevel = CasterLevelRules.Calculate(
            character,
            definition,
            moon,
            usedItem);
        return checked((ushort)(
            definition.DurationBase +
            definition.DurationPerLevel * casterLevel));
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellDefinition definition,
        IRobeMoonSource? moon = null,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definition);
        EnsureDeterministicDuration(definition);
        if (definition.Id.ChampionsNumber == 26)
        {
            return 3780;
        }
        if (definition.Id.ChampionsNumber == 67)
        {
            return 1440;
        }
        var casterLevel = CasterLevelRules.Calculate(
            character,
            definition,
            moon,
            usedItem);
        return checked((ushort)(
            definition.DurationBase +
            definition.DurationPerLevel * casterLevel));
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellDefinition definition,
        IRandom random,
        bool inCombat = false,
        IRobeMoonSource? moon = null,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(random);
        if (definition.Id.ChampionsNumber == 26)
        {
            return 3780;
        }

        if (definition.Id.ChampionsNumber == 40)
        {
            return checked((ushort)(Roll(random, 1, 6) * 10));
        }

        if (definition.Id.ChampionsNumber is 57 or 61)
        {
            return checked((ushort)Roll(random, 5, 4));
        }

        if (definition.Id.ChampionsNumber == 59)
        {
            return checked((ushort)(
                Roll(random, 1, 4) * 10 + 40));
        }

        if (definition.Id.ChampionsNumber == 63)
        {
            return inCombat
                ? checked((ushort)(Roll(random, 2, 10) * 10))
                : checked((ushort)((Roll(random, 1, 10) + 10) * 10));
        }

        if (definition.Id.ChampionsNumber == 67)
        {
            return 1440;
        }

        return CalculateSpellDuration(
            character,
            definition,
            moon,
            usedItem);
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellId spell,
        IRandom random,
        bool inCombat = false,
        IRobeMoonSource? moon = null,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        var definition = KnownSpellDefinitions.Find(spell) ??
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                $"Spell {spell.ChampionsNumber} has no source definition.");
        return CalculateSpellDuration(
            character,
            definition,
            random,
            inCombat,
            moon,
            usedItem);
    }

    private static void EnsureDeterministicDuration(
        SpellDefinition definition)
    {
        if (definition.Id.ChampionsNumber is 40 or 57 or 59 or 61 or 63)
        {
            throw new ArgumentException(
                $"Spell {definition.Id.ChampionsNumber} requires randomness to calculate its duration.",
                nameof(definition));
        }
    }

    private static int Roll(
        IRandom random,
        int dice,
        int sides)
    {
        var total = 0;
        for (var die = 0; die < dice; die++)
        {
            total += random.Next(1, sides);
        }

        return total;
    }
}
