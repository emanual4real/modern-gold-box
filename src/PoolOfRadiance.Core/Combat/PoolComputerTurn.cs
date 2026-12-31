using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// The computer's turn (OVL09.PAS, QuickTurn, AiTurn, MoveStep and CheckMorale), which is the shared
/// <see cref="CombatAi{TCreature}"/>'s but for who closes in and which way a creature flees.
/// </summary>
// Unimplemented: the sides the player can change mid-fight.
internal sealed class PoolComputerTurn(ICombatAiServices<PoolCreature> services, ICombatPolicy policy, IRandom random)
    : CombatAi<PoolCreature>(services, policy, random)
{
    private readonly ICombatAiServices<PoolCreature> services = services;
    private readonly ICombatPolicy policy = policy;

    // OVL09.PAS:340-388, CanAffordStep: the ground's cost before the diagonal factor must be below the moves left and the
    // full cost no more than them. A stinking cloud stops everyone but the four affects, with no saving throw and no
    // exemption for panic.
    public override bool AiCanStep(PoolCreature creature, int attempt, int baseDirection, out bool edge)
    {
        ArgumentNullException.ThrowIfNull(creature);
        edge = false;
        var direction = (baseDirection + Offset(creature.AiStance, attempt)) % 8;
        var probe = services.Probe(creature, direction);
        if (probe.Terrain == 0)
        {
            edge = true;
            return false;
        }

        var tileCost = policy.GetTerrain(probe.Terrain).MovementCost;
        if (probe.CreatureIndex != 0 || tileCost >= creature.Movement)
        {
            return false;
        }

        var cost = (int)unchecked((byte)(tileCost * (direction % 2 == 1 ? 3 : 2)));
        if (probe.StinkingCloud && !IgnoresCloud(creature))
        {
            cost = creature.Movement + 1;
        }

        return creature.Movement >= cost;
    }

    // POOLVARS.PAS:705-742: AffectCough, AffectAnimateDead, AffectPoisonImmunity and AffectUndeadImmunity.
    private bool IgnoresCloud(PoolCreature creature) =>
        new byte[] { 0x20, 0x1E, 0x6F, 0x7D }.Any(affect => PoolEffectEngine.Affect(creature, affect) is not null);

    // OVL09.PAS:405-421: every creature with moves left closes in.
    protected override bool MayClose(PoolCreature creature) => true;

    // OVL09.PAS:427-432: without the shared routine's added step.
    protected override int FleeDirection(PoolCreature creature, int mapFacing)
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
