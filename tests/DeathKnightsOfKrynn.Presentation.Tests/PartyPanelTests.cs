using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class PartyPanelTests
{
    // Every glyph a solid block: a cell's first pixel shows the foreground color.
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static int At(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8];

    internal static DeathKnightsCharacter Member(
        string name,
        int armorClass = 5,
        byte hitPoints = 12,
        byte maximum = 12,
        bool enabled = true,
        byte levelUp = 0,
        sbyte side = 0) =>
        new(
            new Identity(name, Race.Human, CharacterClass.Fighter, 0, 0, 0, 0, 0, 0, 25, 0, 0, 0, 0),
            CreatureStatus.Okay,
            enabled,
            [],
            0,
            0,
            new HitPoints(hitPoints, maximum, maximum, maximum, 0),
            new Progression([1], [], 1, 0, 0, 0, levelUp),
            new Money(0, 0, 0),
            0,
            null,
            new CombatStats(0, 0, armorClass, armorClass, armorClass, 12, 12, 2, 2, [], [], [], 0, [], 0, 0, 0, false, 0, side, 0),
            new Appearance(0, 0, 0, 0, 0, []),
            0,
            0,
            [],
            []);

    // charhlp.pas:DisplayParty 517-563: the headers at rows 2, the members from row 4, the panel's bounds for the click rules.
    [Fact]
    public void ThePartyIsListedFromRowFourAndTheBoundsAreKept()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());

        panel.DisplayParty(canvas, [Member("Tas"), Member("Flint")], -1, InterfaceState.View3D, false);

        Assert.Equal(15, At(canvas, 17, 2));
        Assert.Equal(11, At(canvas, 17, 4));
        Assert.Equal(11, At(canvas, 17, 5));
        Assert.Equal(new PartyPanelBounds(17, 38, 4, 5), panel.Bounds);
    }

    // charhlp.pas:521-526: on the main menu the list starts at column 1; on the live overland map there is none.
    [Fact]
    public void TheMainMenuListsFromColumnOneAndTheOverlandMapHasNoPanel()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());

        panel.DisplayParty(canvas, [Member("Tas")], -1, InterfaceState.MainMenu, false);
        Assert.Equal(11, At(canvas, 1, 4));

        var empty = new IndexedCanvas(320, 200);
        panel.DisplayParty(empty, [Member("Tas")], -1, InterfaceState.Overland, true);
        Assert.All(empty.Pixels, pixel => Assert.Equal(0, pixel));
    }

    // charhlp.pas:521-524 and 572-574: while a big picture is shown, neither DisplayParty nor DisplayRoster draws.
    [Fact]
    public void ABigPictureHidesThePartyList()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text()) { BigPictureShown = true };

        panel.DisplayParty(canvas, [Member("Tas")], -1, InterfaceState.View3D, false);
        panel.DisplayRoster(canvas, [Member("Tas")], 0, true, InterfaceState.View3D, false);

        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }

    // charhlp.pas:535-536 and DisplayCreatureName 1040-1053: the highlighted member is white; disabled light red; a ready level light magenta.
    [Fact]
    public void NamesAreColoredByState()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());

        panel.DisplayParty(
            canvas,
            [Member("A"), Member("B", enabled: false), Member("C", levelUp: 1), Member("D")],
            0,
            InterfaceState.View3D,
            false);

        Assert.Equal(15, At(canvas, 17, 4));
        Assert.Equal(12, At(canvas, 17, 5));
        Assert.Equal(13, At(canvas, 17, 6));
        Assert.Equal(11, At(canvas, 17, 7));
    }

    // charhlp.pas:538-554: armor class 5 (stored 55) shifts by 2 to column 34; hit points of two digits shift by 1 to column 37.
    [Fact]
    public void ArmorClassAndHitPointsEndInTheSameColumns()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());

        panel.DisplayParty(canvas, [Member("A", armorClass: 5, hitPoints: 12), Member("B", armorClass: 12, hitPoints: 7)], -1, InterfaceState.View3D, false);

        Assert.Equal(10, At(canvas, 34, 4));
        Assert.Equal(10, At(canvas, 37, 4));
        Assert.Equal(10, At(canvas, 33, 5));
        Assert.Equal(14, At(canvas, 38, 5));
    }

    // charhlp.pas:616-625 and 627-644: a negative armor class has a minus sign; hurt members show yellow hit points; showMax follows with a slash.
    [Fact]
    public void ArmorClassSignAndHitPointColors()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());
        var hurt = Member("A", armorClass: -3, hitPoints: 5, maximum: 12);

        panel.PrintArmorClass(canvas, hurt, 10, 10);
        panel.PrintHitPoints(canvas, hurt, 10, 11, false, true);
        panel.PrintHitPoints(canvas, hurt, 10, 12, true, false);

        Assert.Equal(10, At(canvas, 10, 10));
        Assert.Equal(10, At(canvas, 11, 10));
        Assert.Equal(14, At(canvas, 10, 11));
        Assert.Equal(10, At(canvas, 11, 11));
        Assert.Equal(13, At(canvas, 10, 12));
    }

    // charhlp.pas:DisplayRoster 565-614: only the highlighted member is drawn again.
    [Fact]
    public void TheRosterDrawsOnlyTheHighlightedMember()
    {
        var canvas = new IndexedCanvas(320, 200);
        var panel = new PartyPanel(Text());

        panel.DisplayRoster(canvas, [Member("A"), Member("B")], 1, true, InterfaceState.View3D, false);

        Assert.Equal(0, At(canvas, 17, 4));
        Assert.Equal(15, At(canvas, 17, 5));
    }

    // A font whose glyphs all differ, so the text can be compared with a reference drawing.
    private static CanvasText DistinctText()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        for (var glyph = 0; glyph < CanvasText.GlyphCount; glyph++)
        {
            for (var line = 0; line < 8; line++)
            {
                font[glyph * 8 + line] = (byte)(glyph * 13 + line * 5 + 1);
            }
        }
        return new CanvasText(font);
    }

    // charhlp.pas:PrintMiscInfo 1547-1570: "x,y facing hh:mm" and a note while searching or camping, on row 15 from column 17.
    [Theory]
    [InlineData(false, true, InterfaceState.View3D, "3,4 NE 09:55 search")]
    [InlineData(true, true, InterfaceState.View3D, "NE 09:55 search")]
    [InlineData(false, false, InterfaceState.Camping, "3,4 NE 09:55 camping")]
    [InlineData(false, false, InterfaceState.View3D, "3,4 NE 09:55")]
    public void ThePositionLineShowsPlaceFacingTimeAndNote(bool locked, bool searching, InterfaceState state, string expected)
    {
        var text = DistinctText();
        var canvas = new IndexedCanvas(320, 200);
        var scene = new DkkViewScene(
            new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
            3,
            4,
            (MapFacing)1,
            0,
            0,
            0,
            9,
            [0, 0, 0],
            1,
            5,
            5,
            locked,
            searching);

        new PartyPanel(text).PrintMiscInfo(canvas, scene, state, false);

        var reference = new IndexedCanvas(320, 200);
        text.DisplayString(reference, 17, 15, 10, 0, expected);
        Assert.Equal(reference.Pixels, canvas.Pixels);
    }

    // charhlp.pas:1547-1549: nothing is printed on the overland map.
    [Fact]
    public void NoPositionLineOnTheOverlandMap()
    {
        var canvas = new IndexedCanvas(320, 200);
        var scene = new DkkViewScene(new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]), 3, 4, MapFacing.North, 0, 0, 0, 9, [0, 0, 0], 1);

        new PartyPanel(Text()).PrintMiscInfo(canvas, scene, InterfaceState.Overland, false);

        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }

    // charhlp.pas:1031-1037: the message window is rows 18..22 (columns 1..38), in combat rows 10..21 of columns 23..38.
    [Fact]
    public void TheMessageWindowIsClearedForTheScreen()
    {
        var canvas = new IndexedCanvas(320, 200);
        canvas.Fill(0, 0, 320, 200, 9);

        PartyPanel.ClearMessageWindow(canvas, InterfaceState.View3D);
        Assert.Equal(0, At(canvas, 1, 18));
        Assert.Equal(0, At(canvas, 38, 22));
        Assert.Equal(9, At(canvas, 1, 17));

        PartyPanel.ClearMessageWindow(canvas, InterfaceState.InCombat);
        Assert.Equal(0, At(canvas, 23, 10));
        Assert.Equal(9, At(canvas, 23, 9));
    }
}
