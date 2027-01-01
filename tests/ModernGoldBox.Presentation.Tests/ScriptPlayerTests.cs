using ModernGoldBox.Scripting;

namespace ModernGoldBox.Presentation.Tests;

public sealed class ScriptPlayerTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static IEnumerable<ScriptEvent> Run(Action<ScriptEvent> seen, params ScriptEvent[] events)
    {
        foreach (var item in events)
        {
            yield return item;
            seen(item);
        }
    }

    [Fact]
    public void TextAloneEndsTheRun()
    {
        var player = new ScriptPlayer(Text());
        player.Start(new IndexedCanvas(320, 200), Run(_ => { }, new TextEvent("Hello", true)));
        Assert.False(player.Active);
    }

    // eclvm.pas:EclExit (DKK 244-245): after a script ends the next text starts at the window's corner.
    [Fact]
    public void TextAfterAScriptEndedStartsAtTheCorner()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new TextEvent("Hello", true)));
        var after = player.Window.Column;

        player.Start(canvas, Run(_ => { }, new TextEvent("Hi", false) { CursorHome = true }));

        Assert.Equal((1 + 2, 17), (player.Window.Column, player.Window.Row));
        Assert.Equal(1 + 5, after);
    }

    // textrend.pas:323: with the slow text on, each character is followed by textDelay x 3 milliseconds, and the script waits for it.
    [Fact]
    public void TextIsWrittenACharacterAtATime()
    {
        var player = new ScriptPlayer(Text()) { TextDelay = 4 };
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new TextEvent("Hello", true), new TextEvent("Bye", false)));

        Assert.True(player.Active);
        player.Advance(canvas, 12 * 4);
        Assert.True(player.Active);
        player.Advance(canvas, 12);
        Assert.True(player.Active);
        player.Advance(canvas, 12 * 3);
        Assert.False(player.Active);
    }

    // eclvm.pas:EclVMenu (745-798): the prompt is written out, then the choices. None of it is left to be written later, where it
    // would show through another screen.
    [Fact]
    public void AVerticalMenusPromptIsWrittenBeforeItsChoices()
    {
        var player = new ScriptPlayer(Text()) { TextDelay = 4 };
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new MenuEvent(true, "Who goes there", ["One", "Two"]), new PartyDestroyedEvent(InCombat: true)));

        for (var character = 0; character < 20; character++)
        {
            player.Advance(canvas, 12);
        }
        // The prompt's first cell, column 1 of row 17, and the first choice under it.
        Assert.NotEqual(0, canvas.Pixels[17 * 8 * 320 + 8]);
        Assert.NotEqual(0, canvas.Pixels[19 * 8 * 320 + 8]);

        player.PressKey(canvas, '\r', false);
        player.Advance(canvas, 12 * 100);

        // The death message starts at column 2; column 1 is clear.
        Assert.All(Enumerable.Range(5 * 8, 18 * 8), line => Assert.Equal(0, canvas.Pixels[line * 320 + 8]));
    }

    // A script that is stopped takes its unwritten text with it.
    [Fact]
    public void ACancelledScriptsTextIsNotWrittenLater()
    {
        var player = new ScriptPlayer(Text()) { TextDelay = 4 };
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new TextEvent("Hello there", true)));

        player.Cancel();
        canvas.Clear(0);
        player.Start(canvas, Run(_ => { }, new PartyDestroyedEvent(InCombat: true)));

        Assert.Equal(0, canvas.Pixels[17 * 8 * 320 + 8]);
    }

    // eclmenu.pas:EclInflictDamage (915-921): a damage line that finds the window full waits for a key first.
    [Fact]
    public void ADamageLineWaitsForAKeyWhenTheWindowIsFull()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        var taken = 0;
        var lines = Enumerable.Range(1, 7).Select(n => (ScriptEvent)new TextEvent($"  M{n} dies. ", false, Damage: true));

        player.Start(canvas, Run(_ => taken++, [.. lines]));

        // Six rows are written; the seventh line waits.
        Assert.True(player.Active);
        Assert.Equal(6, taken);
        player.PressKey(canvas, 'x', false);
        Assert.False(player.Active);
        Assert.Equal(7, taken);
    }

    // eclvm.pas:EclWho, charhlp.pas:SelectChar: Up and Down move the member and ask again; Enter ends the prompt.
    [Fact]
    public void WhoMovesTheMemberWithUpAndDownAndEndsOnEnter()
    {
        var moves = new List<byte>();
        var player = new ScriptPlayer(Text()) { SelectAdjacent = moves.Add };
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new WhoEvent("Who will buy?")));
        Assert.True(player.Active);
        player.PressKey(canvas, (char)80, true);
        player.PressKey(canvas, (char)72, true);
        Assert.True(player.Active);
        Assert.Equal([(byte)80, (byte)72], moves);
        player.PressKey(canvas, '\r', false);
        Assert.False(player.Active);
    }

    // postcbt.pas:560-566: the screen is cleared, the host draws the frame, and any key ends it.
    [Fact]
    public void ADestroyedPartyGetsABlankScreenAndWaitsForAKey()
    {
        ScriptEvent? framed = null;
        var player = new ScriptPlayer(Text()) { Other = item => framed = item };
        var canvas = new IndexedCanvas(320, 200);
        canvas.Clear(7);
        var destroyed = new PartyDestroyedEvent(InCombat: true);

        player.Start(canvas, Run(_ => { }, destroyed));

        Assert.Same(destroyed, framed);
        Assert.Equal(0, canvas.Pixels[0]);
        Assert.True(player.Active);
        player.PressKey(canvas, 'x', false);
        Assert.False(player.Active);
    }

    // textrend.pas:389-422, ReadString: the line takes characters, Backspace takes one back, and the reply is upper case.
    [Fact]
    public void ATypedAnswerTakesTextUntilEnter()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        var input = new InputStringEvent();
        player.Start(canvas, Run(_ => { }, input));
        Assert.True(player.TakesText);

        foreach (var key in "ab-c\b\r")
        {
            player.PressKey(canvas, key, false);
        }

        Assert.Equal((false, "AB-"), (player.TakesText, input.Reply));
    }

    [Fact]
    public void ContinueWaitsForAKey()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new ContinueEvent()));
        Assert.True(player.Active);
        // DKK eclvm.pas:1097-1098: the continue prompt plays a picture that is up.
        Assert.True(player.AnimatesPicture);
        player.PressKey(canvas, '\r', false);
        Assert.False(player.Active);
    }

    // DKK menucore.pas:HandlePartyClick (242-263): a click on another member makes it current and the prompt stays; a click on the
    // current one accepts the word.
    [Fact]
    public void AClickOnThePartyListChoosesAMemberAndOnTheCurrentOneAnswers()
    {
        var current = 0;
        var player = new ScriptPlayer(Text()) { PartyList = () => (3, current), SelectMember = index => current = index };
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new WhoEvent("Who will buy?")));

        player.PressClick(canvas, 20, 6);

        Assert.Equal((2, true), (current, player.Active));

        player.PressClick(canvas, 20, 6);

        Assert.False(player.Active);
    }

    [Fact]
    public void YesNoAnswersYesOnEnter()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        var asked = new YesNoEvent();
        player.Start(canvas, Run(_ => { }, asked));
        Assert.True(player.Active);
        player.PressKey(canvas, '\r', false);
        Assert.False(player.Active);
        Assert.True(asked.Yes);
    }

    [Fact]
    public void OtherEventsGoToTheHost()
    {
        var player = new ScriptPlayer(Text());
        var got = new List<ScriptEvent>();
        player.Other = got.Add;
        player.Start(new IndexedCanvas(320, 200), Run(_ => { }, new PictureEvent(255)));
        Assert.Single(got);
        Assert.False(player.Active);
    }

    [Fact]
    public void CancelStopsTheRun()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new ContinueEvent()));
        player.Cancel();
        Assert.False(player.Active);
    }
}
