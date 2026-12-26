using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Temple;

/// <summary>One character as the temple sees it; the game answers from its own character and effect records.</summary>
public interface ITemplePatient : IHealable
{
    Race Race { get; }

    bool IsBlind { get; }

    bool IsPoisoned { get; }

    /// <summary>It carries a cursed item or is under a curse.</summary>
    bool IsCursed { get; }

    /// <summary>Removes the poison and the two slow poison effects, with the effect lock set.</summary>
    void RemovePoisonEffects();
}

/// <summary>
/// The temple rules both games share (temple.pas, CoK and DKK). Fees, diseases, the service list and how the dead are raised
/// stay with each game (compare/temple.md T-1 to T-6).
/// </summary>
public static class TempleCureRules
{
    /// <summary>A dead or animated character (temple.pas:RaiseDead, CoK 193-259, DKK 84-113).</summary>
    public static bool IsDead(ITemplePatient patient)
    {
        ArgumentNullException.ThrowIfNull(patient);
        return patient.Status is CreatureStatus.Dead or CreatureStatus.Animated;
    }

    /// <summary>Silvanesti and Qualinesti elves cannot be raised.</summary>
    public static bool RaceCanBeRaised(Race race) => race >= Race.HalfElf;

    public static bool CanBeRaised(ITemplePatient patient) => IsDead(patient) && RaceCanBeRaised(patient.Race);

    public static bool IsStoned(ITemplePatient patient)
    {
        ArgumentNullException.ThrowIfNull(patient);
        return patient.Status == CreatureStatus.Stoned;
    }

    /// <summary>
    /// temple.pas:NeutralizePoison (CoK 264-294, DKK 117-137): a poisoned character loses the poison effects and is back in
    /// play with at least one hit point. False, changing nothing, when it is not poisoned.
    /// </summary>
    public static bool NeutralizePoison(ITemplePatient patient)
    {
        ArgumentNullException.ThrowIfNull(patient);
        if (!patient.IsPoisoned)
        {
            return false;
        }

        if (patient.HitPoints == 0)
        {
            patient.HitPoints = 1;
        }

        patient.RemovePoisonEffects();
        patient.InPlay = true;
        patient.Status = CreatureStatus.Okay;
        return true;
    }

    /// <summary>
    /// temple.pas:StoneToFlesh (CoK 330-351, DKK 164-177): a petrified character returns to play with one hit point. False,
    /// changing nothing, when it is not petrified.
    /// </summary>
    public static bool StoneToFlesh(ITemplePatient patient)
    {
        if (!IsStoned(patient))
        {
            return false;
        }

        patient.Status = CreatureStatus.Okay;
        patient.InPlay = true;
        patient.HitPoints = 1;
        return true;
    }

    /// <summary>
    /// temple.pas:CureWounds (CoK 135-185, DKK 47-80): the hit points of cure 1 (light, 1d8), 2 (serious, 2d8 + 1) or
    /// 3 (critical, 3d8 + 3). <paramref name="roll"/> takes the number of dice and their sides.
    /// </summary>
    public static int WoundCure(int kind, Func<byte, byte, int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        return kind switch
        {
            1 => roll(1, 8),
            2 => roll(2, 8) + 1,
            3 => roll(3, 8) + 3,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown wound cure."),
        };
    }

    /// <summary>temple.pas:CureWounds, Heal: all but 1d4 of the maximum, and nothing when that would pass it.</summary>
    public static int HealAmount(int current, int maximum, Func<byte, byte, int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        var remainder = roll(1, 4);
        return current + remainder > maximum ? 0 : maximum - current - remainder;
    }
}
