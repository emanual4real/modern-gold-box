using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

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

        var castClass = definition.CastClass;
        switch (castClass)
        {
            case 0 or 2:
                return character.Abilities[Ability.Wisdom].Current > 8 &&
                       (character.Progression.ClassLevels[0] > 0 ||
                        CharacterProgressionEarlierClassActive(
                            character,
                            0) ||
                        character.Progression.ClassLevels[7] > 5 ||
                        (character.Progression.EarlierClassLevels[7] > 5 &&
                         character.Progression.EarlierClassActive));
            case 1:
                return character.Abilities[Ability.Wisdom].Current > 8 &&
                       (character.Progression.ClassLevels[4] > 6 ||
                        (character.Progression.EarlierClassActive &&
                         character.Progression.EarlierClassLevels[4] > 6));
            case 3:
                return character.Abilities[Ability.Intelligence].Current > 8 &&
                       (character.Identity.Race != Race.Human ||
                        character.Runtime.Equipped[2] is null ||
                        !inCombat ||
                        character.Progression.ClassLevels[4] > 8 ||
                        (character.Progression.EarlierClassActive &&
                         character.Progression.EarlierClassLevels[4] > 8 &&
                         (character.Progression.ClassLevels[5] > 0 ||
                          (character.Progression.EarlierClassActive &&
                           character.Progression.EarlierClassLevels[5] > 0))));
            case 4:
            default:
                return false;
        }
    }

    public static byte CalculateSpellRange(
        Character character,
        SpellId spell,
        bool castByItem = false,
        sbyte mageRobeAdjustment = 0)
    {
        ArgumentNullException.ThrowIfNull(character);
        var definition = KnownSpellDefinitions.Find(spell);
        if (definition is null)
        {
            return 0;
        }

        if (castByItem)
        {
            var itemRange = unchecked((byte)(
                definition.RangePerLevel * 6 +
                definition.RangeBase));
            return itemRange == 255
                ? (byte)1
                : NormalizeRange(itemRange, definition.Area);
        }

        var casterLevel = CasterLevelRules.Calculate(
            character,
            definition,
            mageRobeAdjustment);
        var range = unchecked((byte)(
            definition.RangePerLevel * casterLevel +
            definition.RangeBase));
        return NormalizeRange(range, definition.Area);
    }

    public static byte CalculateSpellRange(
        Character character,
        SpellDefinition definition,
        bool castByItem = false,
        sbyte mageRobeAdjustment = 0)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definition);
        if (castByItem)
        {
            var itemRange = unchecked((byte)(
                definition.RangePerLevel * 6 +
                definition.RangeBase));
            return NormalizeRange(itemRange, definition.Area);
        }

        var casterLevel = CasterLevelRules.Calculate(
            character,
            definition,
            mageRobeAdjustment);
        var range = unchecked((byte)(
            definition.RangePerLevel * casterLevel +
            definition.RangeBase));
        return NormalizeRange(range, definition.Area);
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellId spell,
        sbyte mageRobeAdjustment = 0,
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
            mageRobeAdjustment,
            usedItem);
        return checked((ushort)(
            definition.DurationBase +
            definition.DurationPerLevel * casterLevel));
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellDefinition definition,
        sbyte mageRobeAdjustment = 0,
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
            mageRobeAdjustment,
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
        sbyte mageRobeAdjustment = 0,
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
            mageRobeAdjustment,
            usedItem);
    }

    public static ushort CalculateSpellDuration(
        Character character,
        SpellId spell,
        IRandom random,
        bool inCombat = false,
        sbyte mageRobeAdjustment = 0,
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
            mageRobeAdjustment,
            usedItem);
    }

    private static bool CharacterProgressionEarlierClassActive(
        Character character,
        int classIndex) =>
        character.Progression.EarlierClassActive &&
        character.Progression.EarlierClassLevels[classIndex] > 0;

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

    private static byte NormalizeRange(byte range, byte area) =>
        range == 0 && area != 0
            ? (byte)1
            : range == 255
                ? (byte)1
                : range;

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
