using Krynn.Core.Characters;
using Krynn.Core.Deities;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTurnUndeadCommand
{
    private readonly IRandom random;
    private readonly ITurnUndeadTable table;

    public CombatTurnUndeadCommand(
        IRandom random,
        ITurnUndeadTable? table = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.table = table ?? new SourceTurnUndeadTable();
    }

    public CombatTurnResult Execute(
        CombatSession session,
        CombatantState cleric)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(cleric);
        if (!HasClericLevel(cleric))
        {
            throw new InvalidOperationException("Only a current or active former cleric can turn undead.");
        }

        // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        var turningLevel = (int)cleric.Character.Progression.ClassLevels[(int)CharacterClass.Cleric];
        if (DeityRules.TurnsUndeadBetter(cleric.Character.Identity.Deity))
        {
            turningLevel += 2;
        }

        return Execute(session, cleric, turningLevel);
    }

    public CombatTurnResult Execute(
        CombatSession session,
        CombatantState cleric,
        int turningLevel)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(cleric);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(turningLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(turningLevel, 13);
        if (!ReferenceEquals(session.Current, cleric) ||
            !HasClericLevel(cleric))
        {
            throw new InvalidOperationException("Only a current or active former cleric can turn undead.");
        }

        var events = new List<CombatEvent>
        {
            // cbtacts.pas:690-692: "turns undead..." stays on the panel
            // through PauseOnly.
            new CombatCreatureMessageEvent(
                cleric.Character.Identity.Id,
                "turns undead..."),
            new CombatPauseEvent(),
        };
        cleric.TurnAttempts = unchecked((byte)(cleric.TurnAttempts + 1));
        var affectedLeft = random.Next(1, 12);
        var roll = random.Next(1, 20);
        var affected = 0;
        var minimumLeft = 6;
        var levelCap = 13;
        var turned = new List<CharacterId>();
        var destroyed = new List<CharacterId>();
        // Line 692.
        var turnedAny = false;
        while (affectedLeft > 0)
        {
            var target = session.Combatants
                .Where(candidate =>
                    candidate.Side != cleric.Side &&
                    candidate.IsInPlay &&
                    !candidate.Panicked &&
                    candidate.UndeadLevel > 0 &&
                    candidate.UndeadLevel <= levelCap)
                .OrderByDescending(candidate => candidate.UndeadLevel)
                .FirstOrDefault();
            if (target is null)
            {
                break;
            }

            var requirement = table.GetRequirement(target.UndeadLevel, turningLevel);
            if (roll < Math.Abs(requirement))
            {
                levelCap = Math.Max(0, target.UndeadLevel - 1);
                continue;
            }

            // Line 706: set before PutOutOfPlayWithStatus, so a target it
            // refuses still counts.
            turnedAny = true;
            // Lines 707-709: DisplayMapViewCentered, panelDirty := 1 and
            // CombatPrintCreatureInfo for the target.
            events.Add(new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(target)));
            if (requirement > 0)
            {
                // Line 711.
                if (session.PutOutOfPlayWithStatus(
                        target,
                        CreatureStatus.Running,
                        "is turned"))
                {
                    target.Fleeing = true;
                    target.Panicked = true;
                    turned.Add(target.Character.Identity.Id);
                    affected++;
                }
                events.AddRange(session.TakeEvents());
            }
            else
            {
                // Lines 713-716: the message, CreatureDowned while the
                // target is still in play, then Gone and out of play.
                events.Add(new CombatCreatureMessageEvent(
                    target.Character.Identity.Id,
                    "Is destroyed"));
                session.CreatureDowned(target);
                events.AddRange(session.TakeEvents());
                target.Character.Status = CreatureStatus.Gone;
                target.Character.InPlay = false;
                target.Panicked = true;
                destroyed.Add(target.Character.Identity.Id);
                affected++;
            }

            if (minimumLeft > 0)
            {
                minimumLeft--;
            }

            affectedLeft--;
            if (affectedLeft == 0 && minimumLeft > 0 && requirement < 0)
            {
                affectedLeft++;
            }
            // Line 725.
            events.Add(new CombatMessageWindowClearedEvent());
        }

        if (!turnedAny)
        {
            // Lines 729-730.
            events.Add(new CombatBottomLineEvent("Nothing Happens..."));
        }
        cleric.EndActions();
        // Line 733.
        events.Add(new CombatMessageWindowClearedEvent());
        return new(
            roll,
            affected,
            turnedAny,
            turned,
            destroyed)
        {
            Events = events,
        };
    }

    private static bool HasClericLevel(CombatantState cleric)
    {
        var progression = cleric.Character.Progression;
        var clericIndex = (int)CharacterClass.Cleric;
        // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        return progression.ClassLevels[clericIndex] > 0;
    }
}
