using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// combatai.pas:606-648 CheckKeystroke: handles a key pressed during a
/// computer-controlled turn. The caller supplies the first key waiting and
/// discards the rest afterwards (line 647, GameIo.FlushKeys).
/// </summary>
public static class CombatAiKeystrokeService
{
    public static CombatAiKeystrokeResult Check(
        IReadOnlyList<CombatantState> combatants,
        CombatantState current,
        CombatAiKey key,
        bool magicEnabled,
        Action? victoryCheat = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        ArgumentNullException.ThrowIfNull(current);
        switch (key)
        {
            case CombatAiKey.ToggleMagic:
                // Lines 619-626.
                magicEnabled = !magicEnabled;
                return new(
                    false,
                    magicEnabled,
                    magicEnabled ? "Magic On" : "Magic Off");

            case CombatAiKey.ReturnToManual:
                // Lines 628-634: every creature on the combat list
                // (partyHead) that is a player character (npc below
                // NON_PLAYER, $80) and not Animated leaves quick fight.
                foreach (var combatant in combatants)
                {
                    if (combatant.Character.Identity.Npc < 0x80 &&
                        combatant.Character.Status !=
                            CreatureStatus.Animated)
                    {
                        combatant.Character.Runtime.QuickFight = 0;
                    }
                }
                // Lines 635-638: when that includes the current creature,
                // its initiative becomes TURN_FINISHED_INITIATIVE (20) and
                // the routine returns True. Nothing decrements roundIndex
                // (contrast combat.pas:289), so the creature's turn simply
                // ends; it does not act again this round. The source's
                // quickfight byte is nonzero for every computer creature;
                // here only a party member's runtime byte selects manual
                // control (CombatScreenSession), so the test is made on
                // party members.
                if (current.IsPartyMember &&
                    current.Character.Runtime.QuickFight == 0)
                {
                    current.Initiative =
                        CombatSession.TurnFinishedInitiative;
                    return new(true, magicEnabled);
                }
                return new(false, magicEnabled);

            case CombatAiKey.VictoryCheat:
                // Lines 641-643: CbtActs.VictoryCheat with its result
                // ignored. The cheat runs only when the developer password
                // was given (cbtacts.pas:1970); the caller passes it then.
                victoryCheat?.Invoke();
                return new(false, magicEnabled);

            default:
                return new(false, magicEnabled);
        }
    }
}
