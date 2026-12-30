using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>Who a temple can bring back, and the cure that is the same in every game.</summary>
public static class RevivalRules
{
    /// <summary>A dead or animated creature (temple.pas:RaiseDead, CoK 193-259, DKK 84-113; PoR OVL04.PAS:236).</summary>
    public static bool IsDead(IHealable creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        return creature.Status is CreatureStatus.Dead or CreatureStatus.Animated;
    }

    public static bool IsStoned(IHealable creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        return creature.Status == CreatureStatus.Stoned;
    }

    /// <summary>
    /// A petrified creature returns to play with one hit point (temple.pas:StoneToFlesh, CoK 330-351, DKK 164-177; PoR
    /// OVL04.PAS:352-375). False, changing nothing, when it is not petrified.
    /// </summary>
    public static bool StoneToFlesh(IHealable creature)
    {
        if (!IsStoned(creature))
        {
            return false;
        }
        creature.Status = CreatureStatus.Okay;
        creature.InPlay = true;
        creature.HitPoints = 1;
        return true;
    }
}
