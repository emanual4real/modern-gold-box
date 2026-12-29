using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>A fight on the shared arena map: the state the map and movement rules keep besides the creatures.</summary>
public sealed class PoolFight : ICombatField<PoolCreature>, ICombatScene<PoolCreature>
{
    public PoolFight(PoolBattle battle, IReadOnlyCollection<ICombatCharacter> party)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(party);
        Arena = battle.Arena;
        Bodies = battle.Bodies;
        Creatures = battle.Creatures;
        var movement = new CombatMovement<PoolCreature>(Arena, Creatures);
        Map = new CombatMap<PoolCreature>(this, Creatures, movement, creature => !party.Contains(creature.Character));
        // OVL10.PAS:987-988: the view starts on the first party member.
        Map.CenterOnPartyHead();
    }

    public CombatArenaGrid Arena { get; }

    public IReadOnlyList<PoolCreature> Creatures { get; }

    public CombatMap<PoolCreature> Map { get; }

    public IReadOnlyList<PlacedBody> Bodies { get; }

    /// <summary>The rounds that ended, each a minute of game time (OVL08.PAS:318).</summary>
    public int RoundsPassed { get; set; }

    /// <summary>The party has attacked one of its own (word 819).</summary>
    public bool AllyAttacked { get; set; }

    /// <summary>The thrown weapons lying where the treasure is gathered.</summary>
    public List<ModernGoldBox.Core.Items.Item> Dropped { get; } = [];

    public List<SpellCloud<PoolCreature>> Clouds { get; } = [];

    public List<DownedBody<PoolCreature>> Downed { get; } = [];

    public bool InCombat { get; set; } = true;

    public int RoundNumber { get; set; }

    /// <summary>
    /// The shared attacks push this on 15 rounds; here it never ends a fight, which lasts until one side is gone
    /// (OVL08.PAS:94-104).
    /// </summary>
    public int RoundLimit
    {
        get => int.MaxValue;
        set { }
    }
}
