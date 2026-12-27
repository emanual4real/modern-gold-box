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

public sealed class ExplorationHorizontalMenuTests
{
    private const ushort Answer = 0x4B00;

    [Fact]
    public void APendingHorizontalMenuIsShownAsTheSourceDrawsIt()
    {
        var session = CreateSession("NORTH", "SOUTH", "EAST");

        Assert.Equal(EclEventKind.HorizontalMenu, session.InteractionKind);
        Assert.Equal("North South East", session.HorizontalMenu?.Text);
    }

    [Fact]
    public void AHotkeyAnswersAtOnce()
    {
        // eclmenu.pas:MenuHorizontalCharacterSelect, lines 955-966.
        var session = CreateSession("NORTH", "SOUTH", "EAST");

        Assert.True(session.PressInteractionKey(MenuKey.Character('e')));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(2, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void ALetterOffTheMenuIsIgnored()
    {
        var session = CreateSession("NORTH", "SOUTH", "EAST");

        Assert.False(session.PressInteractionKey(MenuKey.Character('X')));

        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void EnterAnswersTheHighlightedOptionsHotkey()
    {
        // menucore.pas:MenuHorizontal, line 361; Left wraps (lines 247-249).
        var session = CreateSession("NORTH", "SOUTH", "EAST");
        session.PressInteractionKey(MenuKey.Left);
        Assert.Equal(2, session.InteractionSelection);

        Assert.True(session.SubmitInteraction());

        Assert.Equal(2, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void KeypadFourAndSixMoveTheHighlight()
    {
        // menucore.pas:MenuHorizontal, lines 345-366.
        var session = CreateSession("NORTH", "SOUTH", "EAST");

        Assert.True(session.PressInteractionKey(MenuKey.Character('6')));
        Assert.Equal(1, session.InteractionSelection);
        Assert.True(session.PressInteractionKey(MenuKey.Character('4')));
        Assert.Equal(0, session.InteractionSelection);
        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void UpAndDownChangeTheCurrentCharacter()
    {
        // eclmenu.pas, lines 950-953; viewchar.pas:SelectPrevNextChar.
        var session = CreateSession("NORTH", "SOUTH");
        var members = session.Party.Members;
        session.Party.TrySelectIndex(0);

        session.PressInteractionKey(MenuKey.Up);
        Assert.Same(members[1], session.Party.Current);
        session.PressInteractionKey(MenuKey.Down);
        Assert.Same(members[0], session.Party.Current);
        session.PressInteractionKey(MenuKey.Character('2'));
        Assert.Same(members[1], session.Party.Current);
        // User decision of 2026-12-27: other keys leave the current member.
        session.PressInteractionKey(MenuKey.Character('5'));
        Assert.Same(members[1], session.Party.Current);
        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void LeftOnASingleOptionDoesNothing()
    {
        // User decision of 2026-12-27: CoK picks the first member
        // (viewchar.pas, lines 1104-1105).
        var session = CreateSession("GO ON");
        session.Party.TrySelectIndex(1);

        session.PressInteractionKey(MenuKey.Left);

        Assert.Same(session.Party.Members[1], session.Party.Current);
        Assert.True(session.SubmitInteraction());
        Assert.Equal(0, session.WorldMemory.ReadWord(Answer));
    }

    private static ExplorationSession CreateSession(params string[] options)
    {
        // HORIZONTAL MENU (opcode $2B): answer address, count, then the
        // options as packed inline strings.
        var body = new List<byte> { 0x2B, 1, 0, 0x4B, 0, (byte)options.Length };
        foreach (var option in options)
        {
            var packed = Pack(option);
            body.Add(0x80);
            body.Add((byte)packed.Length);
            body.AddRange(packed);
        }
        body.Add(0x00);
        var code = new byte[Math.Max(0x60, 0x20 + body.Count + 0x10)];
        body.CopyTo(code, 0x20);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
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
            script,
            worldState: new KrynnWorldState());
        Assert.True(session.InitializeScene(), session.Status);
        Assert.True(session.AwaitingEclInput, session.Status);
        return session;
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
