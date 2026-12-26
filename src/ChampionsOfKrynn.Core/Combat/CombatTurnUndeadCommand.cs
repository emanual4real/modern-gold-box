using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTurnUndeadCommand
{
    // DECIDED (user, 2026-12-24, CB-2): DKK's table (DKK gdconsts.pas:240).
    // DECIDED (user, 2026-12-25): in CoK only, undead of level 12 (the Skeletal Dragons) stay immune, as in CoK's table
    // (gdconsts.pas:146); DKK's table turns them from column 8.
    private static readonly TurnUndeadTable ChampionsTable = TurnUndeadTable.Default.WithImmuneLevel(12);

    private readonly DiceRoller dice;
    private readonly TurnUndeadTable table;

    public CombatTurnUndeadCommand(
        IRandom random,
        TurnUndeadTable? table = null)
    {
        dice = new(random ?? throw new ArgumentNullException(nameof(random)));
        this.table = table ?? ChampionsTable;
    }

    /// <summary>combat.pas CombatMenu: the creature can turn undead, and has done so fewer times than there are undead.</summary>
    public static bool IsOffered(CombatantState combatant, int undeadCount)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return TurnUndeadRules.CanTurn(combatant.Character) &&
            combatant.TurnAttempts < undeadCount;
    }

    public CombatTurnResult Execute(
        CombatSession session,
        CombatantState cleric)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(cleric);
        if (!ReferenceEquals(session.Current, cleric) ||
            !TurnUndeadRules.CanTurn(cleric.Character))
        {
            throw new InvalidOperationException("Only a current cleric or paladin can turn undead.");
        }

        var host = new Host(session, cleric);
        // cbtacts.pas:690-692: "turns undead..." stays on the panel
        // through PauseOnly.
        host.Events.Add(new CombatCreatureMessageEvent(
            cleric.Character.Identity.Id,
            "turns undead..."));
        host.Events.Add(new CombatPauseEvent());
        cleric.TurnAttempts = unchecked((byte)(cleric.TurnAttempts + 1));
        var (roll, any) = TurnUndeadRules.Resolve(
            TurnUndeadRules.Column(cleric.Character, cleric.Character.Identity.Deity),
            table,
            dice,
            host);
        if (!any)
        {
            // Lines 729-730.
            // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1023-1095) in both games; CoK writes
            // 'Nothing Happens...' (cbtacts.pas:730).
            host.Events.Add(new CombatBottomLineEvent("nothing happens"));
        }
        cleric.EndActions();
        // Line 733.
        host.Events.Add(new CombatMessageWindowClearedEvent());
        return new(
            roll,
            host.Turned.Count + host.Destroyed.Count,
            any,
            host.Turned,
            host.Destroyed)
        {
            Events = host.Events,
        };
    }

    private sealed class Host(CombatSession session, CombatantState cleric) :
        ITurnUndeadHost<CombatantState>
    {
        public List<CombatEvent> Events { get; } = [];

        public List<CharacterId> Turned { get; } = [];

        public List<CharacterId> Destroyed { get; } = [];

        public IReadOnlyList<CombatantState> EnemiesInSight() =>
            session.GetEnemiesInSight(cleric.Character.Identity.Id);

        public int UndeadLevel(CombatantState creature) => creature.UndeadLevel;

        public void Turn(CombatantState target)
        {
            ShowTarget(target);
            // Line 711.
            if (session.PutOutOfPlayWithStatus(
                    target,
                    CreatureStatus.Running,
                    "is turned"))
            {
                target.Fleeing = true;
                target.Panicked = true;
                Turned.Add(target.Character.Identity.Id);
            }
            Events.AddRange(session.TakeEvents());
            Events.Add(new CombatMessageWindowClearedEvent());
        }

        public void Destroy(CombatantState target)
        {
            ShowTarget(target);
            // Lines 713-716: the message, CreatureDowned while the
            // target is still in play, then Gone and out of play.
            Events.Add(new CombatCreatureMessageEvent(
                target.Character.Identity.Id,
                // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1023-1095) in both games; CoK writes
                // 'Is destroyed' (cbtacts.pas:713).
                "is destroyed"));
            session.CreatureDowned(target);
            Events.AddRange(session.TakeEvents());
            target.Character.Status = CreatureStatus.Gone;
            target.Character.InPlay = false;
            target.Panicked = true;
            Destroyed.Add(target.Character.Identity.Id);
            Events.Add(new CombatMessageWindowClearedEvent());
        }

        // Lines 707-709: DisplayMapViewCentered, panelDirty := 1 and
        // CombatPrintCreatureInfo for the target.
        private void ShowTarget(CombatantState target) =>
            Events.Add(new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(target)));
    }
}
