using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatRangedAttackCommand
{
    private readonly CombatAttackCommand attack;

    public CombatRangedAttackCommand(CombatAttackCommand attack)
    {
        this.attack = attack ?? throw new ArgumentNullException(nameof(attack));
    }

    public CombatRangedAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        Item? ammunition = null,
        bool allowSameSide = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (!ReferenceEquals(session.Current, attacker))
        {
            throw new InvalidOperationException("Only the current combatant can attack.");
        }

        var weapon = attacker.PrimaryWeapon ??
            throw new InvalidOperationException("The combatant has no configured primary weapon.");
        if (!weapon.Ranged)
        {
            throw new InvalidOperationException("The configured primary weapon is not ranged.");
        }

        var line = session.WalkLine(
            attacker.Character.Identity.Id,
            defender.Position,
            weapon.Range);
        if (!line.Reached)
        {
            throw new InvalidOperationException("The target is out of range or line of sight.");
        }

        // cbtacts.pas:1546-1573 ConfirmAttackTarget: once CheckAttackAlly
        // consents, MakeAttack strikes the ally with the ranged weapon too.
        if (!session.CanTarget(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                allowSameSide))
        {
            throw new InvalidOperationException("The defender is not a valid ranged target.");
        }

        var attacksRemaining = attacker.GetAttacksRemaining(1);
        var attackCount = weapon.ConsumesAmmunition
            ? Math.Min(attacksRemaining, ammunition?.Quantity ?? 0)
            : attacksRemaining;
        if (attackCount == 0)
        {
            throw new InvalidOperationException("No ranged attacks or ammunition remain.");
        }

        var avoided = defender.Character.HasEffect(
            KnownEffectIds.ProtectionFromNormalMissiles) &&
            weapon.Plus == 0 &&
            line.DoubledDistance > 2;
        if (avoided)
        {
            var avoidedConsumed = ammunition is { Quantity: > 0 }
                ? attackCount
                : 0;
            var avoidedRemoved = ammunition is not null &&
                session.SpendRangedItem(attacker, ammunition, attackCount);
            var missed = new CombatAttackResult(
                false,
                1,
                0,
                0,
                defender.Character.Status,
                defender.Overkill,
                AttacksAttempted: attackCount,
                Hits: 0);
            return new(
                missed,
                line.DoubledDistance,
                RangePenalty(line.DoubledDistance, weapon.Range),
                avoidedConsumed,
                MissedViaAvoidance: true,
                ItemRemoved: avoidedRemoved);
        }

        var profile = weapon.ToAttackProfile((byte)attackCount);
        var penalty = RangePenalty(line.DoubledDistance, weapon.Range);
        var result = attack.ExecuteRanged(
            session,
            attacker,
            defender,
            profile,
            penalty,
            allowSameSide,
            // cbtacts.pas:915-916: MakeAttack flies the weapon's missile
            // only when FindDamagingRangedWeapon found an item; a sling
            // (properties $0A) fires with none, so only its type 28/29
            // missile flies (lines 917-919).
            missile: ammunition is not null ||
                weapon.ConsumesAmmunition ||
                weapon.Throwable);

        // cbtacts.pas:925-947: MakeAttack spends the damaging item it was
        // given (FindDamagingRangedWeapon), whether arrows, quarrels or the
        // thrown weapon itself; a sling ($0A) passes none.
        var consumed = ammunition is { Quantity: > 0 }
            ? result.AttacksAttempted
            : 0;
        var removed = ammunition is not null &&
            session.SpendRangedItem(
                attacker,
                ammunition,
                result.AttacksAttempted);
        return new(
            result,
            line.DoubledDistance,
            penalty,
            consumed,
            ItemRemoved: removed);
    }

    public static bool AvoidMissile(
        CombatantState attacker,
        CombatantState defender,
        int d100,
        byte chance)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentOutOfRangeException.ThrowIfNegative(d100);
        if (attacker.PrimaryWeapon is null)
        {
            return false;
        }

        var doubledDistance = 2 * CombatGeometry.ChebyshevDistance(
            attacker.Position,
            defender.Position);
        return doubledDistance > 2 &&
            d100 <= chance;
    }

    public static int RangePenalty(int doubledDistance, byte range)
    {
        var distance = (doubledDistance + 1) / 2;
        var band = (range - 1) / 3;
        var remainder = distance - band;
        var penalty = 0;
        if (remainder > 0)
        {
            penalty += 2;
            remainder -= band;
        }

        if (remainder > 0)
        {
            penalty += 3;
        }

        return penalty;
    }
}
