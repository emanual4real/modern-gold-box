using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

// Expectations come from eclvm.pas:EclParlay, lines 1419-1440.
public sealed class EclParlayMenuTests
{
    private const ushort ResultAddress = 0x7F79;

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 20)]
    [InlineData(2, 30)]
    [InlineData(3, 40)]
    [InlineData(4, 50)]
    public void AnswerPicksTheAttitudesValue(int selection, ushort expected)
    {
        // Line 1436: value := vals[sel].
        Assert.Equal(
            expected,
            EclParlayMenu.Value([10, 20, 30, 40, 50], selection));
    }

    [Fact]
    public void ValueKeepsOnlyTheLowByte()
    {
        // Lines 1424 and 1431: vals is an array of Byte filled from
        // GetEclVar's words.
        Assert.Equal(
            (ushort)0x34,
            EclParlayMenu.Value([0x1234, 0, 0, 0, 0], 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(255)]
    public void AnswerOutsideTheMenuIsRejected(int selection)
    {
        // The five hotkeys are distinct and Enter alone is refused
        // (line 1433), so MenuHorizontalCharacterSelect answers 0-4.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => EclParlayMenu.Value([1, 2, 3, 4, 5], selection));
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(2, 9)]
    [InlineData(4, 0)]
    public void ResumeWritesTheChosenValueAndContinues(
        ushort selection,
        ushort expected)
    {
        // Lines 1428-1437: the script pauses on the menu, then the chosen
        // value is written as a word at argument 6's raw address. Then
        // EXIT. The old contents of the address are overwritten.
        var session = CreateSession(
        [
            0x2C,
            0, 7, 0, 8, 0, 9, 0, 1, 0, 0,
            1, 0x79, 0x7F,
            0x00,
        ]);
        session.Memory.WriteWord(ResultAddress, 0xFFFF);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new InteractionHandler());
        var interaction = Assert.Throws<EclInteractionRequiredException>(
            () => coordinator.Run(session));
        Assert.Equal(EclEventKind.Parlay, interaction.EclEvent.Kind);

        var result = coordinator.Resume(
            session,
            interaction.EclEvent,
            new(Number: selection));

        Assert.True(result.Stopped);
        Assert.Equal(expected, session.Memory.ReadWord(ResultAddress));
    }

    [Fact]
    public void ResumeRequiresTheAnswer()
    {
        var session = CreateSession(
        [
            0x2C,
            0, 1, 0, 2, 0, 3, 0, 4, 0, 5,
            1, 0x79, 0x7F,
            0x00,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new InteractionHandler());
        var interaction = Assert.Throws<EclInteractionRequiredException>(
            () => coordinator.Run(session));

        Assert.Throws<InvalidOperationException>(
            () => coordinator.Resume(
                session,
                interaction.EclEvent,
                new()));
    }

    private static EclSession CreateSession(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[0x40];
        instructions.CopyTo(code, headerLength);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }

    private sealed class InteractionHandler : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session) =>
            throw new EclInteractionRequiredException(eclEvent, session);
    }
}
