using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// fxengine.pas:230-243 YellTaunt in combat: each creature the kender
/// taunts gets effect 91 through AddEffectWithMessage, which prints
/// "wants to kill" and the yeller's name with the effect flash. The
/// messages are recorded in order with the session's other events.
/// </summary>
public sealed class CombatYellCommand
{
    private readonly YellTauntService taunts;

    public CombatYellCommand(SavingThrowService saves)
    {
        ArgumentNullException.ThrowIfNull(saves);
        taunts = new(saves);
    }

    public CombatYellResult Execute(
        CombatSession session,
        CombatantState yeller)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(yeller);
        // Line 234: GDVars.yellTarget := cr.
        session.YellTarget = yeller.Character.Identity.Id;
        // Line 235 walks the whole creature list from partyHead.
        var result = taunts.Execute(
            session.Combatants.Select(combatant => combatant.Character),
            yeller.Character);
        var yellerId = yeller.Character.Identity.Id;
        var taunted = new List<CharacterId>();
        foreach (var affected in result.Affected)
        {
            var combatant = session.Combatants.First(candidate =>
                ReferenceEquals(candidate.Character, affected));
            // PORT DEFECT: YellTaunt (lines 230-243) does not set the
            // target; AcquireTarget's first try picks the yell target only
            // when CountTargets put it first (cbtacts.pas:1931-1936). The
            // port's acquisition has no yell preference, so the target is
            // locked to the yeller instead.
            combatant.Target = yellerId;
            var id = affected.Identity.Id;
            taunted.Add(id);
            // Line 240.
            session.RecordEvent(new CombatEffectMessageEvent(
                id,
                "wants to kill " + yeller.Character.Identity.Name));
        }
        return new(taunted, result.Messages);
    }
}
