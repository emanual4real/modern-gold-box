using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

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

    [Fact]
    public void ContinueWaitsForAKey()
    {
        var player = new ScriptPlayer(Text());
        var canvas = new IndexedCanvas(320, 200);
        player.Start(canvas, Run(_ => { }, new ContinueEvent()));
        Assert.True(player.Active);
        player.PressKey(canvas, '\r', false);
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
