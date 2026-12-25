namespace ModernGoldBox.Core.Characters;

/// <summary>
/// Creature status values (c_status.pas). Removed and Exploded are CoK's additions (out of play, and died out of play
/// and queued in explosionQueue); DKK's c_status.pas stops at Gone. Shared as the superset: Dark Queen of Krynn is
/// expected to use Exploded (user, 2026-12-23).
/// </summary>
public enum CreatureStatus : byte
{
    Okay = 0,
    Animated = 1,
    Running = 3,
    Unconscious = 4,
    Dying = 5,
    Dead = 6,
    Stoned = 7,
    Gone = 8,
    Removed = 9,
    Exploded = 10,
}
