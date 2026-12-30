namespace ModernGoldBox.Core.Combat.Spells;

/// <summary>The arena's spell shapes: the burst, the cone and the bolt. Creatures are slot numbers from 1.</summary>
public interface ISpellShapes
{
    /// <summary>The creature slot and terrain of a cell.</summary>
    (byte Creature, byte Terrain) Contents(int x, int y);

    IReadOnlyList<byte> CreaturesNear(int x, int y, int range);

    IReadOnlyList<byte> CollectConeTargets(byte casterSlot, byte fromX, byte fromY, byte toX, byte toY, byte width, byte reach);

    void LightningAttackAt(int x, int y, byte skipCreature, bool inDungeon, ref byte bounced, Action<byte> strike);

    void LightningPath(
        ref byte targetX, ref byte targetY, sbyte originX, sbyte originY, byte range, byte doubleOnRebound, bool inDungeon,
        Action<byte> strike, Action<byte>? areaSpellActive = null);
}
