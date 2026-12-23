using Krynn.Core.SavingThrows;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class AbilityEffectSpellService
{
    private readonly IRandom random;

    private readonly IRobeMoonSource? moon;

    public AbilityEffectSpellService(IRandom random, IRobeMoonSource? moon = null)
    {
        this.moon = moon;
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public bool ApplyEnlarge(
        Character caster,
        Character target,
        bool inCombat,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var definition = Definition(new(SpellKind.Enlarge));
        var (strength, exceptional) = CasterLevelRules.Calculate(
            caster,
            definition,
            usedItem: usedItem,
            moon: moon) switch
        {
            1 => ((byte)18, (byte)0),
            2 => ((byte)18, (byte)1),
            3 => ((byte)18, (byte)51),
            4 => ((byte)18, (byte)76),
            5 => ((byte)18, (byte)91),
            6 => ((byte)18, (byte)100),
            7 => ((byte)19, (byte)0),
            8 => ((byte)20, (byte)0),
            9 => ((byte)21, (byte)0),
            10 or 11 => ((byte)22, (byte)0),
            _ => ((byte)18, (byte)0),
        };
        var baseStrength = target.Abilities[Ability.Strength].Base;
        if (strength < baseStrength ||
            strength == baseStrength &&
            (strength != 18 ||
             exceptional <= target.Progression.BaseExceptionalStrength))
        {
            return false;
        }

        if (strength == baseStrength && strength != 18)
        {
            return false;
        }

        target.AddEffectWithLifecycle(new(
            KnownEffectIds.StrengthBonusTwelve,
            MagicSpellRules.CalculateSpellDuration(
                caster,
                definition,
                random,
                inCombat,
                usedItem: usedItem,
            moon: moon),
            EncodeStrength(strength, exceptional),
            1));
        new AbilityRecalculationService()
            .Recalculate(target, Ability.Strength);
        return true;
    }

    /// <summary>
    /// magic.pas:1952-1962 SpellGiantStrength on spellTargets[1], shared by
    /// camp and combat. Line 1957: AdjustForNewStrength(target, 21, 0,
    /// effStrength) (fxengine.pas:746-763) is True only when 21 is above
    /// the target's base Strength (excStr is 0, so the 18/xx clause never
    /// applies); the caller then prints 'is stronger' (line 1958). Line 1959
    /// adds effect 113 for RollDice(1, 4) * 10 + 40 minutes with onRemove
    /// True through the plain AddEffect (fxengine.pas:636-655: no handler,
    /// no condition 9, no first-copy replacement), whatever the answer;
    /// line 1960 runs RecalcAbility(target, 0).
    /// </summary>
    /// <returns>True when the source prints 'is stronger'.</returns>
    /// <remarks>
    /// SOURCE DEFECT: magic.pas:1954, 1959 and fxengine.pas:757-762: when
    /// the target's base Strength is already 21 or more, AdjustForNewStrength
    /// leaves effStrength unassigned and the effect stores whatever the
    /// uninitialized local held. C# requires a defined value, so the port
    /// stores StrengthModifier(21, 0) = 121 either way; RecalcAbility keeps
    /// the higher of that and the target's own Strength.
    /// </remarks>
    public bool ApplyGiantStrength(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var stronger = 21 > target.Abilities[Ability.Strength].Base;
        var duration = random.Next(1, 4) * 10 + 40;
        target.AddEffect(new(
            KnownEffectIds.GiantStrength,
            checked((ushort)duration),
            EncodeStrength(21, 0),
            1));
        new AbilityRecalculationService()
            .Recalculate(target, Ability.Strength);
        return stronger;
    }

    public bool ApplyReduce(Character target, Character? caster = null) =>
        TryApplyReduce(target, caster).Applied;

    public (bool Applied, SavingThrowResult SavingThrow) TryApplyReduce(
        Character target,
        Character? caster = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        // magic.pas:1290: curChar is the caster, the opposing creature for
        // effects 8/9/45/46.
        var savingThrow = new SavingThrowService(random, moon).Roll(
            target,
            4,
            0,
            caster);
        if (savingThrow.Saved ||
            !target.RemoveEffect(KnownEffectIds.StrengthBonusTwelve))
        {
            return (false, savingThrow);
        }

        new AbilityRecalculationService()
            .Recalculate(target, Ability.Strength);
        return (true, savingThrow);
    }

    public byte ApplyFriends(
        Character caster,
        Character target,
        bool inCombat,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var definition = Definition(new(SpellKind.Friends));
        var strength = checked((byte)(Roll(2, 4)));
        // fxengine.pas:1046-1048 (AddEffectWithMessage).
        target.RemoveFirstCopyIfTimed(KnownEffectIds.Friends);

        target.AddEffectWithLifecycle(new(
            KnownEffectIds.Friends,
            MagicSpellRules.CalculateSpellDuration(
                caster,
                definition,
                random,
                inCombat,
                usedItem: usedItem,
            moon: moon),
            strength,
            1));
        new AbilityRecalculationService()
            .Recalculate(target, Ability.Charisma);
        return strength;
    }

    /// <summary>
    /// magic.pas:1515-1554 SpellStrength on spellTargets[1], shared by camp
    /// and combat: the target's class hit die (1d4 mage, 1d6 cleric or
    /// thief, 1d8 fighter, the last that applies) is added to its current
    /// Strength (before 2026-12-17 the camp port added it to the base);
    /// above 18 a fighter, knight or ranger turns each point
    /// over into 10% of exceptional Strength (up to 100), others stop at
    /// 18. When AdjustForNewStrength (fxengine.pas:746-763) accepts the
    /// result, effect 38 is added at strength die + 100 for
    /// CalcSpellDuration(35) with onRemove True, then RecalcAbility. No
    /// message.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: magic.pas:1526-1537 leaves the die (hd) unassigned
    /// when the target has none of those classes, so the spell adds
    /// whatever the uninitialized local held. C# requires a defined value:
    /// the port refuses the spell for such a target
    /// (<see cref="StrengthSpellOutcome.NoHitDie"/>).
    /// </remarks>
    public StrengthSpellOutcome ApplyStrength(
        Character caster,
        Character target,
        bool inCombat,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var dice = 0;
        if (HasActiveLevel(target, CharacterClass.Mage))
        {
            dice = random.Next(1, 4);
        }
        if (HasActiveLevel(target, CharacterClass.Cleric) ||
            HasActiveLevel(target, CharacterClass.Thief))
        {
            dice = random.Next(1, 6);
        }
        if (HasActiveLevel(target, CharacterClass.Fighter))
        {
            dice = random.Next(1, 8);
        }
        if (dice == 0)
        {
            return StrengthSpellOutcome.NoHitDie;
        }

        // magic.pas:1536 adds the die to the current Strength (stats.cur);
        // AdjustForNewStrength compares the result with the base.
        var strength = target.Abilities[Ability.Strength].Current + dice;
        var exceptional = 0;
        var warrior = HasActiveLevel(target, CharacterClass.Fighter) ||
            HasActiveLevel(target, CharacterClass.Knight) ||
            HasActiveLevel(target, CharacterClass.Ranger);
        if (strength > 18)
        {
            if (warrior)
            {
                exceptional = Math.Min(
                    100,
                    target.Progression.ExceptionalStrength +
                    (strength - 18) * 10);
            }
            strength = 18;
        }

        var improves =
            strength > target.Abilities[Ability.Strength].Base ||
            strength == 18 &&
            exceptional > target.Progression.BaseExceptionalStrength;
        if (!improves)
        {
            return StrengthSpellOutcome.Unchanged;
        }

        target.AddEffect(new(
            KnownEffectIds.StrengthBonus,
            MagicSpellRules.CalculateSpellDuration(
                caster,
                Definition(new(SpellKind.Strength)),
                random,
                inCombat,
                usedItem: usedItem,
            moon: moon),
            checked((byte)(dice + 100)),
            1));
        new StrengthRecalculationService().Recalculate(target);
        return StrengthSpellOutcome.Applied;
    }

    private static bool HasActiveLevel(
        Character character,
        CharacterClass characterClass)
    {
        var index = (int)characterClass;
        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        return character.Progression.ClassLevels[index] > 0;
    }

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total += random.Next(1, sides);
        }
        return total;
    }

    private static SpellDefinition Definition(SpellId spell) =>
        KnownSpellDefinitions.All.Single(candidate => candidate.Id == spell);

    public static byte EncodeStrength(byte strength, byte exceptional) =>
        strength == 18
            ? checked((byte)(exceptional + 1))
            : checked((byte)(strength + 100));
}

/// <summary>What <see cref="AbilityEffectSpellService.ApplyStrength"/> did.</summary>
public enum StrengthSpellOutcome
{
    /// <summary>The Strength effect was added.</summary>
    Applied,

    /// <summary>AdjustForNewStrength refused: no effect.</summary>
    Unchanged,

    /// <summary>The target has no class with a Strength hit die.</summary>
    NoHitDie,
}
