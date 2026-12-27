using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK) AnimateMissile 1286-1352 and charhlp.pas CopyIconFacing 1056-1071,
// BuildIconFacings 1073-1079 and CombatAnimateMovingIcon 1081-1252.
public sealed class MissileFlightTests
{
    private static RoundCreature At(int x, int y) => new(CombatRollsTests.Character(saves: 10)) { X = x, Y = y };

    [Theory]
    [InlineData(0, 13, 0, false)] // north: cell (0 mod 4) + 13, half 0 div 4
    [InlineData(2, 15, 0, false)]
    [InlineData(4, 13, 1, false)] // south: half 1
    [InlineData(6, 15, 1, false)]
    [InlineData(1, 14, 0, false)] // northeast: cell 14 half 0, unmirrored
    [InlineData(7, 14, 0, true)] // northwest: mirrored
    [InlineData(3, 14, 1, false)] // southeast: half 1
    [InlineData(5, 14, 1, true)] // southwest: half 1, mirrored
    public void AnArrowFliesInTheFacingOfTheShot(byte direction, byte cell, byte half, bool mirror)
    {
        var (frames, pace, sounds) = MissileFlight.Describe(30, direction);

        Assert.Equal([new MissileFrame(cell, half, mirror)], frames);
        Assert.Equal(10, pace);
        Assert.Equal([MissileFlight.MissileSound, MissileFlight.MissileSound], sounds);
    }

    [Theory]
    [InlineData(2, 16, MissileFlight.DamageSound)]
    [InlineData(3, 16, MissileFlight.DamageSound)]
    [InlineData(6, 16, MissileFlight.DamageSound)]
    [InlineData(54, 17, MissileFlight.MissileSound2)]
    [InlineData(55, 17, MissileFlight.MissileSound2)]
    public void ASpinningThingTurnsThroughFourPictures(byte itemType, byte cell, ushort sound)
    {
        var (frames, pace, sounds) = MissileFlight.Describe(itemType, 2);

        Assert.Equal(
            [new MissileFrame(cell, 0, false), new MissileFrame(cell, 0, true), new MissileFrame(cell, 1, true), new MissileFrame(cell, 1, false)],
            frames);
        Assert.Equal(50, pace);
        Assert.Equal([MissileFlight.MissileSound, sound], sounds);
    }

    [Theory]
    [InlineData(28, 21, 10, MissileFlight.MissileSound2)]
    [InlineData(29, 21, 10, MissileFlight.MissileSound2)]
    [InlineData(67, 21, 10, MissileFlight.MissileSound2)]
    [InlineData(1, 20, 20, MissileFlight.DamageSound)]
    public void TheOtherShotsHaveTwoPictures(byte itemType, byte cell, int expectedPace, ushort sound)
    {
        var (frames, pace, sounds) = MissileFlight.Describe(itemType, 0);

        Assert.Equal([new MissileFrame(cell, 0, false), new MissileFrame(cell, 1, false)], frames);
        Assert.Equal(expectedPace, pace);
        Assert.Equal([MissileFlight.MissileSound, sound], sounds);
    }

    [Fact]
    public void TheFlightGoesInThirdsOfACellAndEndsOnTheDefender()
    {
        var flight = MissileFlight.Plan(30, At(10, 5), At(13, 5));

        Assert.NotNull(flight);
        // Nine thirds of a cell: eight positions on the way (the source stops one short), then the defender's cell.
        Assert.Equal(9, flight.Positions.Count);
        Assert.Equal((31, 15), flight.Positions[0]);
        Assert.Equal((38, 15), flight.Positions[7]);
        Assert.Equal((39, 15), flight.Positions[^1]);
    }

    [Fact]
    public void OnlyTheSameCellHasNoFlight()
    {
        // charhlp.pas:1117-1118: one cell is three steps, a list of four entries, which is enough; no step gives none.
        Assert.NotNull(MissileFlight.Plan(30, At(10, 5), At(11, 5)));
        Assert.Null(MissileFlight.Plan(30, At(10, 5), At(10, 5)));
    }

    [Fact]
    public void ASpellBoltIsFourPicturesAtPaceThirty()
    {
        // magic.pas:1033-1049: BuildIconFacings(18), CombatAnimateMovingIcon(..., 4, 30), the sound of the spell.
        var flight = MissileFlight.PlanSpell(2, 10, 5, 13, 5, true);

        Assert.NotNull(flight);
        Assert.Equal(30, flight.Pace);
        Assert.Equal(4, flight.Frames.Count);
        Assert.All(flight.Frames, frame => Assert.Equal(18, frame.Cell));
        Assert.Equal([MissileFlight.SpellSound], flight.Sounds);
        Assert.Null(flight.Burst);
    }

    [Theory]
    [InlineData(47, MissileFlight.FireballSound)]
    [InlineData(51, MissileFlight.LightningSound)]
    [InlineData(2, MissileFlight.SpellSound)]
    public void TheBoltHasTheSoundOfItsSpell(byte spell, ushort sound)
    {
        Assert.Equal([sound], MissileFlight.PlanSpell(spell, 10, 5, 14, 5, true)!.Sounds);
    }

    [Theory]
    [InlineData(34, true, 26, 1)] // stinking cloud
    [InlineData(91, true, 27, 1)] // cloudkill
    [InlineData(47, false, 24, 2)] // fireball on the overland map
    [InlineData(47, true, 24, 3)] // fireball in a dungeon
    [InlineData(64, true, 24, 2)] // delayed fireball is always the small one
    [InlineData(108, true, 24, 3)] // delay blast fireball
    [InlineData(87, true, 25, 2)] // ice storm
    public void AnAreaSpellBurstsAtItsTarget(byte spell, bool inDungeon, byte cell, int radius)
    {
        // magic.pas:1052-1062.
        var burst = MissileFlight.PlanSpell(spell, 10, 5, 14, 6, inDungeon)!.Burst;

        Assert.Equal(new ScatterBurst(cell, radius, 14, 6, MissileFlight.FireballSound), burst);
    }

    [Fact]
    public void ABurstOnTheCastersOwnCellHasNoFlightBeforeIt()
    {
        var flight = MissileFlight.PlanSpell(47, 10, 5, 10, 5, true);

        Assert.NotNull(flight);
        Assert.Empty(flight.Positions);
        Assert.NotNull(flight.Burst);
        // charhlp.pas:1117-1118: a list under four gives no flight, but magic.pas:1036-1041 send the spell's sound before it either way.
        var prayer = MissileFlight.PlanSpell(2, 10, 5, 10, 5, true)!;
        Assert.Empty(prayer.Positions);
        Assert.Null(prayer.Burst);
        Assert.Single(prayer.Sounds);
    }

    [Fact]
    public void TheBoltsOfTheTargetsAfterTheFirstHaveNoBurst()
    {
        // magic.pas:1259-1264.
        Assert.Null(MissileFlight.PlanSpell(47, 10, 5, 14, 5, true, withBurst: false)!.Burst);
    }
}
