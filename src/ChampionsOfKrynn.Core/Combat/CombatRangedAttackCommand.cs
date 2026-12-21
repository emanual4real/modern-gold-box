using ChampionsOfKrynn.Core.Items;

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
        // cbtacts.pas:921: MakeAttack attacks while curAtt[1] or curAtt[2]
        // is nonzero.
        if ((weapon.ConsumesAmmunition && ammunition is not { Quantity: > 0 }) ||
            (attacksRemaining == 0 && attacker.GetAttacksRemaining(2) == 0))
        {
            throw new InvalidOperationException("No ranged attacks or ammunition remain.");
        }

        // The profile's count only caps the phase-1 swings, so it stays
        // valid when just phase 2 is left.
        var profile = weapon.ToAttackProfile(
            (byte)Math.Max((int)attackCount, 1));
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
                weapon.Throwable,
            // cbtacts.pas:916 passes that item to AnimateMissile: an
            // arrow or quarrel, or the thrown weapon itself.
            missileType: ammunition?.Type ??
                (weapon.ConsumesAmmunition || weapon.Throwable
                    ? weapon.ItemType
                    : null),
            // effhndlr.pas:1223-1232 FindDamagingWeapon: the fired or
            // thrown item, else the readied weapon, whose plus
            // EffProtNormalMissiles tests (lines 1234-1238).
            damagingItemPlus: ammunition?.Plus);

        // cbtacts.pas:925-947: MakeAttack spends the damaging item it was
        // given (FindDamagingRangedWeapon), whether arrows, quarrels or the
        // thrown weapon itself; a sling ($0A) passes none. Only the
        // phase-1 swings are spent (Dec(quantity, attacksMade[1]), line
        // 926), though RollAttacks also swings phase 2.
        var consumed = ammunition is { Quantity: > 0 }
            ? result.PhaseOneAttacksAttempted
            : 0;
        var removed = ammunition is not null &&
            session.SpendRangedItem(
                attacker,
                ammunition,
                result.PhaseOneAttacksAttempted);
        return new(
            result,
            line.DoubledDistance,
            penalty,
            consumed,
            ItemRemoved: removed);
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
