using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// Builds the arena of a fight on the overland map (combatst.pas:BuildWildernessArena,
/// PlaceRiver, PlaceTrees, ScatterFeatures, lines 300-450). It is DKK's own: its
/// tile numbers, river shape, tree chance and feature bands differ from Champions
/// of Krynn's (docs/krynn/dkk/compare/combatst.md, CS-1 to CS-3), so it is not shared.
/// </summary>
internal sealed class WildernessArenaBuilder(IRandom random)
{
    // combatst.pas:446 takes the terrain under the party as combatantTiles[15],
    // always, so the class never depends on the ground the party stands on.
    // SOURCE DEFECT: combatst.pas:446 fixes the terrain class (CS-D4); kept, as the
    // user has not asked for a fix. gdconsts.pas:172 makes combatantTiles[15] 4.
    private static readonly byte TerrainClass = 4;

    // The open ground every cell starts as (terrain 69, code 37).
    private const byte OpenGround = 69;
    private const byte OpenGroundCode = 37;

    private readonly DiceRoller dice = new(random);
    private readonly byte[] cells = new byte[CombatArena.Width * CombatArena.Height];

    /// <param name="combatDecor">The zone's combatDecor byte; any value but 0 gives a river
    /// (combatst.pas:329).</param>
    public byte[] Build(byte combatDecor)
    {
        Array.Fill(cells, OpenGround);
        PlaceRiver(combatDecor);
        PlaceTrees();
        ScatterFeatures();
        return cells;
    }

    private byte this[int x, int y]
    {
        get => cells[y * CombatArena.Width + x];
        set => cells[y * CombatArena.Width + x] = value;
    }

    private bool IsOpen(int x, int y) => CombatTerrainTable.Get(this[x, y]).TileId == OpenGroundCode;

    private int Roll(byte count, byte sides) => dice.Roll(count, sides);

    // combatst.pas:PlaceRiver, lines 307-357.
    private void PlaceRiver(byte combatDecor)
    {
        if (combatDecor == 0)
        {
            return;
        }

        var x = 34 - Roll(5, 4);
        while ((x + 2) % 7 > 0)
        {
            x--;
        }

        var chance = 1;
        for (var y = 0; y <= 24; y++)
        {
            if (x > 49)
            {
                continue;
            }

            this[x, y] = 52;
            if (x < 49)
            {
                if (Roll(1, 20) <= chance)
                {
                    PlotFord(x + 1, y);
                    chance = 1;
                }
                else
                {
                    chance++;
                    this[x + 1, y] = (byte)(Roll(1, 2) + 52);
                    if (x + 1 < 49)
                    {
                        this[x + 2, y] = 55;
                    }
                    if (x + 2 < 49)
                    {
                        this[x + 3, y] = 55;
                    }
                    if (x + 3 < 49)
                    {
                        this[x + 4, y] = (byte)(Roll(1, 2) + 55);
                    }
                }
            }
            if (x + 4 < 49)
            {
                this[x + 5, y] = 52;
            }
            x++;
        }
    }

    // combatst.pas:PlotFord, lines 316-327 (it also resets the ford chance, done by the caller).
    private void PlotFord(int x, int y)
    {
        this[x, y] = 58;
        if (x < 49)
        {
            this[x + 1, y] = (byte)(Roll(1, 2) + 58);
            if (x + 1 < 49)
            {
                this[x + 2, y] = (byte)(Roll(1, 2) + 58);
            }
            if (x + 2 < 49)
            {
                this[x + 3, y] = 61;
            }
        }
    }

    // combatst.pas:PlaceTrees, lines 359-388.
    private void PlaceTrees()
    {
        if ((TerrainClass & 0x80) != 0)
        {
            return;
        }

        var chance = 5;
        if ((TerrainClass & 0x02) != 0)
        {
            chance -= 3;
        }
        if ((TerrainClass & 0x04) != 0)
        {
            chance -= 3;
        }
        if ((TerrainClass & 0x40) != 0)
        {
            chance += 2;
        }
        if ((TerrainClass & 0x08) != 0)
        {
            chance += 5;
        }
        if (chance < 0)
        {
            chance = 1;
        }

        for (var x = 0; x <= 49; x++)
        {
            for (var y = 1; y <= 24; y++)
            {
                if (IsOpen(x, y) && IsOpen(x, y - 1) && Roll(1, 100) <= chance)
                {
                    if (Roll(1, 100) <= chance)
                    {
                        this[x, y] = (byte)(Roll(1, 2) + 41);
                    }
                    else
                    {
                        this[x, y - 1] = (byte)(Roll(1, 5) + 31);
                        this[x, y] = (byte)(Roll(1, 5) + 36);
                    }
                }
            }
        }
    }

    // combatst.pas:ScatterFeatures, lines 390-430.
    private void ScatterFeatures()
    {
        var score = 50;
        if ((TerrainClass & 0x10) != 0)
        {
            score += 10;
        }
        if ((TerrainClass & 0x20) != 0)
        {
            score += 30;
        }
        if ((TerrainClass & 0x40) != 0)
        {
            score += 20;
        }
        if ((TerrainClass & 0x04) != 0)
        {
            score -= 10;
        }
        if ((TerrainClass & 0x02) != 0)
        {
            score -= 20;
        }
        if ((TerrainClass & 0x80) != 0)
        {
            score -= 50;
        }

        var bands = score switch
        {
            >= -30 and <= 9 => (0, 0, 0, 30, 15),
            >= 10 and <= 29 => (0, 1, 5, 20, 10),
            >= 30 and <= 69 => (0, 2, 5, 10, 5),
            >= 70 and <= 89 => (10, 2, 10, 10, 1),
            >= 90 and <= 110 => (15, 5, 15, 10, 1),
            _ => ((int, int, int, int, int)?)null,
        };
        if (bands is not { } b)
        {
            return;
        }

        for (var x = 0; x <= 49; x++)
        {
            for (var y = 0; y <= 24; y++)
            {
                if (IsOpen(x, y))
                {
                    ScatterOneCell(x, y, b.Item1, b.Item2, b.Item3, b.Item4, b.Item5);
                }
            }
        }
    }

    // combatst.pas:ScatterOneCell, lines 397-415.
    // SOURCE DEFECT: combatst.pas:405 (inside ScatterOneCell) tests the third band as firstChance + secondChance + 1
    // instead of + thirdChance, so that band is always 1 wide and thirdChance widens the
    // fourth band (CS-D3); kept, as the user has not asked for a fix.
    private void ScatterOneCell(int x, int y, int first, int second, int third, int fourth, int fifth)
    {
        var roll = Roll(1, 100);
        if (roll <= first)
        {
            this[x, y] = (byte)(Roll(1, 2) + 49);
        }
        else if (roll <= first + second)
        {
            this[x, y] = 44;
        }
        else if (roll <= first + second + 1)
        {
            this[x, y] = (byte)(Roll(1, 5) + 44);
        }
        else if (roll <= first + second + third + fourth)
        {
            this[x, y] = 68;
        }
        else if (roll <= first + second + third + fourth + fifth)
        {
            this[x, y] = (byte)(Roll(1, 6) + 61);
        }
    }
}
