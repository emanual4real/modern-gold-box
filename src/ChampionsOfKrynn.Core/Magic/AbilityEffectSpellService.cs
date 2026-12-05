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
        var existing = target.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.Friends &&
            effect.Duration > 0);
        if (existing is not null)
        {
            target.RemoveEffect(KnownEffectIds.Friends, existing);
        }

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
