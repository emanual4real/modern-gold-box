using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

// Expectations come from eclvm.pas:EclEncounter, lines 1235-1416.
public sealed class EclEncounterMenuTests
{
    private const int Combat = EclEncounterMenu.CombatSelection;
    private const int Wait = EclEncounterMenu.WaitSelection;
    private const int Flee = EclEncounterMenu.FleeSelection;
    private const int Advance = EclEncounterMenu.AdvanceSelection;
    private const int Parlay = EclEncounterMenu.ParlaySelection;

    [Theory]
    [InlineData(2, 2, 2)]
    [InlineData(2, 1, 1)]
    [InlineData(0, 2, 0)]
    public void StartingDistanceIsTheSmallerOfWantedAndOpen(
        ushort wanted,
        byte open,
        ushort expected)
    {
        // Lines 1269-1271.
        Assert.Equal(
            expected,
            EclEncounterMenu.StartingDistance(wanted, open));
    }

    [Theory]
    [InlineData(0, true, "~COMBAT ~WAIT ~FLEE ~PARLAY")]
    [InlineData(1, false, "~COMBAT ~WAIT ~FLEE ~PARLAY")]
    [InlineData(1, true, "~COMBAT ~WAIT ~FLEE ~ADVANCE")]
    public void MenuShowsParlayAtZeroOrOutside3d(
        ushort distance,
        bool view3d,
        string expected)
    {
        // Lines 1310-1313.
        Assert.Equal(expected, EclEncounterMenu.Menu(distance, view3d));
    }

    [Theory]
    [InlineData(0, true, Advance, Parlay)]
    [InlineData(2, false, Advance, Parlay)]
    [InlineData(2, true, Advance, Advance)]
    [InlineData(0, true, Flee, Flee)]
    [InlineData(0, true, 255, 255)]
    public void FourthEntryAnswersParlayWhenParlayIsShown(
        ushort distance,
        bool view3d,
        int selection,
        int expected)
    {
        // Line 1315.
        Assert.Equal(
            expected,
            EclEncounterMenu.NormalizeSelection(selection, distance, view3d));
    }

    [Theory]
    [InlineData(0, "A", "B", "C", "A")]
    [InlineData(1, "A", "B", "C", "B")]
    [InlineData(2, "A", "B", "C", "C")]
    [InlineData(0, "", "", "C", "C")]
    [InlineData(1, "A", "", "", "A")]
    [InlineData(2, "", "B", "", "B")]
    [InlineData(2, "A", "", "", "A")]
    [InlineData(1, "", "", "", "")]
    public void MessageIsTheDistancesOrTheNextNonEmpty(
        ushort distance,
        string near,
        string middle,
        string far,
        string expected)
    {
        // Lines 1280-1307.
        Assert.Equal(
            expected,
            EclEncounterMenu.SelectMessage(distance, [near, middle, far]));
    }

    [Theory]
    [InlineData(Combat, 1)]
    [InlineData(Wait, 1)]
    [InlineData(Advance, 1)]
    [InlineData(Parlay, 1)]
    public void ReactionZeroFightsUnlessThePartyFlees(
        int selection,
        ushort expected)
    {
        // Lines 1318-1324.
        var step = Resolve(0, selection, distance: 2);

        Assert.Equal(expected, step.Result);
        Assert.False(step.Repeat);
    }

    [Theory]
    [InlineData(12, 2)]
    [InlineData(11, 1)]
    public void ReactionZeroFleeNeedsTheSlowestToReachArgument13(
        byte slowest,
        ushort expected)
    {
        // Lines 1321-1324: loMove >= fleePar (12).
        var step = Resolve(0, Flee, distance: 1, slowest: slowest);

        Assert.Equal(expected, step.Result);
    }

    [Fact]
    public void ReactionOneWaitRepeatsWithBothSidesWait()
    {
        // Lines 1328-1332.
        var step = Resolve(1, Wait, distance: 2);

        Assert.Null(step.Result);
        Assert.True(step.Repeat);
        Assert.Equal((ushort)2, step.Distance);
        Assert.Equal(EclEncounterMenu.BothSidesWait, step.Message);
        Assert.False(step.RedisplayMonster);
    }

