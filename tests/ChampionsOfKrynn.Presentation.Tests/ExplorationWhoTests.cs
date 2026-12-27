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

// Expectations come from eclvm.pas:EclWho, lines 1632-1645, and
// charhlp.pas:SelectChar, lines 1683-1731, called with allowExit and
// useAlternate False and selection GDVars.curChar.
public sealed class ExplorationWhoTests
{
    [Fact]
    public void WhoAsksWithTheQueryAndSelectAndClearsTheWindow()
    {
        // EclWho, line 1641 clears rows 17-22; SelectChar, line 1704 asks
        // query + ' ' then 'Select'.
        var (session, _) = CreateScene("PICK ONE");

        Assert.Equal(EclEventKind.SelectCharacter, session.InteractionKind);
        Assert.Equal("PICK ONE ", session.CharacterPickQuery);
        Assert.Equal(["Select"], ExplorationSession.CharacterPickOptions);
        Assert.Equal(string.Empty, session.SceneText);
        Assert.Null(session.HorizontalMenu);
    }

    [Fact]
    public void ALongQueryKeepsFortyCharacters()
    {
        // The query and query + ' ' each pass through a TStr40.
        var prompt = new string('A', 41);
        var (session, _) = CreateScene(prompt);

        Assert.Equal(new string('A', 40), session.CharacterPickQuery);
    }

    [Fact]
    public void DownAndUpMoveTheCurrentCharacterAndWrap()
    {
        // Lines 1708-1723: Down to the next member, from the last to the
        // first; Up to the previous, from the first to the last. The
        // current character changes as the cursor moves.
        var (session, party) = CreateScene("PICK ONE");
        Assert.Same(party.Members[0], party.Current);

        session.PressInteractionKey(MenuKey.Down);
        Assert.Same(party.Members[1], party.Current);
        session.PressInteractionKey(MenuKey.Down);
        session.PressInteractionKey(MenuKey.Down);
        Assert.Same(party.Members[0], party.Current);
        session.PressInteractionKey(MenuKey.Up);
        Assert.Same(party.Members[2], party.Current);
        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void KeypadEightAndTwoMoveAndOtherDigitsDoNothing()
    {
        // menucore.pas:MenuHorizontal, lines 415-422: with reinterpret the
        // digits become keypad keys; SelectChar acts only on Up and Down.
        var (session, party) = CreateScene("PICK ONE");

        Assert.True(session.PressInteractionKey(MenuKey.Character('2')));
        Assert.Same(party.Members[1], party.Current);
        Assert.True(session.PressInteractionKey(MenuKey.Character('8')));
        Assert.Same(party.Members[0], party.Current);
        Assert.False(session.PressInteractionKey(MenuKey.Character('5')));
        Assert.False(session.PressInteractionKey(MenuKey.Character('4')));

        Assert.Same(party.Members[0], party.Current);
        Assert.True(session.AwaitingEclInput);
    }

    [Theory]
    [InlineData('E')]
    [InlineData('X')]
    [InlineData('0')]
    public void OnlySelectEndsThePick(char key)
    {
        // Line 1701 ends on Enter, Escape, 'E' or 'S', but without Exit
        // MenuHorizontal returns 'E' for no key and Escape as 0 (lines
        // 272-276), so neither ends the pick.
        var (session, _) = CreateScene("PICK ONE");

        Assert.False(session.PressInteractionKey(MenuKey.Character(key)));

        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void SelectKeepsThePickAndTheScriptGoesOn()
    {
        // Line 1730 leaves selection, the current character, on the pick;
        // the script then reaches EXIT.
        var (session, party) = CreateScene("PICK ONE");
        session.PressInteractionKey(MenuKey.Down);

        Assert.True(session.PressInteractionKey(MenuKey.Character('s')));

        Assert.False(session.AwaitingEclInput);
        Assert.Same(party.Members[1], party.Current);
    }

    [Fact]
    public void EnterSelectsTheHighlightedMember()
    {
        // menucore.pas:MenuHorizontal, lines 362-363: Enter returns the
        // only option's hotkey, 'S'.
        var (session, party) = CreateScene("PICK ONE");
        session.PressInteractionKey(MenuKey.Up);

        Assert.True(session.SubmitInteraction());

        Assert.False(session.AwaitingEclInput);
        Assert.Same(party.Members[2], party.Current);
    }

    [Fact]
    public void TypedCharactersAreNotCollected()
    {
        var (session, _) = CreateScene("PICK ONE");

        session.TypeInteraction('Q');

        Assert.Equal(string.Empty, session.InteractionInput);
    }

    /// <summary>WHO with an inline prompt, then EXIT.</summary>
    private static (ExplorationSession Session, Party Party) CreateScene(
        string prompt)
    {
        var packed = Pack(prompt);
        var body = new List<byte> { 0x39, 0x80, (byte)packed.Length };
        body.AddRange(packed);
        body.Add(0x00);
        var code = new byte[0x20 + body.Count + 0x10];
        body.CopyTo(code, 0x20);
        var party = new Party([Member(1), Member(2), Member(3)]);
        var session = new ExplorationSession(
            party,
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
        return (session, party);
    }

    /// <summary>
    /// The inverse of EclScriptCodec's inline-string decoding: six bits a
    /// character, letters as 1-26 and other characters as themselves.
    /// </summary>
    private static byte[] Pack(string text)
    {
        var values = text
            .Select(value => value is >= 'A' and <= 'Z' ? value - 64 : value)
            .ToList();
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
