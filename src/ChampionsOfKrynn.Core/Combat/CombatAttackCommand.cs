using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAttackCommand
{
    private readonly IRandom random;

    public CombatAttackCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        return ExecuteSingle(session, attacker, defender, damage, consumeActions: true);
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        ValidateAttack(session, attacker, defender);
        var attacks = 0;
        var hits = 0;
        var damageRolled = 0;
        var damageApplied = 0;
        var lastAttackRoll = 0;
        var defenderStatus = defender.Character.Status;
        var overkill = defender.Overkill;
        for (var attack = 0; attack < profile.Attacks && defender.IsInPlay; attack++)
        {
            lastAttackRoll = random.Next(1, 20);
            attacks++;
            if (!RollHits(lastAttackRoll, attacker, defender))
            {
                continue;
            }

            var damage = Math.Max(
                0,
                Roll(profile.DamageDice, profile.DamageSides) + profile.DamageModifier);
            hits++;
            damageRolled += damage;
            damageApplied += ApplyDamage(defender, damage);
            defenderStatus = defender.Character.Status;
            overkill = defender.Overkill;
        }

        attacker.Target = defender.Character.Identity.Id;
        attacker.MadeAttack = true;
        attacker.Initiative = 0;
        attacker.Movement = 0;
        attacker.QueuedSpell = null;
        return new(
            hits > 0,
            lastAttackRoll,
            damageRolled,
            damageApplied,
            defenderStatus,
            overkill,
            attacks,
            hits);
    }

    private CombatAttackResult ExecuteSingle(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        bool consumeActions)
    {
        ValidateAttack(session, attacker, defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(damage, byte.MaxValue);
        var roll = random.Next(1, 20);
        var hit = RollHits(roll, attacker, defender);
        if (consumeActions)
        {
            attacker.Initiative = 0;
            attacker.Movement = 0;
            attacker.QueuedSpell = null;
        }

        if (!hit)
        {
            return new(
                false,
                roll,
                damage,
                0,
                defender.Character.Status,
                defender.Overkill,
                Hits: 0);
        }

        var applied = ApplyDamage(defender, damage);
        attacker.Target = defender.Character.Identity.Id;
        attacker.MadeAttack = true;
        return new(
            true,
            roll,
            damage,
            applied,
            defender.Character.Status,
            defender.Overkill,
            Hits: 1);
    }

    private static void ValidateAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (!ReferenceEquals(session.Current, attacker))
        {
            throw new InvalidOperationException("Only the current combatant can attack.");
        }

        if (session.CanTarget(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id) == false ||
            !IsAdjacent(attacker.Position, defender.Position))
        {
            throw new InvalidOperationException("The defender is not a valid melee target.");
        }
    }

    private static bool RollHits(
        int roll,
        CombatantState attacker,
        CombatantState defender) =>
        roll == 20 ||
        roll > 1 &&
        roll >= attacker.Character.Progression.BaseThac0 -
            defender.Character.Progression.BaseArmorClass;

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total = checked(total + random.Next(1, sides));
        }

        return total;
    }

    private static int ApplyDamage(CombatantState defender, int damage)
    {
        var hitPoints = defender.Character.CurrentHitPoints;
        var applied = Math.Min(hitPoints, damage);
        var excess = damage - applied;
        if (excess > 9 ||
            hitPoints == damage &&
            defender.Character.Status == CreatureStatus.Animated)
        {
            defender.Character.Status = CreatureStatus.Dead;
            defender.Overkill = 0;
        }
        else if (excess > 0)
        {
            defender.Character.Status = CreatureStatus.Dying;
            defender.Overkill = checked((byte)excess);
        }
        else if (hitPoints == damage)
        {
            defender.Character.Status = CreatureStatus.Unconscious;
            defender.Overkill = 0;
        }

        if (defender.Character.Status is not (
            CreatureStatus.Okay or CreatureStatus.Animated))
        {
            defender.Character.InPlay = false;
            defender.Character.CurrentHitPoints = 0;
            defender.Initiative = 0;
        }
        else
        {
            defender.Character.CurrentHitPoints =
                checked((byte)(hitPoints - applied));
        }

        return applied;
    }

    private static bool IsAdjacent(CombatPosition first, CombatPosition second) =>
        Math.Max(
            Math.Abs(first.X - second.X),
            Math.Abs(first.Y - second.Y)) == 1;
}
