using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SavingThrowService
{
    private readonly IRandom random;
    private readonly SavingThrowConditionService conditionEffects = new();

    public SavingThrowService(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public SavingThrowResult Roll(
        Character character,
        int saveType,
        int modifier = 0,
        Character? opposingCharacter = null,
        DamageElement element = DamageElement.None)
    {
        ArgumentNullException.ThrowIfNull(character);
        var roll = random.Next(1, 20);
        if (roll == 1)
        {
            return new(false, roll, roll);
        }

        if (roll == 20)
        {
            return new(true, roll, roll);
        }

        // Unimplemented: fxengine.pas:601-607 robe-order adjustment for
        // magic-users (zone word 0 subtracts 1, 2 adds 1 to the modifier).
        // Unimplemented: fxengine.pas:608-610 sets GDVars.saveType and
        // runs condition-12 handlers that also write GDVars.currentDamage
        // (EffResistCold/EffResistFire halving, EffShield spell-15 zero,
        // EffFireVulnerable/EffColdVulnerable doubling); only the roll
        // adjustments are applied here.
        // PORT DEFECT: fxengine.pas:589-616 reads the element from a
        // single DamageElement argument instead of GDVars.elementMask, so
        // combined masks are not represented.
        var adjusted = conditionEffects.Apply(
            character,
            roll,
            saveType,
            modifier,
            opposingCharacter,
            element);
        return new(
            adjusted >= character.SavingThrows.Get(saveType),
            roll,
            adjusted);
    }
}
