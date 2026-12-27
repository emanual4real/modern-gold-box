using ChampionsOfKrynn.Presentation.MainMenu;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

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

        Assert.True(session.PressInteractionKey(MenuKey.Character(key)));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(expected, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void EnterAnswersTheHighlightedAttitude()
    {
        // menucore.pas:MenuHorizontal, line 363: Enter returns the
        // highlighted option's hotkey.
        var session = CreateScene();
        session.PressInteractionKey(MenuKey.Right);
        session.PressInteractionKey(MenuKey.Right);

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

        Assert.False(session.PressInteractionKey(MenuKey.Character('X')));

        Assert.True(session.AwaitingEclInput);
        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        Assert.Equal((ushort)0, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void TheAnsweredMenuStaysOnTheBottomRowAfterTheScriptEnds()
    {
        // Lines 1433-1437 leave the row as MenuHorizontal last drew it:
        // the query, the menu and the chosen attitude highlighted
        // (menucore.pas, lines 401-409). EclHMenu clears it (line 686);
        // PARLAY does not.
        var session = CreateScene();

        Assert.True(session.PressInteractionKey(MenuKey.Character('N')));

        Assert.False(session.AwaitingEclInput);
        var leftover = session.LeftoverBottomMenu;
        Assert.NotNull(leftover);
        Assert.Equal(" ", leftover.Value.Menu.Query);
        Assert.Equal("Haughty Sly Nice Meek Abusive", leftover.Value.Menu.Text);
        Assert.Equal(2, leftover.Value.Selection);
    }

    [Fact]
    public void EnterLeavesTheHighlightedAttitudeOnTheRow()
    {
        var session = CreateScene();
        session.PressInteractionKey(MenuKey.Left);

        Assert.True(session.SubmitInteraction());

        Assert.Equal(4, session.LeftoverBottomMenu?.Selection);
    }

    [Fact]
    public void ALaterMenuDrawsOverTheRow()
    {
        // A later prompt draws its own bottom row: HORIZONTAL MENU with
        // result address $4B02 and one option, "AB".
        var session = CreateScene(
        [
            0x2B, 1, 0x02, 0x4B, 0, 1, 0x80, 3, 0x04, 0x20, 0x00,
        ]);

        Assert.True(session.PressInteractionKey(MenuKey.Character('H')));

        Assert.True(session.AwaitingEclInput);
        Assert.Equal(EclEventKind.HorizontalMenu, session.InteractionKind);
        Assert.Null(session.LeftoverBottomMenu);
    }

    [Fact]
    public void TheMainMenuTakesTheRowBack()
    {
        // explore.pas:MapMainMenu draws the bottom row once the script has
        // ended; the next command comes from it.
        var session = CreateScene();
        session.PressInteractionKey(MenuKey.Character('M'));
        Assert.NotNull(session.LeftoverBottomMenu);

        session.ClearLeftoverBottomMenu();
        Assert.Null(session.LeftoverBottomMenu);

        session = CreateScene();
        session.PressInteractionKey(MenuKey.Character('M'));
        session.Execute(ExplorationAction.TurnLeft);
        Assert.Null(session.LeftoverBottomMenu);
    }

    [Fact]
    public void TheHighlightStartsWhereTheLastMenuLeftIt()
    {
        // Lines 1428-1433 do not reset horizontalChoice: after a
        // HORIZONTAL MENU answered on its third option (E), PARLAY's
        // highlight starts on its third, Nice (menucore.pas, lines
        // 209-220).
        var session = CreateSceneFrom([.. HorizontalMenu("ACE"), .. Parlay, 0x00]);
        Assert.Equal(0, session.InteractionSelection);

        Assert.True(session.PressInteractionKey(MenuKey.Character('E')));

        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        Assert.Equal(2, session.SharedHorizontalChoice);
        Assert.Equal(2, session.InteractionSelection);
        Assert.True(session.SubmitInteraction());
        Assert.Equal((ushort)9, session.WorldMemory.ReadWord(0x4B00));
    }

    [Fact]
    public void AHighlightPastTheFiveAttitudesStartsOnHaughty()
    {
        // menucore.pas, lines 209-210: a highlight past the last option
        // goes back to the first.
        var session = CreateSceneFrom([.. HorizontalMenu("ACEGIK"), .. Parlay, 0x00]);

        Assert.True(session.PressInteractionKey(MenuKey.Character('K')));

        Assert.Equal(5, session.SharedHorizontalChoice);
        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        Assert.Equal(0, session.InteractionSelection);
    }

    [Fact]
    public void WhoBetweenBringsTheHighlightBackToTheFirst()
    {
        // charhlp.pas:SelectChar, line 1704: its one option 'Select'
        // brings horizontalChoice back to 1.
        byte[] who = [0x39, 0x80, .. PackedWithLength("AB")];
        var session = CreateSceneFrom(
            [.. HorizontalMenu("ACE"), .. who, .. Parlay, 0x00]);
        session.PressInteractionKey(MenuKey.Character('E'));
        Assert.Equal(EclEventKind.SelectCharacter, session.InteractionKind);

        Assert.True(session.PressInteractionKey(MenuKey.Character('S')));

        Assert.Equal(EclEventKind.Parlay, session.InteractionKind);
        Assert.Equal(0, session.InteractionSelection);
    }

    [Fact]
    public void AMainLoopStepStartsFromTheFirstOption()
    {
        // explore.pas:MapMainMenu: the movement menu's one option brings
        // horizontalChoice back to 1 before the step's scripts run.
        var session = CreateSceneFrom([.. HorizontalMenu("ACE"), 0x00]);
        session.PressInteractionKey(MenuKey.Character('E'));
        Assert.Equal(2, session.SharedHorizontalChoice);

        session.Execute(ExplorationAction.TurnLeft);

        Assert.Equal(0, session.SharedHorizontalChoice);
    }

    private static byte[] PackedWithLength(string text)
    {
        var packed = Pack(text);
        return [(byte)packed.Length, .. packed];
    }

    /// <summary>
    /// PARLAY with values 7, 8, 9, 1 and 0 and result address $4B00
    /// (type 1), then <paramref name="after"/>, then EXIT.
    /// </summary>
    private static ExplorationSession CreateScene(byte[]? after = null) =>
        CreateSceneFrom([.. Parlay, .. after ?? [], 0x00]);

    // PARLAY with values 7, 8, 9, 1 and 0 and result address $4B00.
    private static readonly byte[] Parlay =
    [
        0x2C,
        0, 7, 0, 8, 0, 9, 0, 1, 0, 0,
        1, 0x00, 0x4B,
    ];

    /// <summary>
    /// HORIZONTAL MENU writing to $4B02 with one option per hotkey, each
    /// option being its hotkey followed by B.
    /// </summary>
    private static byte[] HorizontalMenu(string hotkeys)
    {
        var body = new List<byte> { 0x2B, 1, 0x02, 0x4B, 0, (byte)hotkeys.Length };
        foreach (var hotkey in hotkeys)
        {
            var packed = Pack(hotkey + "B");
            body.AddRange([0x80, (byte)packed.Length, .. packed]);
        }
        return body.ToArray();
    }

    /// <summary>
    /// The inverse of EclScriptCodec's inline-string decoding: six bits a
    /// character, letters as 1-26.
    /// </summary>
    private static byte[] Pack(string text)
    {
        var values = text.Select(value => value - 64).ToList();
        while (values.Count % 4 != 0)
        {
            values.Add(0);
        }
        var packed = new List<byte>();
        for (var index = 0; index < values.Count; index += 4)
        {
            packed.Add((byte)((values[index] << 2) | (values[index + 1] >> 4)));
            packed.Add((byte)(((values[index + 1] & 0x0F) << 4) | (values[index + 2] >> 2)));
            packed.Add((byte)(((values[index + 2] & 0x03) << 6) | values[index + 3]));
        }
        return packed.ToArray();
    }

    private static ExplorationSession CreateSceneFrom(byte[] body)
    {
        var code = new byte[0x20 + body.Length + 0x10];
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
