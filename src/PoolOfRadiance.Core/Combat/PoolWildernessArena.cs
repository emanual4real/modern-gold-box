using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// The arena of a fight on the map of the land (OVL10.PAS:308-625, BuildWildernessMap): a river, tall features, small
/// features and rare tiles over plain ground, as often as the square the party stands on asks for.
/// </summary>
public static class PoolWildernessArena
{
    private const byte Ground = 23, GroundPicture = 22, FeatureBase = 0x1F;
    private const byte RiverWest = 0x32, RiverEast = 0x33, BridgeWest = 0x34, BridgeEast = 0x35;

    // OVL10.PAS:64-72, the bits of BlockTerrainFlags.
    private const byte Plain = 1, ManyBrush = 2, SomeBrush = 4, MostTall = 8, RiverOften = 0x10, RiverSometimes = 0x20,
        TallKinds4To6 = 0x40, Ruins = 0x80;

    /// <param name="block">The square of the map of the land under the party (OVL10.PAS:620).</param>
    /// <param name="ruinsGone">Game word 435 is 255, which turns the ruins' features into none.</param>
    /// <param name="scriptBlock">The script block, one of which gets no rare tiles of the last kind.</param>
    public static CombatArenaGrid Build(byte block, bool ruinsGone, byte scriptBlock, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var arena = new CombatArenaGrid(new PoolCombatPolicy(), Ground);
        var flags = Flags(block, ruinsGone);
        var dice = new DiceRoller(random);
        int Roll(byte count, byte sides) => dice.Roll(count, sides);
        PlaceRiver(arena, flags, Roll);
        PlaceTallFeatures(arena, flags, Roll);
        ScatterFeatures(arena, flags, Roll);
        PoolDungeonArena.ScatterRareTiles(arena, scriptBlock, random);
        return arena;
    }

    /// <summary>OVL10.PAS:185-227, BlockTerrainFlags. Where ranges overlap, the first listed wins.</summary>
    // SOURCE DEFECT (C# requirement): OVL10.PAS:185-227 leave the result unset for a code in no range; it is 0 here.
    public static byte Flags(byte block, bool ruinsGone)
    {
        byte flags = block switch
        {
            1 or 2 or 0x28 or 0x29 or (>= 0x4F and <= 0x56) or 0x5B or 0x5C or 0x2B or 0xF1 => 1,
            >= 0xA8 and <= 0xB1 => 0x21,
            0xB9 or (>= 0xBC and <= 0xC0) => 0x11,
            3 or 4 or 6 or 7 or 8 or 9 or (>= 0x13 and <= 0x15) or (>= 0x17 and <= 0x19) => 3,
            (>= 0x0A and <= 0x12) or 0x16 or (>= 0x1A and <= 0x24) or (>= 0xC9 and <= 0xD0) => 2,
            >= 0xD1 and <= 0xD5 => 0x12,
            0x25 or 0x39 or 0x40 or (>= 0x9A and <= 0x9E) or 0xA4 or 0xA5 or 0xB4 or 0xF3 or 0xEF or 0xF0 or 0xFA or 0xFC => 4,
            0x27 or 0x2A or 0x2C or 0x99 or 0x9F => 5,
            0x2D or 0x2E or (>= 0x33 and <= 0x38) or (>= 0x43 and <= 0x4D) or (>= 0x5D and <= 0x61) => 0x44,
            (>= 0xB5 and <= 0xB8) or 0xBA or (>= 0xC1 and <= 0xC8) => 0x14,
            (>= 0x2F and <= 0x32) or (>= 0x62 and <= 0x65) or 0xF2 => 0x40,
            0x26 => 0x41,
            0xB2 or 0xB3 => 0x60,
            (>= 0x3A and <= 0x3C) or 0x41 or 0x42 => 0x48,
            (>= 0x3D and <= 0x3F) or (>= 0x79 and <= 0x7C) or (>= 0x87 and <= 0x89) or 0x8B or 0x8D or (>= 0x90 and <= 0x93)
                or 0x95 or 0x97 or 0x98 or (>= 0xA0 and <= 0xA2) or 0xA6 or 0xA7 or (>= 0xD6 and <= 0xD8) or 0xEE => 8,
            (>= 0x57 and <= 0x5A) or 0xA3 or 0xE0 => 0x88,
            0x7D or 0x8A or 0x8C or 0x8E or 0x8F or 0x94 or 0x96 => 9,
            (>= 0x7E and <= 0x85) or (>= 0xE5 and <= 0xE7) => 0x28,
            >= 0xD9 and <= 0xDF => 0x18,
            0x4E or 0xF5 or 0xE8 or 0xE9 => 0x20,
            0x6D or (>= 0xF4 and <= 0xF6) => 0x80,
            (>= 0x6E and <= 0x71) or (>= 0x73 and <= 0x78) => 0x81,
            (>= 0x66 and <= 0x6C) or 0x72 => 0x90,
            (>= 0xE1 and <= 0xE4) or (>= 0xEA and <= 0xED) => 0xA0,
            _ => 0,
        };
        return ruinsGone && (flags & Ruins) != 0 ? (byte)((flags - Ruins) | Plain) : flags;
    }

