using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatCreatureGridTests
{
    // gdconsts.pas:555-559 iconDelta: size 1 one cell, 2 adds (0,+1),
    // 3 adds (+1,0), 4 adds (+1,0), (0,+1) and (+1,+1). Size 0 is the
    // port's one-cell normalization (combatst.pas:772 would leave it off
    // the grid).
    [Theory]
    [InlineData(0, new[] { 0, 0 })]
    [InlineData(1, new[] { 0, 0 })]
    [InlineData(2, new[] { 0, 0, 0, 1 })]
    [InlineData(3, new[] { 0, 0, 1, 0 })]
    [InlineData(4, new[] { 0, 0, 1, 0, 0, 1, 1, 1 })]
    public void FillsEveryFootprintTile(byte iconSize, int[] offsets)
    {
        var creature = Creature(1, new(10, 10), iconSize);
        var grid = CombatCreatureGrid.Build([creature]);
        var covered = new HashSet<(int, int)>();
        for (var index = 0; index < offsets.Length; index += 2)
        {
            covered.Add((10 + offsets[index], 10 + offsets[index + 1]));
        }

        for (var y = 8; y <= 13; y++)
        {
            for (var x = 8; x <= 13; x++)
            {
                Assert.Equal(
                    covered.Contains((x, y)) ? creature : null,
                    grid.GetOccupant(x, y));
            }
        }
    }

    // cbtmap.pas:566 CreatureDowned and fxengine.pas:672
    // PutOutOfPlayWithStatus zero the icon size of a creature put out of
    // play; an Exploded creature keeps it until ProcessExplodingCreatures
    // (cbtacts.pas:358-359, fxengine.pas:1133-1135).
    [Theory]
    [InlineData(CreatureStatus.Unconscious, false)]
    [InlineData(CreatureStatus.Dying, false)]
    [InlineData(CreatureStatus.Dead, false)]
    [InlineData(CreatureStatus.Stoned, false)]
    [InlineData(CreatureStatus.Running, false)]
    [InlineData(CreatureStatus.Gone, false)]
    [InlineData(CreatureStatus.Removed, false)]
    [InlineData(CreatureStatus.Exploded, true)]
    public void OutOfPlayCreaturesLeaveTheGridExceptExploded(
        CreatureStatus status,
        bool onGrid)
    {
        var creature = Creature(1, new(5, 5));
        creature.Character.InPlay = false;
        creature.Character.Status = status;

        var grid = CombatCreatureGrid.Build([creature]);

        Assert.Equal(onGrid ? creature : null, grid.GetOccupant(5, 5));
    }

    // cbtmap.pas:238-242: slots are written in order, so the later slot
    // owns a shared cell.
    [Fact]
    public void LaterCombatantOwnsSharedCell()
    {
        var first = Creature(1, new(5, 5), 4);
        var second = Creature(2, new(6, 6));

        var grid = CombatCreatureGrid.Build([first, second]);

        Assert.Same(second, grid.GetOccupant(6, 6));
        Assert.Same(first, grid.GetOccupant(5, 5));
    }

    // cbtmap.pas:251-256: outside 0..49 x 0..24 the contents are 0.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(50, 0)]
    [InlineData(0, 25)]
    public void OffArenaCellsAreEmpty(int x, int y)
    {
        var grid = CombatCreatureGrid.Build(
            [Creature(1, new(0, 0)), Creature(2, new(49, 24))]);

        Assert.Null(grid.GetOccupant(x, y));
    }

    internal static CombatantState Creature(
        int id,
        CombatPosition position,
        byte iconSize = 1,
        CombatSide side = CombatSide.Player)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Creature {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Appearance = new() { IconDimensions = iconSize },
            Progression = new() { MovementBase = 12 },
        };
        return new(character, side, position, side == CombatSide.Player);
    }
}
