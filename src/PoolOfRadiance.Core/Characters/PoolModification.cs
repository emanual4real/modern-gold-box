using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>What Modify Character puts back (OVL16.PAS:1009-1012).</summary>
public sealed record PoolModifySnapshot(IReadOnlyList<byte> Abilities, byte ExceptionalStrength, byte MaximumHitPoints);

/// <summary>Setting a new character's abilities and hit points by hand (OVL16.PAS:949-1180, ModifyCharacter).</summary>
public static class PoolModification
{
    /// <summary>The field of the hit points, after the six abilities and the name.</summary>
    public const int HitPointsField = 7;

    /// <summary>Only a character with no experience can be modified.</summary>
    public static bool IsModifiable(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Experience == 0;
    }

    public static PoolModifySnapshot Snapshot(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return new([.. character.Abilities], character.ExceptionalStrength, character.MaximumHitPoints);
    }

    public static void Restore(PoolCharacter character, PoolModifySnapshot saved)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(saved);
        saved.Abilities.ToArray().CopyTo(character.Abilities, 0);
        character.ExceptionalStrength = saved.ExceptionalStrength;
        SetHitPoints(character, saved.MaximumHitPoints);
    }

    /// <summary>An ability (0 to 5) or the maximum hit points (<see cref="HitPointsField"/>) one up or down.</summary>
    public static void Adjust(PoolCharacter character, int field, bool increase)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (field == HitPointsField)
        {
            SetHitPoints(character, Math.Clamp(
                character.MaximumHitPoints + (increase ? 1 : -1),
                HitPoints.Minimum(character), HitPoints.Maximum(character)));
            return;
        }
        if (field is < (int)Ability.Strength or > (int)Ability.Charisma)
        {
            return;
        }

        var ability = (Ability)field;
        var strength = ability == Ability.Strength;
        var limits = ClassTables.RaceLimits[(int)character.Race];
        var sex = (int)character.Sex;
        // Strength has a (male, female) pair of minimums and maximums; the others one pair each from column 6.
        var (minimum, maximum) = strength
            ? (limits[sex], limits[2 + sex])
            : (limits[4 + (2 * field)], limits[5 + (2 * field)]);
        var percentile = strength ? character.ExceptionalStrength : (byte)0;
        // DECIDED (user, 2026-12-28): a score stops at the class minimum, as in the Krynn games. OVL16.PAS:1043-1100 sets a
        // score lowered past it to the race minimum, below the class's.
        character.Abilities[field] = (byte)(increase
            ? AbilityStepRules.Raise(
                character.Abilities[field], maximum, strength && HitPoints.IsFighting(character) ? limits[4 + sex] : 0,
                ref percentile)
            : AbilityStepRules.Lower(
                character.Abilities[field],
                Math.Max(minimum, CharacterGenerator.ClassMinimum(character.Classes, ability)), ref percentile));
        if (strength)
        {
            character.ExceptionalStrength = percentile;
        }
        if (ability == Ability.Wisdom && character.SpellSlots[0][0] > 0)
        {
            character.SpellSlots[0][0] = 1;
            ClassStatistics.AddWisdomBonusSpells(character);
        }
        if (ability == Ability.Constitution)
        {
            SetHitPoints(character, increase
                ? Math.Max(character.MaximumHitPoints, HitPoints.Minimum(character))
                : Math.Min(character.MaximumHitPoints, HitPoints.Maximum(character)));
        }
    }

    /// <summary>Keep: the hit points without the Constitution bonus are worked out from the maximum.</summary>
    // DECIDED (user, 2026-12-29): OVL16.PAS:949-1180 leaves the rolled hit points (+$B1) as they were; the port follows the maximum, as
    // the Krynn games do.
    // SOURCE DEFECT: the thief skills are not worked out again for a new dexterity until the character joins a party or
    // trains. Kept.
    public static void Finish(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var classes = Math.Max(1, character.ClassLevels.Count(level => level > 0));
        character.RolledHitPoints = (byte)Math.Clamp(
            character.MaximumHitPoints - (HitPoints.ConstitutionAdjustment(character) / classes), 1, byte.MaxValue);
    }

    private static void SetHitPoints(PoolCharacter character, int maximum)
    {
        character.MaximumHitPoints = (byte)maximum;
        character.CurrentHitPoints = (byte)maximum;
    }
}
