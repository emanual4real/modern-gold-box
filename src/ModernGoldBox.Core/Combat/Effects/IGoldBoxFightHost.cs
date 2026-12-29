using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>
/// The questions of an effect host that a fight on the shared arena answers the same way in every game: the target lists and
/// ranges (pathing.pas over the target finder). A game's fight services implement it and say where those things are kept.
/// </summary>
public interface IGoldBoxFightHost<TCreature> : IGoldBoxEffectHost<TCreature>
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    /// <summary>The fight's target lists.</summary>
    TargetFinder<TCreature> EffectTargets { get; }

    bool IEffectHost<TCreature>.InRange(TCreature carrier, byte range, TCreature creature) =>
        EffectTargets.BuildTargetList(carrier, range).Any(entry => ReferenceEquals(entry.Target, creature));

    IReadOnlyList<TCreature> IGoldBoxEffectHost<TCreature>.BuildTargetList(TCreature seeker, byte range) =>
        [.. EffectTargets.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    byte IGoldBoxEffectHost<TCreature>.Distance(TCreature creature, TCreature? target) => EffectTargets.Distance(creature, target);
}
