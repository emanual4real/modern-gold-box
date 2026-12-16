using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class AbilityEffectSpellService
{
    private readonly IRandom random;

    public AbilityEffectSpellService(IRandom random)
    {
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
        var definition = Definition(new(12));
        var (strength, exceptional) = CasterLevelRules.Calculate(
            caster,
            definition,
            usedItem: usedItem) switch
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
                usedItem: usedItem),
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

    public bool ApplyReduce(Character target) =>
        TryApplyReduce(target).Applied;

    public (bool Applied, SavingThrowResult SavingThrow) TryApplyReduce(
        Character target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var savingThrow = new SavingThrowService(random).Roll(target, 4);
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
        var definition = Definition(new(14));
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
                usedItem: usedItem),
            strength,
            1));
        new AbilityRecalculationService()
            .Recalculate(target, Ability.Charisma);
        return strength;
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
