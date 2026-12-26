using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The shared target rules with DKK's yell: effect 91 marks a creature that wants to kill the yeller.</summary>
public sealed class TargetFinder(
    CombatArenaGrid arena, IReadOnlyList<RoundCreature> creatures, IRandom random, ITargetVeto veto)
    : TargetFinder<RoundCreature>(arena, creatures, random, veto)
{
    protected override bool HasYellEffect(RoundCreature creature) => creature.Character.Effects.Any(effect => effect.Id == 91);
}
