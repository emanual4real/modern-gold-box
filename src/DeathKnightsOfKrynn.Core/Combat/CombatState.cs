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
    ModernGoldBox.Core.GridDirection Facing,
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

    /// <summary>GDVars.attackedAlly: the party attacked one of its own this fight (cbtacts.pas:CheckAttackAlly).</summary>
    // Unimplemented: the matching zone1^.attackedAllies flag of the saved zone record.
    public bool AttackedAlly { get; set; }

    public int CurrentAttackRoll { get; set; }

    /// <summary>zone1^.attackedAllies.</summary>
    public byte AttackedAllies { get; set; }

    /// <summary>GDVars.hostileHpPercent: the hostiles' hit points as a percentage in steps of 5.</summary>
    public int HostileHpPercent { get; set; }

    /// <summary>GDVars.interfaceState = IN_COMBAT.</summary>
    public bool InCombat { get; set; }

    /// <summary>GDVars.cloudList: the spell clouds on the arena, oldest first.</summary>
    public List<SpellCloud> Clouds { get; } = [];

    /// <summary>
    /// GDVars.downed beyond the bodies placed at the start (<see cref="Bodies"/>): the creatures that went down in the fight and
    /// the cells they lie on, which clouds leave marked as occupied.
    /// </summary>
    public List<DownedBody> Downed { get; } = [];

    /// <summary>The space bar was pressed while the computer played: the next <c>CombatAi.CheckKeystroke</c> takes it (combatai.pas:508-526).</summary>
    public bool ReleaseRequested { get; set; }
}

/// <summary>types.pas:TDownedRec: a creature lying on a cell, and the terrain it covers.</summary>
public sealed record DownedBody(RoundCreature? Creature, int X, int Y, byte Terrain);

/// <summary>types.pas (DKK):TCloudNode: a spell cloud on the arena.</summary>
public sealed class SpellCloud
{
    /// <summary>caster.</summary>
    public RoundCreature? Caster { get; init; }

    /// <summary>under[1..9]: the terrain each cell had, cells by patchDir (index 0 is the first).</summary>
    public byte[] Under { get; init; } = new byte[9];

    /// <summary>covered[1..9]: where the cloud reached.</summary>
    public bool[] Covered { get; init; } = new bool[9];

    public int X { get; init; }

    public int Y { get; init; }

    /// <summary>countdown: rounds left; -1 clears it at once (dispelling).</summary>
    public sbyte Countdown { get; set; }

    public byte CasterLevel { get; init; }

    /// <summary>terrain: the arena code the cloud draws as, 28 (Cloud Kill) or 29 (Stinking Cloud).</summary>
    public byte Terrain { get; init; }
}