    private static bool IsGround(CombatArenaGrid arena, int x, int y) => arena.Terrain(x, y).TileId == GroundPicture;

    // A cell past the east edge is dropped.
    // SOURCE DEFECT (C# requirement): OVL10.PAS:410-413 write a river or bridge tile past the last column.
    private static void Set(CombatArenaGrid arena, int x, int y, int terrain)
    {
        if (CombatArenaGrid.IsOnArena(x, y))
        {
            arena.SetTerrain(x, y, (byte)terrain);
        }
    }

    // OVL10.PAS:371-427: a river down a diagonal, with a bridge two rows high wherever a d20 shows 1, and at least one.
    private static void PlaceRiver(CombatArenaGrid arena, byte flags, Func<byte, byte, int> roll)
    {
        var chance = (flags & RiverOften) != 0 ? 75 : (flags & RiverSometimes) != 0 ? 35 : 0;
        if (roll(1, 100) > chance)
        {
            return;
        }
        var column = 34 - roll(5, 4);
        while ((column + 2) % 7 > 0)
        {
            column--;
        }
        var start = column;
        var bridges = 0;
        void Bridge(int x, int y)
        {
            Set(arena, x, y, BridgeWest);
            Set(arena, x + 1, y, BridgeEast);
            bridges++;
        }
        for (var row = 0; row < CombatArenaGrid.Height && column < CombatArenaGrid.Width; row++, column++)
        {
            Set(arena, column, row, RiverWest);
            Set(arena, column + 1, row, RiverEast);
            if (roll(1, 20) == 1 || bridges % 2 != 0)
            {
                Bridge(column, row);
            }
        }
        if (bridges == 0)
        {
            var row = 12 - roll(1, 9) + 4;
            Bridge(start + row, row);
            Bridge(start + row + 1, row + 1);
        }
    }

    // OVL10.PAS:429-470: features on a ground cell, the lower four kinds two cells high.
    private static void PlaceTallFeatures(CombatArenaGrid arena, byte flags, Func<byte, byte, int> roll)
    {
        var chance = (flags & Ruins) != 0 ? 0 : (flags & MostTall) != 0 ? 7 : (flags & TallKinds4To6) != 0 ? 4
            : (flags & SomeBrush) != 0 ? 3 : 1;
        for (var x = 0; x < CombatArenaGrid.Width; x++)
        {
            for (var y = 1; y < CombatArenaGrid.Height; y++)
            {
                if (!IsGround(arena, x, y) || !IsGround(arena, x, y - 1) || roll(1, 100) > chance)
                {
                    continue;
                }
                var kind = roll(1, 10);
                kind = kind > 8 ? roll(1, 2) + 4 : (kind + 1) / 2;
                if ((flags & TallKinds4To6) != 0)
                {
                    kind = roll(1, 3) + 3;
                }
                Set(arena, x, y, kind + FeatureBase + 4);
                if (kind < 5)
                {
                    Set(arena, x, y - 1, kind + FeatureBase);
                }
            }
        }
    }

    // OVL10.PAS:472-560: one d255 a ground cell against five chances laid end to end.
    private static void ScatterFeatures(CombatArenaGrid arena, byte flags, Func<byte, byte, int> roll)
    {
        int ruins = 0, logs = 6, brush = 0x0F, rocks = 0x28, stumps = 0;
        if ((flags & ManyBrush) != 0)
        {
            brush = 0x2D;
            rocks = 0x0A;
        }
        if ((flags & SomeBrush) != 0)
        {
            brush = 0x19;
        }
        if ((flags & TallKinds4To6) != 0)
        {
            rocks = 5;
            stumps = 0x1E;
        }
        if ((flags & Ruins) != 0)
        {
            ruins = 0x0F;
            rocks = 0x19;
            brush = 0x0A;
        }
        for (var x = 0; x < CombatArenaGrid.Width; x++)
        {
            for (var y = 0; y < CombatArenaGrid.Height; y++)
            {
                if (!IsGround(arena, x, y))
                {
                    continue;
                }
                var value = roll(1, 255);
                if (value <= ruins)
                {
                    var piece = roll(1, 4);
                    if (piece < 4)
                    {
                        Set(arena, x, y, piece + FeatureBase + 0x1D);
                    }
                    else if (y > 0 && IsGround(arena, x, y - 1))
                    {
                        Set(arena, x, y - 1, 0x41);
                        Set(arena, x, y, 0x40);
                    }
                }
                else if (value <= ruins + logs)
                {
                    Set(arena, x, y, roll(1, 3) + FeatureBase + 0x17);
                }
                else if (value <= ruins + logs + brush)
                {
                    Set(arena, x, y, roll(1, 4) + FeatureBase + 0x0A);
                }
                else if (value <= ruins + logs + brush + stumps)
                {
                    Set(arena, x, y, (roll(1, 10) - 1) / 3 + 1 + FeatureBase + 0x19);
                }
                else if (value <= ruins + logs + brush + stumps + rocks)
                {
                    var piece = roll(1, 4);
                    if (piece == 4 && (flags & TallKinds4To6) == 0)
                    {
                        piece = roll(1, 3);
                    }
                    Set(arena, x, y, piece + FeatureBase + 0x0E);
                }
            }
        }
    }
}
