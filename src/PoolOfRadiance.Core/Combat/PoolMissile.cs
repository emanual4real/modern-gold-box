using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What flies from an attacker to its target (OVL13.PAS:ShowAttackAnimation).</summary>
// Unimplemented: the combat sounds, as a shot leaves and arrives.
public static class PoolMissile
{
    /// <summary>The item kind whose own picture flies as it attacks, ammunition or none.</summary>
    public const byte OwnShot = 0x2F;

    /// <summary>The flight between two creatures, or null when they are too close for one.</summary>
    public static FlightPath? Plan(byte itemType, CombatCreature attacker, CombatCreature defender)
    {
        var shape = itemType switch
        {
            9 or 0x15 or 0x1C or 0x1F or 0x49 => FlightShape.Aimed,
            2 or 7 or 0x14 => FlightShape.SpinningBlade,
            0x55 or 0x56 => FlightShape.SpinningSecond,
            OwnShot => FlightShape.Shot,
            _ => FlightShape.Thrown,
        };
        var (frames, pace) = FlightShapes.Of(shape, (GridDirection)AttackFacing.Toward(attacker, defender));
        return FlightPath.Between(frames, pace, [], attacker.X, attacker.Y, defender.X, defender.Y, null);
    }
}
