using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// The computer's turn (OVL09.PAS, QuickTurn, AiTurn, MoveStep and CheckMorale), which is the shared
/// <see cref="CombatAi{TCreature}"/>'s but for who closes in and which way a creature flees.
/// </summary>
// Unimplemented: the sides the player can change mid-fight.
internal sealed class PoolComputerTurn(ICombatAiServices<CombatCreature> services, ICombatPolicy policy, IRandom random)
    : CombatAi<CombatCreature>(services, policy, random)
{
    // OVL09.PAS:405-421: every creature with moves left closes in.
    protected override bool MayClose(CombatCreature creature) => true;

    // OVL09.PAS:427-432: without the shared routine's added step.
    protected override int FleeDirection(CombatCreature creature, int mapFacing)
    {
        var direction = mapFacing - ((mapFacing + 2) % 4 / 2);
        if (creature.Side == CombatSide.Player)
        {
            direction += 4;
        }

        // The source's Byte arithmetic: -1 is 255, and 255 mod 8 is 7.
        return ((direction % 8) + 8) % 8;
    }
}
