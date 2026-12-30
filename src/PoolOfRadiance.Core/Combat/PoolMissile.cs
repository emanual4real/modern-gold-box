using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What flies from an attacker to its target (OVL13.PAS:ShowAttackAnimation).</summary>
public static class PoolMissile
{
    /// <summary>The item kind whose own picture flies as it attacks, ammunition or none.</summary>
    public const byte OwnShot = 0x2F;

    /// <summary>An effect picture that spins along a line: a cast, a gaze, a spit or a stretch of a beam.</summary>
    public static FlightPath? Ray(
        byte cell, int pictures, int pace, int fromX, int fromY, int toX, int toY, params ushort[] sounds) =>
        FlightPath.Between([.. FlightPath.Spinning(cell).Take(pictures)], pace, sounds, fromX, fromY, toX, toY, null);

    /// <summary>The flight between two creatures, or null when they are too close for one.</summary>
    public static FlightPath? Plan(byte itemType, PoolCreature attacker, PoolCreature defender)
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
        // OVL13.PAS:1492-1497: the sound goes as the shot leaves.
        return FlightPath.Between(frames, pace, [PoolSounds.AttackLeaves], attacker.X, attacker.Y, defender.X, defender.Y, null);
    }
}
