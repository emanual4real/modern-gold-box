namespace ModernGoldBox.Core.Combat;

/// <summary>What the map, movement and cloud rules read and write of a fight besides its creatures.</summary>
public interface ICombatField<TCreature> : ICombatRoundState
    where TCreature : CombatCreature
{
    CombatArenaGrid Arena { get; }

    /// <summary>The bodies placed as the fight began.</summary>
    IReadOnlyList<PlacedBody> Bodies { get; }

    /// <summary>GDVars.cloudList: the spell clouds on the arena, oldest first.</summary>
    List<SpellCloud<TCreature>> Clouds { get; }

    /// <summary>GDVars.downed beyond <see cref="Bodies"/>: the creatures that went down in the fight.</summary>
    List<DownedBody<TCreature>> Downed { get; }
}

/// <summary>types.pas:TDownedRec: a creature lying on a cell, and the terrain it covers.</summary>
public sealed record DownedBody<TCreature>(TCreature? Creature, int X, int Y, byte Terrain)
    where TCreature : CombatCreature;

/// <summary>types.pas:TCloudNode: a spell cloud on the arena.</summary>
public sealed class SpellCloud<TCreature>(int x, int y, int cellCount, byte casterLevel) : CombatCloud(x, y, cellCount, casterLevel)
    where TCreature : CombatCreature
{
    /// <summary>caster.</summary>
    public TCreature? Caster { get; init; }

    /// <summary>under[1..9]: the terrain each cell had, cells by patchDir (index 0 is the first).</summary>
    public byte[] Under { get; } = new byte[9];

    /// <summary>terrain: the arena code the cloud draws as, 28 (Cloud Kill) or 29 (Stinking Cloud).</summary>
    public required byte Terrain { get; init; }
}
