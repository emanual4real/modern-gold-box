using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>A fight on the shared arena map: the state the map and movement rules keep besides the creatures.</summary>
// Unimplemented: the rounds, the turns and the computer's moves (phase 4).
public sealed class PoolFight : ICombatField<CombatCreature>, ICombatScene<CombatCreature>
{
    public PoolFight(PoolBattle battle, IReadOnlyCollection<ICombatCharacter> party)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(party);
        Arena = battle.Arena;
        Bodies = battle.Bodies;
        Creatures = battle.Creatures;
        var movement = new CombatMovement<CombatCreature>(Arena, Creatures);
        Map = new CombatMap<CombatCreature>(this, Creatures, movement, creature => !party.Contains(creature.Character));
        // OVL10.PAS:987-988: the view starts on the first party member.
        Map.CenterOnPartyHead();
    }

    public CombatArenaGrid Arena { get; }

    public IReadOnlyList<CombatCreature> Creatures { get; }

    public CombatMap<CombatCreature> Map { get; }

    public IReadOnlyList<PlacedBody> Bodies { get; }

    public List<SpellCloud<CombatCreature>> Clouds { get; } = [];

    public List<DownedBody<CombatCreature>> Downed { get; } = [];

    public bool InCombat { get; set; } = true;

    public int RoundNumber { get; set; }

    public int RoundLimit { get; set; }
}
