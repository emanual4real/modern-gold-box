using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Import;
using ModernGoldBox.Core;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from DKK combatst.pas:510-819 (QuadFullyOff, TryPlaceAt, FindPlacement, PlaceAllCreatures) and
// cbtmap.pas:ProbeDirection; CS-4 and CS-5 follow DKK (docs/krynn/dkk/compare/combatst.md).
public sealed class CombatPlacementTests
{
    private const byte Floor = 23;
    private const byte Wall = 22;

    private static CombatArena Arena(byte terrain) =>
        new(Enumerable.Repeat(terrain, CombatArena.Width * CombatArena.Height).ToArray());

    private static PlacementCreature Creature(sbyte side, bool enabled = true, bool party = true, byte icon = 1)
    {
        var character = new ChampionsCharacterImporter()
            .ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        return new PlacementCreature(
            character.With(_w => {
                _w.Enabled = enabled;
                _w.Combat = character.Combat.With(_w => { _w.Side = side; });
                _w.Appearance = character.Appearance.With(_w => { _w.IconDimensions = icon; });
             }),
            party);
    }

    private static PlacementSettings Settings(int facing = 0, int distance = 2, byte flags = 0, bool duel = false,
        bool demo = false) =>
        new(facing, distance, flags, duel, demo, Overland: true);

    [Fact]
    public void PartyAndMonstersAreAllPlacedOnDifferentCellsWithTheMonstersAhead()
    {
        var creatures = new[]
        {
            Creature(0), Creature(0), Creature(0),
            Creature(1, party: false), Creature(1, party: false),
        };

        var result = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(facing: 0, distance: 2));

        Assert.Equal(5, result.Creatures.Count);
        Assert.All(result.Creatures, c => Assert.True(c.Placed));
        Assert.Equal(5, result.Creatures.Select(c => (c.X, c.Y)).Distinct().Count());
        // Facing north, the monsters stand ahead: at smaller rows than the party.
        Assert.True(result.Creatures[3].Y < result.Creatures[0].Y);
        // The monsters face back at the party; the party faces its way (northwest for north).
        Assert.Equal(GridDirection.NorthWest, result.Creatures[0].Facing);
        Assert.Equal(GridDirection.SouthEast, result.Creatures[3].Facing);
    }

    [Fact]
    public void ADisabledPartyMemberLiesAsABodyOverTheTerrainItCovers()
    {
        var arena = Arena(Floor);
        var creatures = new[] { Creature(0), Creature(0, enabled: false), Creature(1, party: false) };

        var result = CombatPlacement.PlaceAll(arena, creatures, Settings());

        var body = Assert.Single(result.Bodies);
        Assert.Equal(Floor, body.CoveredTerrain);
        Assert.Equal(31, arena.TerrainId(body.X, body.Y));
        Assert.Equal(0, result.Creatures[1].IconSize);
    }

    [Fact]
    public void ADisabledMemberOfADuelIsNotPlacedAndADisabledMonsterLeaves()
    {
        var creatures = new[]
        {
            Creature(0), Creature(0, enabled: false), Creature(1, enabled: false, party: false), Creature(1, party: false),
        };

        var result = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(duel: true));

        // CS-5: DKK does not place it; a party member stays in the fight unplaced, a monster is removed.
        Assert.False(result.Creatures[1].Placed);
        Assert.Empty(result.Bodies);
        Assert.Single(result.Removed);
        Assert.Equal(2, result.Creatures.Count(c => c.Placed));
    }

    [Fact]
    public void MonstersComeFromTheDirectionTheScriptAllows()
    {
        var creatures = new[] { Creature(0), Creature(1, party: false) };

        // Bit 2 is the south: rotation starts after 0, so bit 1 (east) is tried and skipped, then bit 2.
        var result = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(facing: 0, flags: 0x04));

        Assert.True(result.Creatures[1].Y > result.Creatures[0].Y);
        Assert.Equal(GridDirection.NorthWest, result.Creatures[1].Facing);
    }

    [Fact]
    public void ADistanceOfZeroWithMonstersFromAnotherSideIsTreatedAsOne()
    {
        var creatures = new[] { Creature(0), Creature(1, party: false) };

        var zero = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(distance: 0, flags: 0x04));
        var one = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(distance: 1, flags: 0x04));

        Assert.Equal(one.Creatures.Select(c => (c.X, c.Y)), zero.Creatures.Select(c => (c.X, c.Y)));
    }

    [Fact]
    public void DemoModeUsesADistanceOfTwo()
    {
        var creatures = new[] { Creature(0), Creature(1, party: false) };

        var demo = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(distance: 0, demo: true));
        var two = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(distance: 2));

        Assert.Equal(two.Creatures.Select(c => (c.X, c.Y)), demo.Creatures.Select(c => (c.X, c.Y)));
    }

    [Fact]
    public void WhenNothingFitsMonstersLeaveAndPartyMembersStayUnplaced()
    {
        var creatures = new[] { Creature(0), Creature(1, party: false), Creature(1, party: false) };

        var result = CombatPlacement.PlaceAll(Arena(Wall), creatures, Settings());

        Assert.Equal(2, result.Removed.Count);
        var member = Assert.Single(result.Creatures);
        Assert.False(member.Placed);
    }

    [Fact]
    public void FlagsWithNoDirectionBitDoNotHang()
    {
        var creatures = new[] { Creature(0), Creature(1, party: false) };

        // SOURCE DEFECT in the Pascal (combatst.pas:766-769): it loops forever. The port keeps the party's facing.
        var result = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings(flags: 0x10));

        Assert.All(result.Creatures, c => Assert.True(c.Placed));
    }

    [Fact]
    public void ALargeCreatureNeedsAllFourCellsFree()
    {
        var creatures = new[] { Creature(0, icon: 4), Creature(0, icon: 4) };

        var result = CombatPlacement.PlaceAll(Arena(Floor), creatures, Settings());

        var a = result.Creatures[0];
        var b = result.Creatures[1];
        Assert.True(Math.Abs(a.X - b.X) >= 2 || Math.Abs(a.Y - b.Y) >= 2);
    }
}
