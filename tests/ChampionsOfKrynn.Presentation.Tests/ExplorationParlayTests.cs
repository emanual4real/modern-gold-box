using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

// Expectations come from eclvm.pas:EclParlay, lines 1419-1440, and the
// menu it asks with eclmenu.pas:MenuHorizontalCharacterSelect (lines
// 938-966) and menucore.pas:MenuHorizontal.
public sealed class ExplorationParlayTests
{
    private const ushort Answer = 0x4B00;

    [Fact]
    public void ParlayAsksTheAttitudeMenuAfterASpaceQuery()
    {
        // Lines 1429 and 1432-1433: query ' ', the five attitudes, menu
        // color LightGreen, highlight White and no Enter alone.
        var session = CreateScene();

        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        var menu = session.HorizontalMenu;
        Assert.NotNull(menu);
        Assert.Equal(" ", menu.Query);
        Assert.Equal("Haughty Sly Nice Meek Abusive", menu.Text);
        Assert.Equal("HSNMA", menu.Hotkeys);
        Assert.Equal(10, menu.MenuColor);
        Assert.Equal(15, menu.HighlightColor);
        Assert.False(menu.AcceptsEnter);
    }

    [Theory]
    [InlineData('H', 7)]
    [InlineData('s', 8)]
    [InlineData('N', 9)]
    [InlineData('M', 1)]
    [InlineData('A', 0)]
    public void AHotkeyStoresItsAttitudesValue(char key, ushort expected)
    {
        // Lines 1433-1437: the hotkey answers at once and vals[sel] is
        // written to argument 6's address; then the script ends.
        var session = CreateScene();

        Assert.True(session.ActivateInteractionHotkey(key));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(expected, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void EnterAnswersTheHighlightedAttitude()
    {
        // menucore.pas:MenuHorizontal, line 363: Enter returns the
        // highlighted option's hotkey.
        var session = CreateScene();
        session.MoveInteractionSelection(1);
        session.MoveInteractionSelection(1);

        Assert.True(session.SubmitInteraction());

        Assert.False(session.AwaitingEclInput);
        Assert.Equal((ushort)9, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void ALetterOffTheMenuIsIgnored()
    {
        // menucore.pas:MenuHorizontal, lines 397-409: a letter that is no
        // hotkey does not end the menu.
        var session = CreateScene();

        Assert.False(session.ActivateInteractionHotkey('X'));

        Assert.True(session.AwaitingEclInput);
        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        Assert.Equal((ushort)0, session.WorldMemory.ReadWord(Answer));
    }

    /// <summary>
    /// PARLAY with values 7, 8, 9, 1 and 0 and result address $4B00
    /// (type 1), then EXIT.
    /// </summary>
    private static ExplorationSession CreateScene()
    {
        byte[] body =
        [
            0x2C,
            0, 7, 0, 8, 0, 9, 0, 1, 0, 0,
            1, 0x00, 0x4B,
            0x00,
        ];
        var code = new byte[0x60];
        body.CopyTo(code, 0x20);
        var session = new ExplorationSession(
            new Party([Member(1), Member(2)]),
            new GameClock(),
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
                code,
                0),
            worldState: new KrynnWorldState());
        Assert.True(session.InitializeScene(), session.Status);
        Assert.True(session.AwaitingEclInput, session.Status);
        return session;
    }

    private static Character Member(int id) =>
        new(
            new(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
