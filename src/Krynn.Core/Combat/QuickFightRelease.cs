using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>
/// combatai.pas:CheckKeystroke (DKK 501-532), the space bar pressed while the computer plays: every player character (not an
/// animated one) is the player's again.
/// </summary>
public static class QuickFightRelease
{
    public static void Apply<TCreature>(IEnumerable<TCreature> creatures)
        where TCreature : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(creatures);
        foreach (var creature in creatures.Where(c => c.Npc < 128 && c.Character.Status != CreatureStatus.Animated))
        {
            creature.QuickFight = false;
        }
    }

    /// <summary>
    /// Whether the turn of the creature acting is cut short, to be taken by hand: it is the player's after the release, and its
    /// initiative is set to 20.
    /// </summary>
    public static bool CutsTurnShort<TCreature>(TCreature creature)
        where TCreature : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.QuickFight)
        {
            return false;
        }

        creature.Initiative = 20;
        return true;
    }
}
