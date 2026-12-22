using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>One creature in a fight (the record the source keeps in <c>combat^</c> and <c>arenaLoc</c>).</summary>
/// <param name="Index">Its place in the list the fight was started from.</param>
/// <param name="IsPartyMember">False for a creature past the party's size: monsters and allies (combat.notPcNpc = 1).</param>
public sealed record Combatant(
    DeathKnightsCharacter Character,
    bool IsPartyMember,
    bool Placed,
    int X,
    int Y,
    byte IconSize,
    ModernGoldBox.Engine.GridDirection Facing,
    int Index,
    byte TurnAttempts = 0)
{
    public int Side => Character.Combat.Side;
}

/// <summary>The state of a fight as <see cref="CombatStart"/> leaves it (combatst.pas:CombatStart, GDVars).</summary>
public sealed class CombatState
{
    /// <summary>combat.pas: the round limit is 15 in both games (combatst.pas:834).</summary>
    public const int DefaultRoundLimit = 15;

    public CombatState(CombatArena arena, IReadOnlyList<Combatant> combatants, IReadOnlyList<PlacedBody> bodies,
        IReadOnlyList<DeathKnightsCharacter> removed, IReadOnlyList<int> removedIndexes)
    {
        RemovedIndexes = removedIndexes;
        Arena = arena;
        Combatants = combatants;
        Bodies = bodies;
        Removed = removed;
    }

    public CombatArena Arena { get; }

    /// <summary>Everyone still in the fight, in party-list order.</summary>
    public IReadOnlyList<Combatant> Combatants { get; }

    /// <summary>GDVars.downed: the bodies placed at the start.</summary>
    public IReadOnlyList<PlacedBody> Bodies { get; }

    /// <summary>Creatures that found no square and left the fight.</summary>
    public IReadOnlyList<DeathKnightsCharacter> Removed { get; }

    /// <summary>The places of <see cref="Removed"/> in the list the fight was started from.</summary>
    public IReadOnlyList<int> RemovedIndexes { get; }

    /// <summary>GDVars.treasureItems: the items thrown or dropped in the fight.</summary>
    public TreasurePile Treasure { get; } = new();

    public int RoundNumber { get; set; }

    public int RoundLimit { get; set; } = DefaultRoundLimit;

    public int CurrentAttackRoll { get; set; }

    /// <summary>zone1^.attackedAllies.</summary>
    public byte AttackedAllies { get; set; }

    /// <summary>GDVars.hostileHpPercent: the hostiles' hit points as a percentage in steps of 5.</summary>
    public int HostileHpPercent { get; set; }

    /// <summary>GDVars.interfaceState = IN_COMBAT.</summary>
    public bool InCombat { get; set; }
}
