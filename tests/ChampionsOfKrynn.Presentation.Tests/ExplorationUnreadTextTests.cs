using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationUnreadTextTests
{
    // The user's override of eclvm.pas:EclPrint, lines 417-426.
    [Fact]
    public void PrintClearWaitsBeforeReplacingUnreadText()
    {
        var handler = new ExplorationEclEventHandler();
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[0x40],
                0));
        handler.Handle(Print("first", clear: true), session);

        Assert.Throws<EclInteractionRequiredException>(
            () => handler.Handle(Print("second", clear: true), session));
        Assert.Equal(["first"], handler.Messages);

        handler.Reset();

        Assert.Equal(["second"], handler.Messages);
        Assert.True(handler.HasUnreadText);
    }

    [Fact]
    public void PrintClearAfterADismissedMessageDoesNotWait()
    {
        var handler = new ExplorationEclEventHandler();
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[0x40],
                0));
        handler.Handle(Print("first", clear: true), session);
        handler.Reset();

        handler.Handle(Print("second", clear: true), session);

        Assert.Equal(["second"], handler.Messages);
    }

    private static EclEvent Print(string text, bool clear) =>
        new(EclEventKind.Print, Text: text, Clear: clear);
}
