using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// <see cref="ITargetVeto"/> over the effect engine: cbtacts.pas:654-680 CanTarget fires TARGET_VETO (1) on the target and
/// ATTACKER_VETO (0) on the attacker, and an effect that refuses sets GDVars.targetRefused.
/// </summary>
// Unimplemented: the handlers of the effects that veto (Invisible 25, Invisible-by-flag 32, Blinking 37), so none refuses yet.
// ATTACKER_VETO fires no effect in DKK (fxengine.pas:337).
public sealed class EffectVeto(EffectEngine engine) : ITargetVeto
{
    private const int AttackerVeto = 0;
    private const int TargetVeto = 1;

    public bool TargetRefuses(RoundCreature attacker, RoundCreature target)
    {
        // cbtacts.pas:663-667: GDVars.currentCharacter is the attacker while the target's effects speak.
        engine.State.TargetRefused = false;
        var saved = engine.State.CurrentCreature;
        engine.State.CurrentCreature = attacker;
        engine.Trigger(TargetVeto, target);
        engine.State.CurrentCreature = saved;
        return engine.State.TargetRefused;
    }

    public bool AttackerRefuses(RoundCreature attacker)
    {
        // The flag is not cleared here: CanTarget only asks after the target's effects left it unset.
        engine.Trigger(AttackerVeto, attacker);
        return engine.State.TargetRefused;
    }
}
