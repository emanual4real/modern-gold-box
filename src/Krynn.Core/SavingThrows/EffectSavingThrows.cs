using Krynn.Core.Moons;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace Krynn.Core.SavingThrows;

/// <summary>
/// fxengine.pas RollSavingThrow (CoK 589-616, DKK 631-663) through the effect engine: the rule itself is
/// <see cref="SavingThrowRules"/>, and the condition 12 effects change the total through the engine's state.
/// </summary>
// DECIDED (user, 2026-12-24, EH-8): a dancing creature's roll is 1, so it fails. That is DKK's rule; no CoK creature has the effect.
public static class EffectSavingThrows
{
    /// <summary>Rolls a saving throw of the given type; true when it is made.</summary>
    /// <param name="who">The creature's character.</param>
    /// <param name="modifier">The modifier, read as a ShortInt.</param>
    /// <param name="moon">The moon phases a mage of a robe order reads.</param>
    public static bool Roll<TCreature>(
        EffectEngine<TCreature> engine,
        TCreature creature,
        ISavingThrower who,
        byte saveType,
        byte modifier,
        IRobeMoonSource? moon)
        where TCreature : CombatCreature, IEffectSubject =>
        Resolve(engine, creature, who, saveType, modifier, moon).Saved;

    /// <summary><see cref="Roll{TCreature}"/> with the natural roll and the total it was compared with.</summary>
    public static SavingThrowResult Resolve<TCreature>(
        EffectEngine<TCreature> engine,
        TCreature creature,
        ISavingThrower who,
        byte saveType,
        byte modifier,
        IRobeMoonSource? moon)
        where TCreature : CombatCreature, IEffectSubject
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(creature);
        var state = engine.State;
        state.CurrentSaveResult = true;
        var roll = engine.Roll(1, 20);
        if (EffectEngine<TCreature>.Find(creature, (byte)EffectKind.Dancing) is not null)
        {
            roll = 1;
        }

        state.CurrentSaveRoll = roll;
        var result = SavingThrowRules.Resolve(who, roll, saveType, modifier, moon, total =>
        {
            state.CurrentSaveType = saveType;
            state.CurrentSaveRoll = total;
            engine.Trigger(EffectCondition.SavingThrow, creature);
            return state.CurrentSaveRoll;
        });
        state.CurrentSaveResult = result.Saved;
        return result;
    }
}
