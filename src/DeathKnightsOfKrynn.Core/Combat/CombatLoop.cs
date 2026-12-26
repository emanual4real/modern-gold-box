using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>DKK's side of the shared fight loop (<see cref="CombatLoop{TCreature}"/>): what it reads from a DKK character.</summary>
public interface ICombatLoopServices : ICombatLoopServices<RoundCreature>
{
    bool ICombatLoopServices<RoundCreature>.IsCharmed(RoundCreature creature) =>
        creature.Character.Effects.Any(effect => effect.Id == (byte)EffectKind.Charm);

    bool ICombatLoopServices<RoundCreature>.AgedSinceFight(RoundCreature creature) => creature.Character.AgedSinceFight;

    void ICombatLoopServices<RoundCreature>.ClearAgedSinceFight(RoundCreature creature) => creature.Character.AgedSinceFight = false;
}
