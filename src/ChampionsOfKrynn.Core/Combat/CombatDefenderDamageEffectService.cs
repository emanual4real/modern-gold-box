using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatDefenderDamageEffectService
{
    private readonly IRandom random;

    public CombatDefenderDamageEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public int Apply(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        foreach (var effectId in
                 CombatEffectConditionService.GetEffectIds(5))
        {
            if (!defender.Character.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.CancelDamage)
            {
                damage = CombatDamageService.NullifyAttack(
                    damage,
                    0,
                    0);
            }
            else if (effectId == KnownEffectIds.MirrorImage)
            {
                if (TryMirrorImage(defender))
                {
                    damage = 0;
                }
            }
            else if (effectId ==
                     KnownEffectIds.ProtectionFromNormalMissiles &&
                attacker.PrimaryWeapon is { Ranged: true })
            {
                damage = 0;
            }
            else if (effectId == KnownEffectIds.HalfSlashPierce)
            {
                var defenseFlags =
                    attacker.PrimaryWeapon?.DefenseFlags ?? 0;
                if (defenseFlags == 0 ||
                    (defenseFlags & 0x01) != 0)
                {
                    damage >>= 1;
                }
            }
            else if (effectId == KnownEffectIds.HalfPierceBash)
            {
                if (((attacker.PrimaryWeapon?.DefenseFlags ?? 0) & 0x81) != 0)
                {
                    damage >>= 1;
                }
            }
            else if (effectId == KnownEffectIds.NeedMagicWeapon &&
                NeedsMagicWeapon(attacker))
            {
                damage = 0;
            }
            else if (effectId == KnownEffectIds.HolyWater)
            {
                damage = ApplyHolyWater(attacker, defender, damage);
            }
            else if (effectId == KnownEffectIds.ZapAttacker &&
                CombatGeometry.ChebyshevDistance(
                    attacker.Position,
                    defender.Position) < 2)
            {
                CombatDamageService.Apply(
                    attacker,
                    unchecked((byte)(damage * 2)));
                session.ResolveHitPointZeroEffects(attacker);
            }
        }

        return damage;
    }

    private bool TryMirrorImage(CombatantState defender)
    {
        var image = defender.Character.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.MirrorImage);
        if (image is null ||
            random.Next(1, (image.Strength >> 4) + 1) <= 1)
        {
            return false;
        }

        defender.Character.TryDecrementEffectStrength(
            KnownEffectIds.MirrorImage);
        return true;
    }

    private static bool NeedsMagicWeapon(CombatantState attacker)
    {
        var monsterExempt =
            attacker.Character.Identity.Race == Race.Monster &&
            attacker.Character.Progression.HighestLevel >= 4;
        var magicWeapon = attacker.PrimaryWeapon is { Plus: > 0 };
        return !monsterExempt && !magicWeapon;
    }

    private int ApplyHolyWater(
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        if (!attacker.Character.Inventory.Any(item =>
                item.Equipped &&
                item.Type == KnownItemTypes.HolyWaterVial))
        {
            return damage;
        }

        return random.Next(1, 6) + 1;
    }
}