    [Theory]
    [InlineData(1, Combat, 1)]
    [InlineData(1, Flee, 2)]
    [InlineData(3, Combat, 1)]
    [InlineData(3, Flee, 2)]
    [InlineData(4, Combat, 1)]
    [InlineData(4, Flee, 2)]
    public void CombatAndFleeWriteTheirResult(
        byte reaction,
        int selection,
        ushort expected)
    {
        // Lines 1327, 1333, 1374, 1385, 1398 and 1408.
        var step = Resolve(reaction, selection, distance: 1);

        Assert.Equal(expected, step.Result);
        Assert.False(step.Repeat);
    }

    [Theory]
    [InlineData(1, Advance)]
    [InlineData(1, Parlay)]
    [InlineData(3, Wait)]
    [InlineData(3, Advance)]
    [InlineData(3, Parlay)]
    [InlineData(4, Wait)]
    [InlineData(4, Advance)]
    [InlineData(4, Parlay)]
    public void ApproachLowersTheDistanceAndRepeats(
        byte reaction,
        int selection)
    {
        // Lines 1334-1351, 1375-1394 and 1399-1406.
        var step = Resolve(reaction, selection, distance: 2);

        Assert.Null(step.Result);
        Assert.True(step.Repeat);
        Assert.Equal((ushort)1, step.Distance);
        Assert.Null(step.Message);
        Assert.True(step.RedisplayMonster);
    }

    [Theory]
    [InlineData(1, Advance)]
    [InlineData(3, Wait)]
    [InlineData(3, Advance)]
    public void ApproachAtDistanceZeroWaits(byte reaction, int selection)
    {
        // Lines 1340-1342 and 1381-1383.
        var step = Resolve(reaction, selection, distance: 0);

        Assert.Null(step.Result);
        Assert.True(step.Repeat);
        Assert.Equal((ushort)0, step.Distance);
        Assert.Equal(EclEncounterMenu.BothSidesWait, step.Message);
    }

    [Theory]
    [InlineData(1, Parlay)]
    [InlineData(3, Parlay)]
    [InlineData(4, Wait)]
    [InlineData(4, Advance)]
    [InlineData(4, Parlay)]
    public void AtDistanceZeroParlayIsAgreed(byte reaction, int selection)
    {
        // Lines 1345-1346, 1387-1388 and 1400-1401.
        var step = Resolve(reaction, selection, distance: 0);

        Assert.Equal(EclEncounterMenu.Parlay, step.Result);
        Assert.False(step.Repeat);
    }

    [Theory]
    [InlineData(Wait)]
    [InlineData(Flee)]
    [InlineData(Advance)]
    [InlineData(Parlay)]
    public void ReactionTwoMonstersFleeFromAnythingButCombat(int selection)
    {
        // Lines 1364-1370.
        var step = Resolve(2, selection, distance: 1);

        Assert.Equal(EclEncounterMenu.MonstersFlee, step.Result);
        Assert.Equal(EclEncounterMenu.MonstersFleeMessage, step.Message);
        Assert.False(step.Repeat);
    }

    [Theory]
    [InlineData(11, 0)]
    [InlineData(12, 1)]
    [InlineData(13, 1)]
    public void ReactionTwoCombatFleesOnlyWhenArgument14ExceedsFastest(
        byte fastest,
        ushort expected)
    {
        // Lines 1356-1363: fleeMon (12) > hiMove writes 0.
        var step = Resolve(2, Combat, distance: 1, fastest: fastest);

        Assert.Equal(expected, step.Result);
        Assert.Equal(
            expected == 0 ? EclEncounterMenu.MonstersFleeMessage : null,
            step.Message);
    }

    [Theory]
    [InlineData(5, Combat)]
    [InlineData(0, 255)]
    public void UnmatchedReactionOrSelectionEndsWithoutResult(
        byte reaction,
        int selection)
    {
        // Lines 1317-1410 match no case. Selection 255 cannot come from the
        // menu (line 1316 always reads resp[0-4]); the port's guard ends
        // the menu without a result for it.
        var step = Resolve(reaction, selection, distance: 1);

        Assert.Null(step.Result);
        Assert.False(step.Repeat);
        Assert.Equal((ushort)1, step.Distance);
    }

    private static EclEncounterMenuStep Resolve(
        byte reaction,
        int selection,
        ushort distance,
        byte fastest = 12,
        byte slowest = 12) =>
        EclEncounterMenu.Resolve(
            new(
                0x23,
                2,
                0x29,
                0x7F79,
                Enumerable.Repeat(reaction, 5).ToArray(),
                ["", "", ""],
                12,
                12),
            selection,
            distance,
            fastest,
            slowest);
}
