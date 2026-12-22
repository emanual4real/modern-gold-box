using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// fxengine.pas:322-338 TriggerEffect's aura search in combat
/// (<c>interfaceState = IN_COMBAT</c>): the combatants in
/// <c>partyHead</c> order (combatst.pas:765-767 places them in that
/// order), each carrier's first node, and a BuildTargetList from the
/// carrier's icon with range 6 for Prayer (49) and 1 otherwise, any
/// direction (filter 255). The first carrier whose list holds the creature
/// supplies the node.
/// </summary>
/// <remarks>
/// A creature out of play has icon size 0 in <c>arenaLoc</c>
/// (combatst.pas:776, cbtmap.pas:566), so as a carrier it builds an empty
/// list (cbtmap.pas:156 GetIconTileDelta) and as a target it is never
/// listed (pathing.pas:273).
/// The source saves and restores the caller's target list around the
/// search (fxengine.pas:323, 339); the port builds a separate list, so
/// no shared list changes.
/// </remarks>
internal sealed class CombatEffectAuraScope(CombatSession session)
    : IEffectAuraScope
{
    public ActiveEffect? FindAuraCarrierNode(
        Character creature,
        EffectId effectId)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var target = session.Combatants.FirstOrDefault(
            combatant => ReferenceEquals(combatant.Character, creature));
        foreach (var carrier in session.Combatants)
        {
            var node = carrier.Character.Effects.FirstOrDefault(
                effect => effect.Id == effectId);
            if (node is null ||
                target is null ||
                !carrier.IsInPlay ||
                !target.IsInPlay)
            {
                continue;
            }

            var range = effectId.ChampionsNumber == 49 ? 6 : 1;
            if (session
                .CollectSpellTargets(
                    carrier.Position,
                    CombatSession.GetIconSize(carrier),
                    range)
                .Any(entry => ReferenceEquals(entry.Target, target)))
            {
                return node;
            }
        }

        return null;
    }
}
