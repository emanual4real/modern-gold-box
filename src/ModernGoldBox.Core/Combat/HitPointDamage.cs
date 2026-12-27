using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The rule of charhlp.pas:InflictDamage, the same in both games (CoK 1308-1339, DKK 1323-1351): what a creature is after damage.
/// More than 9 past 0 kills, as does reaching 0 for an animated one; less past 0 leaves it dying, and exactly 0 unconscious.
/// </summary>
/// <param name="Status">The status after the damage.</param>
/// <param name="HitPoints">The hit points after it: 0 for a creature that is out.</param>
/// <param name="Overkill">The damage past 0 hit points.</param>
public readonly record struct HitPointDamage(CreatureStatus Status, int HitPoints, int Overkill)
{
    /// <summary>The creature can no longer act (the status is neither okay nor animated).</summary>
    public bool IsOut => Status is not (CreatureStatus.Okay or CreatureStatus.Animated);

    public static HitPointDamage Apply(int hitPoints, int damage, CreatureStatus status)
    {
        var remaining = Math.Max(0, hitPoints - damage);
        var overkill = Math.Max(0, damage - hitPoints);
        if (overkill > 9 || (remaining == 0 && status == CreatureStatus.Animated))
        {
            status = CreatureStatus.Dead;
        }
        else if (overkill > 0)
        {
            status = CreatureStatus.Dying;
        }
        else if (remaining == 0)
        {
            status = CreatureStatus.Unconscious;
        }

        var alive = status is CreatureStatus.Okay or CreatureStatus.Animated;
        return new(status, alive ? remaining : 0, overkill);
    }
}
