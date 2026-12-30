using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The verdict on a fight, built up one party member at a time: CoK and DKK postcbt.pas:DetermineCombatResults (CoK 153-207,
/// DKK 140-200) and Pool of Radiance's OVL05.PAS:188-240, SettleBattleOutcome.
/// </summary>
public sealed class AfterCombatTally
{
    private const byte NonPlayer = 0x80;

    /// <param name="duel">The fight is a duel: the party cannot be defeated.</param>
    /// <param name="reviveZone">The zone brings the fallen back.</param>
    /// <param name="anyoneAlive">Someone in the fight can still come back (<see cref="AfterCombatRules.IsAlive"/>).</param>
    /// <param name="anyoneRunning">A party member is running.</param>
    public AfterCombatTally(bool duel, bool reviveZone, bool anyoneAlive, bool anyoneRunning)
    {
        Defeated = !duel && !(reviveZone && anyoneAlive);
        Fled = anyoneRunning;
    }

    public bool Fled { get; private set; }

    public bool Defeated { get; private set; }

    public bool Won { get; private set; }

    /// <param name="onPartySide">The member fights for the party.</param>
    public void Count(CreatureStatus status, bool onPartySide, byte npc)
    {
        if (status is CreatureStatus.Running or CreatureStatus.Animated or CreatureStatus.Okay && onPartySide && npc < NonPlayer)
        {
            Defeated = false;
        }

        if (status is CreatureStatus.Animated or CreatureStatus.Okay)
        {
            Won = true;
            Fled = false;
        }
    }
}

/// <summary>The rules every game settles the combatants of a fight by.</summary>
public static class AftermathRules
{
    /// <summary>
    /// A member of a party that was neither defeated nor fled: a runner returns, an unconscious member with hit points gets up,
    /// and a dying one becomes unconscious; in a revive zone the dying and unconscious return with 1 hit point.
    /// </summary>
    public static void RestoreSurvivor(IHealable member, bool reviveZone)
    {
        ArgumentNullException.ThrowIfNull(member);
        switch (member.Status)
        {
            case CreatureStatus.Running:
            case CreatureStatus.Unconscious when member.HitPoints > 0:
                break;
            case CreatureStatus.Dying or CreatureStatus.Unconscious when reviveZone:
                member.HitPoints = 1;
                break;
            case CreatureStatus.Dying:
                member.Status = CreatureStatus.Unconscious;
                return;
            default:
                return;
        }

        member.Status = CreatureStatus.Okay;
        member.InPlay = true;
    }

    /// <summary>
    /// postcbt.pas:PostCombatCreatureCleanup (CoK 523-556, DKK 486-518) and Pool of Radiance's OVL05.PAS:560-591, over the creatures that leave the party's list: those not
    /// in play count as defeated, the first one's state sets the first-monster-down flag, and a runner makes "one got away".
    /// </summary>
    public static (int Defeated, bool FirstDown, bool AnyRunning) CountRemoved(IEnumerable<(CreatureStatus Status, bool InPlay)> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        var creatures = removed.ToList();
        return (
            creatures.Count(creature => !creature.InPlay),
            creatures.Count > 0 && !creatures[0].InPlay,
            creatures.Any(creature => creature.Status == CreatureStatus.Running));
    }
}
