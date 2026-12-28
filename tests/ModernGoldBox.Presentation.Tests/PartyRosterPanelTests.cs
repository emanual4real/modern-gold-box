using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// charhlp.pas:DisplayParty (517-563), DisplayCreatureName (1040-1053), PrintArmorClass and PrintHitPoints, on a synthetic party member.
public sealed class PartyRosterPanelTests
{
    private sealed class Member(string name) : IPartyMember
    {
        public string Name { get; } = name;
        public bool InPlay { get; set; } = true;
        public bool ReadyToTrain { get; set; }
        public bool IsOpponent { get; set; }
        public int CurrentHitPoints { get; set; } = 12;
        public int MaximumHitPoints { get; set; } = 12;
        public int ArmorClass { get; set; } = 5;
    }

    // Every glyph a solid block: a cell's first pixel shows the foreground color.
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static int At(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8];

    // charhlp.pas:PrintCreatureMessage (1009-1027): the window is cleared, the name is under its top row, the message under that.
    [Fact]
    public void ACreaturesMessageIsItsNameThenTheTextInTheClearedWindow()
    {
        var canvas = new IndexedCanvas(320, 200);
        canvas.Fill(8, 17 * 8, 8, 8, 4);

        new PartyRosterPanel(Text()).PrintCreatureMessage(canvas, new Member("Tas"), "is cured.", InterfaceState.ShopTemple);

        Assert.Equal((0, 11, 10), (At(canvas, 1, 17), At(canvas, 1, 18), At(canvas, 1, 19)));
    }

    [Fact]
    public void TheMainMenuListStartsInColumnOneAndKeepsItsBounds()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyRosterPanel(Text());

        panel.DisplayParty(canvas, [new Member("Tas"), new Member("Flint")], -1, InterfaceState.MainMenu, false);

        Assert.Equal(15, At(canvas, 1, 2));
        Assert.Equal(11, At(canvas, 1, 4));
        Assert.Equal(new PartyPanelBounds(1, 38, 4, 5), panel.Bounds);
    }

    [Theory]
    [InlineData(false, false, false, 11)]
    [InlineData(true, false, false, 11)]
    [InlineData(false, true, false, 13)]
    public void TheNameColorFollowsTheMember(bool opponent, bool ready, bool outOfPlay, byte expected)
    {
        var canvas = new IndexedCanvas(320, 200);
        var member = new Member("Tas") { IsOpponent = opponent, ReadyToTrain = ready, InPlay = !outOfPlay };

        new PartyRosterPanel(Text()).DisplayParty(canvas, [member], -1, InterfaceState.MainMenu, false);

        Assert.Equal(expected, At(canvas, 1, 4));
    }

    [Fact]
    public void AnOpponentIsYellowInCombatAndAMemberOutOfPlayIsLightRed()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyRosterPanel(Text());

        panel.DisplayCreatureName(canvas, new Member("Orc") { IsOpponent = true }, 1, 4, false, InterfaceState.InCombat);
        panel.DisplayCreatureName(canvas, new Member("Tas") { InPlay = false }, 1, 5, false, InterfaceState.MainMenu);

        Assert.Equal(14, At(canvas, 1, 4));
        Assert.Equal(12, At(canvas, 1, 5));
    }

    [Fact]
    public void HurtHitPointsAreYellowAndTheHighlightedNameIsWhite()
    {
        var canvas = new IndexedCanvas(320, 200);

        new PartyRosterPanel(Text()).DisplayParty(
            canvas, [new Member("Tas") { CurrentHitPoints = 3 }, new Member("Flint")], 1, InterfaceState.MainMenu, false);

        Assert.Equal(14, At(canvas, 38, 4));
        Assert.Equal(15, At(canvas, 1, 5));
    }
}
