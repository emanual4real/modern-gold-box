using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// OVL13.PAS:655-680, AttackTargetAllowed: the target's effects may refuse the attack (hook 1), then the attacker's, which
/// see the target (hook 0).
/// </summary>
internal sealed class PoolTargetVeto(PoolEffectEngine effects) : ITargetVeto<PoolCreature>
{
    private PoolCreature? asked;

    public bool TargetRefuses(PoolCreature attacker, PoolCreature target)
    {
        asked = target;
        effects.State.TargetRefused = false;
        var saved = effects.State.CurrentCreature;
        effects.State.CurrentCreature = attacker;
        effects.Trigger(EffectCondition.TargetVeto, target);
        effects.State.CurrentCreature = saved;
        return effects.State.TargetRefused;
    }

    public bool AttackerRefuses(PoolCreature attacker)
    {
        var saved = attacker.Target;
        attacker.Target = asked;
        effects.Trigger(EffectCondition.AttackerVeto, attacker);
        attacker.Target = saved;
        return effects.State.TargetRefused;
    }
}
