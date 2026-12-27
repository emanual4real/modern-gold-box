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

// eclvm.pas:EclVMenu (603-640), EclInputNumber (381-394) and EclInputString (396-407) on the shared list and input line.
public sealed class ExplorationListAndInputTests
{
    private const ushort Answer = 0x4B00;

    [Fact]
    public void TheListTakesArrowsAndEnter()
    {
        var session = List("ONE", "TWO", "THREE");

        session.PressInteractionKey(MenuKey.Down);
        Assert.Equal(1, session.InteractionSelection);
        session.PressInteractionKey(MenuKey.Enter);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(1, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void EscapeTakesTheCursorsRow()
    {
        var session = List("ONE", "TWO");
        session.PressInteractionKey(MenuKey.Down);

        session.PressInteractionKey(MenuKey.Escape);

        Assert.Equal(1, session.WorldMemory.ReadWord(Answer));
    }

    // User decision of 2026-12-24 (MC-5): a click moves the highlight, and a click on the highlighted row picks it.
    [Fact]
    public void AClickHighlightsARowAndASecondClickPicksIt()
    {
        var session = List("ONE", "TWO", "THREE");
        var row = session.VerticalMenuFirstRow + 2;

        session.ClickInteraction(2, row);
        Assert.True(session.AwaitingEclInput);
        Assert.Equal(2, session.InteractionSelection);
        session.ClickInteraction(2, row);

        Assert.Equal(2, session.WorldMemory.ReadWord(Answer));
    }

    // textrend.pas:ReadNumber (450-462): a reply that is no number is asked for again.
    [Fact]
    public void ANumberThatDoesNotReadIsAskedForAgain()
    {
        var session = Create([0x0F, 0, 0, 1, 0, 0x4B]);
        session.TypeInteraction('x');

        session.PressInteractionKey(MenuKey.Enter);
        Assert.True(session.AwaitingEclInput);
        Assert.Equal(string.Empty, session.InteractionInput);
        session.TypeInteraction('4');
        session.TypeInteraction('5');
        session.PressInteractionKey(MenuKey.Character('\b'));
        session.PressInteractionKey(MenuKey.Escape);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(4, session.WorldMemory.ReadWord(Answer));
    }

    private static ExplorationSession List(params string[] options)
    {
        // VERTICAL MENU (opcode $15): answer address, message, count, options.
        var body = new List<byte> { 0x15, 1, 0, 0x4B };
        var message = Pack("PICK");
        body.AddRange([0x80, (byte)message.Length, .. message, 0, (byte)options.Length]);
        foreach (var option in options)
        {
            var packed = Pack(option);
            body.AddRange([0x80, (byte)packed.Length, .. packed]);
        }
        return Create([.. body]);
    }

    private static ExplorationSession Create(byte[] opcode)
    {
        var body = new List<byte>(opcode) { 0x00 };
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
