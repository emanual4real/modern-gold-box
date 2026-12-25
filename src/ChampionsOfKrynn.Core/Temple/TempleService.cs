using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Temple;

public sealed class TempleService
{
    private static readonly EffectId[] DiseaseEffects =
    [
        new(EffectKind.Helpless),
        KnownEffectIds.Diseased,
        KnownEffectIds.DiseaseStrength,
        KnownEffectIds.DiseaseHitPoints,
        new(EffectKind.FireShieldHot),
        new(EffectKind.CombatBonus),
    ];

    private readonly IRandom random;
    private readonly DiceRoller dice;

    public TempleService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        dice = new(this.random);
    }

    public TempleServiceResult Execute(
        Character character,
        TempleServiceKind service,
        Money pool,
        bool acceptPayment,
        bool acceptCureWithoutCondition)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);

        var cost = CostInSteel(service);
        if (!HasTreatableCondition(character, service) &&
            !acceptCureWithoutCondition)
        {
            return new(
                TempleServiceOutcome.ConfirmationRequired,
                pool,
                cost,
                false,
                0);
        }

        if (!acceptPayment)
        {
            return new(
                TempleServiceOutcome.PaymentDeclined,
                pool,
                cost,
                false,
                0);
        }

        var characterValue = MoneyRules.CoinValueInSteel(character.Money);
        long poolValue = 0;
        var paidFromPool = false;
        if (characterValue < cost)
        {
            poolValue = MoneyRules.CoinValueInSteel(pool);
            if (poolValue < cost)
            {
                return new(
                    TempleServiceOutcome.InsufficientFunds,
                    pool,
                    cost,
                    false,
                    0);
            }

            paidFromPool = true;
        }

        if (service == TempleServiceKind.CureDisease)
        {
            foreach (var item in character.Inventory.Where(item => item.Equipped))
                EquipmentItemEffect.ReadVariant(item);
        }

        if (paidFromPool)
            pool = MoneyRules.CoinsInSteel(
                pool,
                unchecked((ushort)(poolValue - cost)));
        else
            MoneyRules.SetCharacterMoney(
                character,
                MoneyRules.CoinsInSteel(
                    character.Money,
                    unchecked((ushort)(characterValue - cost))));

        var outcome = Apply(character, service, out var healingAmount);
        return new(outcome, pool, cost, paidFromPool, healingAmount);
    }

    private TempleServiceOutcome Apply(
        Character character,
        TempleServiceKind service,
        out int healingAmount)
    {
        healingAmount = 0;
        switch (service)
        {
            case TempleServiceKind.CureBlindness:
                return character.RemoveEffect(KnownEffectIds.Blind)
                    ? TempleServiceOutcome.Applied
                    : TempleServiceOutcome.NoEffect;

            case TempleServiceKind.CureDisease:
                using (character.LockEffects())
                {
                    foreach (var effect in DiseaseEffects)
                    {
                        DiseaseEffectHandler.Remove(character, effect, effectLocked: true);
                    }
                }

                new StrengthRecalculationService().Recalculate(character);
                return TempleServiceOutcome.PartiallyApplied;

            case TempleServiceKind.CureLightWounds:
                healingAmount = RollDice(1, 8);
                break;

            case TempleServiceKind.CureSeriousWounds:
                healingAmount = RollDice(2, 8) + 1;
                break;

            case TempleServiceKind.CureCriticalWounds:
                healingAmount = RollDice(3, 8) + 3;
                break;

            case TempleServiceKind.Heal:
                var remainder = RollDice(1, 4);
                healingAmount = character.CurrentHitPoints + remainder >
                    character.MaximumHitPoints
                    ? 0
                    : character.MaximumHitPoints -
                        character.CurrentHitPoints -
                        remainder;
                NoncombatHitPointRestoration.Restore(character, healingAmount);
                character.RemoveEffect(KnownEffectIds.Blind);
                foreach (var effect in DiseaseEffects)
                {
                    DiseaseEffectHandler.Remove(character, effect, effectLocked: false);
                }

                character.RemoveEffect(KnownEffectIds.Feebleminded);
                new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);
                new AbilityRecalculationService().Recalculate(character, Ability.Wisdom);
                return TempleServiceOutcome.PartiallyApplied;

            case TempleServiceKind.NeutralizePoison:
                if (!character.HasEffect(KnownEffectIds.Poisoned))
                {
                    return TempleServiceOutcome.NoEffect;
                }

                if (character.CurrentHitPoints == 0)
                {
                    character.CurrentHitPoints = 1;
                }

                using (character.LockEffects())
                {
                    character.RemoveEffect(KnownEffectIds.Poisoned);
                    character.RemoveEffect(KnownEffectIds.SlowPoison);
                    character.RemoveEffect(KnownEffectIds.PoisonDamage);
                }
                character.InPlay = true;
                character.Status = CreatureStatus.Okay;
                return TempleServiceOutcome.Applied;

            case TempleServiceKind.RaiseDead:
                return RaiseDead(character);

            case TempleServiceKind.RemoveCurse:
                var removeCurse = new RemoveCurseService().Remove(character);
                if (removeCurse.EffectRemoved)
                {
                    return TempleServiceOutcome.Applied;
                }

                if (removeCurse.ItemsUnequipped == 0)
                {
                    return TempleServiceOutcome.NoEffect;
                }

                return TempleServiceOutcome.PartiallyApplied;

            case TempleServiceKind.StoneToFlesh:
                if (character.Status != CreatureStatus.Stoned)
                {
                    return TempleServiceOutcome.NoEffect;
                }

                character.Status = CreatureStatus.Okay;
                character.InPlay = true;
                character.CurrentHitPoints = 1;
                return TempleServiceOutcome.Applied;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(service),
                    service,
                    "Unknown temple service.");
        }

        return NoncombatHitPointRestoration.Restore(character, healingAmount)
            ? TempleServiceOutcome.Applied
            : TempleServiceOutcome.NoEffect;
    }

    /// <summary>temple.pas:RaiseDead; the camp's Fix raises a member the same way.</summary>
    public static TempleServiceOutcome RaiseDead(Character character)
    {
        var wasDead = character.Status is
            CreatureStatus.Dead or CreatureStatus.Animated;
        var cannotRaise = character.Identity.Race < Race.HalfElf;
        if (!wasDead || cannotRaise)
        {
            return TempleServiceOutcome.NoEffect;
        }

        using (character.LockEffects())
        {
            character.RemoveEffect(KnownEffectIds.Animated);
            character.RemoveEffect(KnownEffectIds.Poisoned);
        }
        character.CurrentHitPoints = 1;
        character.Status = CreatureStatus.Okay;
        character.InPlay = true;

        var constitution = character.Abilities[Ability.Constitution];
        if (constitution.Current > 0)
        {
            constitution = constitution.With(_w => {
                _w.Current = checked((byte)(constitution.Current - 1));
             });
            character.Abilities[Ability.Constitution] = constitution;
        }

        var hitPointLoss = character.MaximumHitPoints >
            character.Progression.RolledHitPoints
                ? character.MaximumHitPoints -
                    character.Progression.RolledHitPoints
                : 0;
        if (constitution.Current < 14)
        {
            return TempleServiceOutcome.Applied;
        }

        byte hitPointBonus = 0;
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            var bonus = classIndex == (int)CharacterClass.Fighter
                ? (constitution.Current - 14) * level
                : constitution.Current > 15
                    ? level * 2
                    : level;
            hitPointBonus = unchecked(
                (byte)(hitPointBonus + bonus));
        }

        if (hitPointBonus > 0)
        {
            hitPointLoss /= hitPointBonus;
        }

        var fighterLevel = character.Progression.ClassLevels[
            (int)CharacterClass.Fighter];
        if (constitution.Current < 17 ||
            // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
            fighterLevel > 0)
        {
            character.MaximumHitPoints = checked(
                (byte)(character.MaximumHitPoints - hitPointLoss));
        }

        return TempleServiceOutcome.Applied;
    }

    /// <summary>
    /// True when the character has what the cure treats, so the temple does
    /// not first ask whether to cast it anyway (temple.pas:CureBlindness,
    /// CureDisease, RaiseDead, NeutralizePoison, RemoveCurse and
    /// StoneToFlesh). The wound cures never ask.
    /// </summary>
    public static bool HasTreatableCondition(
        Character character,
        TempleServiceKind service)
    {
        ArgumentNullException.ThrowIfNull(character);
        return service switch
        {
            TempleServiceKind.CureBlindness =>
                character.HasEffect(KnownEffectIds.Blind),
            TempleServiceKind.CureDisease =>
                DiseaseEffects.Any(character.HasEffect),
            TempleServiceKind.NeutralizePoison =>
                character.HasEffect(KnownEffectIds.Poisoned),
            TempleServiceKind.RaiseDead =>
                (character.Status is CreatureStatus.Dead or
                    CreatureStatus.Animated) &&
                character.Identity.Race >= Race.HalfElf,
            TempleServiceKind.RemoveCurse =>
                character.HasEffect(KnownEffectIds.Cursed) ||
                character.Inventory.Any(item => item.Cursed),
            TempleServiceKind.StoneToFlesh =>
                character.Status == CreatureStatus.Stoned,
            TempleServiceKind.CureLightWounds or
            TempleServiceKind.CureSeriousWounds or
            TempleServiceKind.CureCriticalWounds or
            TempleServiceKind.Heal => true,
            _ => throw new ArgumentOutOfRangeException(
                nameof(service),
                service,
                "Unknown temple service."),
        };
    }

    /// <summary>The price in steel (temple.pas, the ConfirmCureCost calls).</summary>
    public static long CostInSteel(TempleServiceKind service) =>
        service switch
        {
            TempleServiceKind.CureBlindness => 500,
            TempleServiceKind.CureDisease => 500,
            TempleServiceKind.CureLightWounds => 50,
            TempleServiceKind.CureSeriousWounds => 175,
            TempleServiceKind.CureCriticalWounds => 300,
            TempleServiceKind.Heal => 2_500,
            TempleServiceKind.NeutralizePoison => 500,
            TempleServiceKind.RaiseDead => 2_750,
            TempleServiceKind.RemoveCurse => 1_750,
            TempleServiceKind.StoneToFlesh => 1_000,
            _ => throw new ArgumentOutOfRangeException(
                nameof(service),
                service,
                "Unknown temple service."),
        };

    private int RollDice(int count, int sides) =>
        dice.Roll(
            checked((byte)count),
            checked((byte)sides));
}
