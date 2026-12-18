using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

// Expectations come from eclvm.pas:EclEncounter, lines 1235-1416, run in an
// open 3D map, so the monsters start at the wanted distance 2.
public sealed class ExplorationEncounterMenuTests
{
    private const ushort Answer = 0x4B00;

    [Fact]
    public void TheMenuAndTheDistancesMessageAreShown()
    {
        // Lines 1280-1314.
        var session = CreateSession(4, "NEAR", "MIDDLE", "FAR");

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.Equal("Combat Wait Flee Advance", session.HorizontalMenu?.Text);
        Assert.Equal("FAR", session.SceneText);
    }

    [Fact]
    public void AdvancingRedrawsTheMenuUntilParlayEndsIt()
    {
        // Reaction 4, lines 1396-1406; the fourth entry becomes PARLAY at
        // distance 0 (lines 1310-1311, 1315).
        var session = CreateSession(4, "NEAR", "MIDDLE", "FAR");
        session.MoveInteractionSelection(1);

        Assert.True(session.ActivateInteractionHotkey('A'));
        Assert.True(session.AwaitingEclInput);
        Assert.Equal(0, session.InteractionSelection);
        Assert.Equal("MIDDLE", session.SceneText);
        Assert.True(session.ActivateInteractionHotkey('a'));
        Assert.Equal("NEAR", session.SceneText);
        Assert.Equal("Combat Wait Flee Parlay", session.HorizontalMenu?.Text);
        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.EncounterDistance));

        Assert.True(session.ActivateInteractionHotkey('P'));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(EclEncounterMenu.Parlay, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void WaitingTypesBothSidesWaitBeforeTheNextPass()
    {
        // Reaction 1, Wait: lines 1328-1332, then the next pass clears the
        // window for its message (lines 1308-1309).
        var session = CreateSession(1, "NEAR", "MIDDLE", "FAR");

        Assert.True(session.ActivateInteractionHotkey('W'));

        Assert.True(session.EncounterWindowPending);
        Assert.Equal(EclEncounterMenu.BothSidesWait, session.SceneText);
        Assert.False(session.SubmitInteraction());
        session.ShowEncounterWindow();
        Assert.False(session.EncounterWindowPending);
        Assert.Equal("FAR", session.SceneText);
        Assert.True(session.AwaitingEclInput);
    }

    [Fact]
    public void WithNoMessagesTheWindowKeepsBothSidesWait()
    {
        // Line 1308: an empty message leaves the window uncleared.
        var session = CreateSession(1, "", "", "");

        session.ActivateInteractionHotkey('W');
        session.ShowEncounterWindow();

        Assert.Equal(EclEncounterMenu.BothSidesWait, session.SceneText);
    }

    [Fact]
    public void FleeingMonstersLeaveTheirMessage()
    {
        // Reaction 2, lines 1364-1370.
        var session = CreateSession(2, "NEAR", "MIDDLE", "FAR");

        Assert.True(session.ActivateInteractionHotkey('F'));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(
            EclEncounterMenu.MonstersFlee,
            session.WorldMemory.ReadWord(Answer));
        Assert.Contains(EclEncounterMenu.MonstersFleeMessage, session.SceneText);
    }

    [Fact]
    public void EnterAnswersTheHighlightedEntry()
    {
        // menucore.pas:MenuHorizontal, line 361: Enter returns the
        // highlighted option's hotkey; Combat with reaction 3 is combat
        // (line 1374).
        var session = CreateSession(3, "NEAR", "MIDDLE", "FAR");
        session.WorldMemory.WriteWord(Answer, 0x55);

        Assert.True(session.SubmitInteraction());

        Assert.Equal(EclEncounterMenu.Combat, session.WorldMemory.ReadWord(Answer));
    }

    private static ExplorationSession CreateSession(
        byte reaction,
        params string[] messages)
    {
        var body = new List<byte>
        {
            0x29, 0, 0x23, 0, 2, 0, 0x29, 1, 0x00, 0x4B,
        };
        for (var index = 0; index < 5; index++)
        {
            body.AddRange([0, reaction]);
        }
        foreach (var message in messages)
        {
            var packed = Pack(message);
            body.Add(0x80);
            body.Add((byte)packed.Length);
            body.AddRange(packed);
        }
        body.AddRange([0, 9, 0, 12, 0x00]);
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
