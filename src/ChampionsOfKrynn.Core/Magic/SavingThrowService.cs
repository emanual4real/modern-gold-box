using ChampionsOfKrynn.Core.Characters;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// RollSavingThrow for camp casts, yells and scripts. In a fight the effect engine rolls it (ChampionsEffectEngine.RollSave).
/// </summary>
public sealed class SavingThrowService
{
    private readonly IRandom random;
    private readonly IRobeMoonSource? moon;
    private readonly SavingThrowConditionService conditionEffects = new();

    public SavingThrowService(IRandom random, IRobeMoonSource? moon = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.moon = moon;
    }

    public SavingThrowResult Roll(
        Character character,
        int saveType,
        int modifier = 0,
        Character? opposingCharacter = null,
        DamageElement element = DamageElement.None)
    {
        ArgumentNullException.ThrowIfNull(character);
        // The roll, the robe-order moon, the byte sum and the comparison are the shared fxengine.pas:589-616 rules.
        // Unimplemented: fxengine.pas:608-610 sets GDVars.saveType and
        // runs condition-12 handlers that also write GDVars.currentDamage
        // (EffResistCold/EffResistFire halving,
        // EffFireVulnerable/EffColdVulnerable doubling); only the roll
        // adjustments are applied here.
        // PORT DEFECT: fxengine.pas:589-616 reads the element from a
        // single DamageElement argument instead of GDVars.elementMask, so
        // combined masks are not represented.
        // PORT DEFECT (fix): the robe-order moon adjustment of fxengine.pas:601-607 was not ported; it is applied now
        // that the rule is shared (same decision as the caster-level moon, 2026-12-23).
        return SavingThrowRules.Resolve(
            character,
            random.Next(1, 20),
            saveType,
            modifier,
            moon,
            total => unchecked((byte)conditionEffects.ApplyEffects(
                character,
                total,
                saveType,
                opposingCharacter,
                element)));
    }
}
