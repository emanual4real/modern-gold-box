using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Import;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from DKK combatst.pas:InitCreatureCombatData (481-504) and CombatStart (821-865) and
// cbtacts.pas:UpdateHostileHpPercent (1342-1361).
public sealed class CombatStartTests
{
    private static CombatArena Arena(byte terrain = 23) =>
        new(Enumerable.Repeat(terrain, CombatArena.Width * CombatArena.Height).ToArray());

    private static readonly PlacementSettings Overland = new(GridDirection.North, 2);

    private static DeathKnightsCharacter Creature(sbyte side, byte hitPoints = 10, bool enabled = true, byte morale = 0)
    {
        var character = new ChampionsCharacterImporter()
            .ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        return character.With(_w => {
            _w.Enabled = enabled;
            _w.Identity = character.Identity.With(_w => { _w.Npc = morale; });
            _w.HitPoints = character.HitPoints.With(_w => { _w.Current = hitPoints; _w.Maximum = 10; });
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         });
    }

    [Fact]
    public void TheFightStartsAtRoundZeroWithTheRoundLimitOfFifteen()
    {
        var state = CombatStart.Begin(Arena(), [Creature(0), Creature(1)], 1, Overland, 40);

        Assert.True(state.InCombat);
        Assert.Equal(0, state.RoundNumber);
        Assert.Equal(15, state.RoundLimit);
        Assert.Equal(0, state.CurrentAttackRoll);
        Assert.Equal(0, state.AttackedAllies);
        Assert.All(state.Combatants, c => Assert.Equal(0, c.TurnAttempts));
    }

    [Theory]
    [InlineData(0, 40 + 0x80)]
    [InlineData(103, 40 + 0x80)]
    [InlineData(50, 50)]
    public void AFriendlyCreatureOutsideThePartyWithoutMoraleTakesTheZonesBase(int morale, int expected)
    {
        // combatst.pas:497-500: only a side-0 creature past the party's size, with no morale or one above 102.
        var state = CombatStart.Begin(Arena(), [Creature(0), Creature(0, morale: (byte)morale)], 1, Overland, 40);

        Assert.True(state.Combatants[0].IsPartyMember);
        Assert.False(state.Combatants[1].IsPartyMember);
        Assert.Equal(expected, state.Combatants[1].Character.Identity.Npc);
    }

    [Fact]
    public void AMonstersMoraleIsLeftAlone()
    {
        var state = CombatStart.Begin(Arena(), [Creature(0), Creature(1, morale: 0)], 1, Overland, 40);

        Assert.Equal(0, state.Combatants[1].Character.Identity.Npc);
    }

    [Fact]
    public void TheHostilePercentIsTheirHitPointsInStepsOfFive()
    {
        // 15 of 30 is half: (20 * 15 / 30) * 5 = 50. A disabled hostile counts its maximum only.
        var state = CombatStart.Begin(
            Arena(),
            [Creature(0), Creature(1, 10), Creature(1, 5, enabled: false), Creature(1, 5)],
            1,
            Overland,
            40);

        Assert.Equal(50, state.HostileHpPercent);
    }

    [Fact]
    public void MonstersThatFindNoSquareLeaveTheFight()
    {
        var state = CombatStart.Begin(Arena(22), [Creature(0), Creature(1), Creature(1)], 1, Overland, 40);

        Assert.Equal([1, 2], state.RemovedIndexes);
        var member = Assert.Single(state.Combatants);
        Assert.False(member.Placed);
    }

    [Fact]
    public void ADisabledPartyMemberLeavesABody()
    {
        var state = CombatStart.Begin(Arena(), [Creature(0), Creature(0, enabled: false), Creature(1)], 2, Overland, 40);

        var body = Assert.Single(state.Bodies);
        Assert.Equal(31, state.Arena.TerrainId(body.X, body.Y));
    }

    [Fact]
    public void ADemosMonstersStartTwoCellsAhead()
    {
        // combatst.pas:705: demoMode sets the distance to 2 whatever the script asked for.
        CombatState Begin(int distance, bool demo) => CombatStart.Begin(
            Arena(), [Creature(0), Creature(1)], 1, new(GridDirection.North, distance, DemoMode: demo), 40);

        var demo = Begin(0, demo: true).Combatants[1];
        var two = Begin(2, demo: false).Combatants[1];

        Assert.Equal((two.X, two.Y), (demo.X, demo.Y));
    }
}
