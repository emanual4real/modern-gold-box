using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>What giving hit points back reads and changes.</summary>
public interface IHealable
{
    CreatureStatus Status { get; set; }

    /// <summary>It can act (CoK <c>inPlay</c>, DKK <c>enabled</c>).</summary>
    bool InPlay { get; set; }

    byte HitPoints { get; set; }

    byte MaximumHitPoints { get; }
}

/// <summary>fxengine.pas:RestoreHitPoints (CoK 1058-1082, DKK 1086-1110).</summary>
public static class HitPointRestoration
{
    /// <summary>
    /// A creature that is up, animated, unconscious or dying gets hit points back, to its maximum; with
    /// <paramref name="onlyWhenHurt"/> only when it is hurt. A dying creature becomes unconscious, and an unconscious one out of
    /// a fight gets up. True when it was healed.
    /// </summary>
    // The sum is a Byte in both sources and wraps before the cap (hit points above 127 are not reachable in practice).
    public static bool Restore(IHealable creature, byte hitPoints, bool onlyWhenHurt, bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Status is not (CreatureStatus.Okay or CreatureStatus.Animated or CreatureStatus.Unconscious or CreatureStatus.Dying) ||
            (onlyWhenHurt && creature.HitPoints >= creature.MaximumHitPoints))
        {
            return false;
        }

        creature.HitPoints = Math.Min(unchecked((byte)(creature.HitPoints + hitPoints)), creature.MaximumHitPoints);
        if (!creature.InPlay)
        {
            if (creature.Status == CreatureStatus.Dying)
            {
                creature.Status = CreatureStatus.Unconscious;
            }

            if (creature.Status == CreatureStatus.Unconscious && !inCombat)
            {
                creature.Status = CreatureStatus.Okay;
                creature.InPlay = true;
            }
        }

        return true;
    }
}
