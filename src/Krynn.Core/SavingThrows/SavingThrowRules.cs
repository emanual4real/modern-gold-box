using Krynn.Core.Moons;

namespace Krynn.Core.SavingThrows;

/// <summary>What a saving throw reads of a creature; each game's character type implements it.</summary>
public interface ISavingThrower
{
    /// <summary>charRecord.saveBonus.</summary>
    sbyte SaveBonus { get; }

    /// <summary>The creature's robe order, 0 for none.</summary>
    byte RobeOrder { get; }

    /// <summary>Whether the creature has mage levels (classLevels[MAGE] above 0).</summary>
    bool HasMageLevels { get; }

    /// <summary>charRecord.saves[saveType]: the number the adjusted roll must reach.</summary>
    byte SaveValue(int saveType);
}

/// <param name="Saved">Whether the throw was made.</param>
/// <param name="Roll">The natural d20.</param>
/// <param name="AdjustedRoll">The total compared with the save; the natural roll after a 1 or a 20.</param>
public sealed record SavingThrowResult(bool Saved, int Roll, int AdjustedRoll);

/// <summary>
/// fxengine.pas RollSavingThrow, the same in CoK (589-616) and DKK (631-663) apart from DKK's Dancing effect, which the
/// caller applies by passing a natural roll of 1: a 1 fails and a 20 succeeds; otherwise a mage of a robe order has its
/// modifier lowered by 1 under a new moon (phase 0) and raised by 1 under a full moon (phase 2), the roll plus the save
/// bonus and the modifier goes through the condition 12 effects, and the throw is made when the save is at most the total.
/// </summary>
public static class SavingThrowRules
{
    /// <param name="who">The creature saving.</param>
    /// <param name="naturalRoll">The d20; the caller rolls it (and sets it to 1 for a creature that must fail).</param>
    /// <param name="saveType">The save type.</param>
    /// <param name="modifier">The modifier, read as a ShortInt.</param>
    /// <param name="moon">The moon phases, or null for none.</param>
    /// <param name="conditionEffects">The condition 12 effects: given the total so far, the total they leave.</param>
    public static SavingThrowResult Resolve(
        ISavingThrower who,
        int naturalRoll,
        int saveType,
        int modifier,
        IRobeMoonSource? moon,
        Func<byte, byte>? conditionEffects = null)
    {
        ArgumentNullException.ThrowIfNull(who);
        if (naturalRoll == 1)
        {
            return new(false, 1, 1);
        }

        if (naturalRoll == 20)
        {
            return new(true, 20, 20);
        }

        if (moon is not null && who.HasMageLevels && who.RobeOrder > 0)
        {
            switch (moon.RobeMoonPhase(who.RobeOrder))
            {
                case 0:
                    modifier--;
                    break;
                case 2:
                    modifier++;
                    break;
            }
        }

        // SOURCE DEFECT: fxengine.pas:645 (DKK) and 607 (CoK) keep the sum in a byte (the save roll variable), so a
        // bonus below zero that outweighs the roll wraps to a high number and passes. Kept.
        var total = unchecked((byte)(naturalRoll + who.SaveBonus + (sbyte)modifier));
        if (conditionEffects is not null)
        {
            total = conditionEffects(total);
        }

        return new(who.SaveValue(saveType) <= total, naturalRoll, total);
    }
}
