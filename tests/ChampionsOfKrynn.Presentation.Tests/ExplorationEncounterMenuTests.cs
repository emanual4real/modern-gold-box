using ModernGoldBox.Scripting;
using ChampionsOfKrynn.Presentation.MainMenu;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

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
        session.PressInteractionKey(MenuKey.Right);

        Assert.True(session.PressInteractionKey(MenuKey.Character('A')));
        Assert.True(session.AwaitingEclInput);
        // The hotkey leaves horizontalChoice on ADVANCE (menucore.pas,
        // lines 404-410), which EclEncounter never resets, so the next pass
        // starts there.
        Assert.Equal(3, session.InteractionSelection);
        Assert.Equal("MIDDLE", session.SceneText);
        Assert.True(session.PressInteractionKey(MenuKey.Character('a')));
        Assert.Equal("NEAR", session.SceneText);
        Assert.Equal("Combat Wait Flee Parlay", session.HorizontalMenu?.Text);
        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.EncounterDistance));

        Assert.True(session.PressInteractionKey(MenuKey.Character('P')));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(EncounterMenu.Parlay, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void WaitingTypesBothSidesWaitBeforeTheNextPass()
    {
        // Reaction 1, Wait: lines 1328-1332, then the next pass clears the
        // window for its message (lines 1308-1309).
        var session = CreateSession(1, "NEAR", "MIDDLE", "FAR");

        Assert.True(session.PressInteractionKey(MenuKey.Character('W')));

        Assert.True(session.EncounterWindowPending);
        Assert.Equal(EncounterMenu.BothSidesWait, session.SceneText);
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

        session.PressInteractionKey(MenuKey.Character('W'));
        session.ShowEncounterWindow();

        Assert.Equal(EncounterMenu.BothSidesWait, session.SceneText);
    }

    [Fact]
    public void OverlandTheNextPassTypesItsMessageOverBothSidesWait()
    {
        // Outside the 3D view clearW is false (line 1277): line 1309 types
        // FAR from row 17, column 1 (lines 1278-1279) over "Both sides
        // wait.", which line 1331 left there.
        var session = CreateOverlandSession(1, "NEAR", "MIDDLE", "FAR");
        Assert.Equal("Combat Wait Flee Parlay", session.HorizontalMenu?.Text);

        session.PressInteractionKey(MenuKey.Character('W'));
        Assert.Equal(EncounterMenu.BothSidesWait, session.SceneText);
        session.ShowEncounterWindow();

        Assert.Equal("FARh sides wait.", session.SceneText);
    }

    [Fact]
    public void TheNextPassInThe3DViewClearsTheWindow()
    {
        // clearW is true in the 3D view (line 1277).
        var session = CreateSession(1, "NEAR", "MIDDLE", "FAR");

        session.PressInteractionKey(MenuKey.Character('W'));
        session.ShowEncounterWindow();

        Assert.Equal("FAR", session.SceneText);
    }

    // bottomClear starts 0 (a zeroed global), so the first command always
    // clears the window; these scripts run from the search location, after
    // that first clear.

    [Fact]
    public void ADamageLineStaysInTheWindowOnTheNextCommand()
    {
        // eclmenu.pas:EclInflictDamage, line 1144 leaves bottomClear set,
        // so explore.pas:MapMainMenu, lines 464-467 does not clear the
        // window when the party moves on.
        var session = CreateStepScene([.. Damage, 0x00]);
        session.Execute(ExplorationAction.MoveForward);
        var line = PassDamage(session);
        Assert.Equal(line, session.SceneText);

        session.Execute(ExplorationAction.MoveForward);

        // eclvm.pas:GameLoop, line 2140 runs searchLocation after every
        // step, so the scene's DAMAGE hits again, below the kept line.
        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        // Line 1143: column 38 starts each damage line on its own row. Lines 1137-1141: the seventh row waits for Enter
        // and starts a new window.
        Assert.Equal(6, session.SceneText.Split('\n').Length);
        Assert.StartsWith(Flat(line), Flat(session.SceneText));

        session.SubmitInteraction();

        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        Assert.Equal("Member 2 is hit FOR 9 points of\nDamage.", session.SceneText);
    }

    [Fact]
    public void AfterAPrintTheNextCommandClearsTheWindow()
    {
        // eclvm.pas:EclPrint, line 415 clears bottomClear.
        var session = CreateStepScene([.. Damage, .. Print("HI"), 0x00]);
        session.Execute(ExplorationAction.MoveForward);
        var line = PassDamage(session);
        Assert.Equal(line + " HI", session.SceneText);

        session.Execute(ExplorationAction.MoveForward);

        // The window was cleared as the menu ended; searchLocation (line
        // 2140, every step) then shows only its new DAMAGE line.
        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        Assert.Equal(line, session.SceneText);
    }

    [Fact]
    public void OverlandTheNextStepTypesAfterTheDamageLine()
    {
        // The overland search location runs each step.
        var session = CreateStepScene([.. Damage, 0x00], overland: true);
        session.ExecuteOverland(ExplorationInput.Up);
        var line = PassDamage(session);

        session.ExecuteOverland(ExplorationInput.Up);

        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        Assert.StartsWith(Flat(line), Flat(session.SceneText));
    }

    [Fact]
    public void OverlandAfterEncounterTheNextStepClearsTheWindow()
    {
        // eclvm.pas:EclEncounter, line 1256 clears bottomClear, so the
        // damage line typed after the menu goes at the next command, and
        // the next ENCOUNTER types its message over an empty window.
        var session = CreateStepScene(
            [.. EncounterBody(2, "NEAR", "MIDDLE", "FAR"), .. Damage, 0x00],
            overland: true);
        session.ExecuteOverland(ExplorationInput.Up);
        Assert.Equal("FAR", session.SceneText);
        session.PressInteractionKey(MenuKey.Character('F'));
        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        session.SubmitInteraction();
        Assert.Contains("Member 1 is hit", session.SceneText);

        session.ExecuteOverland(ExplorationInput.Up);

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.Equal("FAR", session.SceneText);
    }

    [Fact]
    public void OverlandTheMenuIsTypedOverACarriedDamageLine()
    {
        // The damage line from the step before stays (bottomClear 1), and
        // the menu's message is typed over it (lines 1277-1279, 1309).
        var session = CreateStepScene(
            [.. Damage, .. EncounterBody(2, "NEAR", "MIDDLE", "FAR"), 0x00],
            overland: true);
        session.ExecuteOverland(ExplorationInput.Up);
        PassDamage(session);

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.StartsWith("FARber 1 is hit", session.SceneText);
    }

    [Fact]
    public void TrapTextAndDamageLineStayThroughTheNextPause()
    {
        // PRINTCLEAR, DAMAGE, DELAY: the damage line is typed under the
        // trap's text (eclmenu.pas:EclInflictDamage, line 1144) and neither
        // is cleared or typed again by the pause after it.
        var print = Print("TRAP");
        print[0] = 0x12;
        var session = CreateStepScene(
            [.. print, .. Damage, 0x3A, 0x00],
            overland: true);
        session.ExecuteOverland(ExplorationInput.Up);
        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        var window = session.SceneText;
        Assert.StartsWith("TRAP", window);
        Assert.Contains("Member 1 is hit", window);

        session.SubmitInteraction();

        Assert.Equal(EclEventKind.Delay, session.InteractionKind);
        Assert.Equal(window, session.SceneText);
    }

    [Fact]
    public void FleeingMonstersLeaveTheirMessage()
    {
        // Reaction 2, lines 1364-1370.
        var session = CreateSession(2, "NEAR", "MIDDLE", "FAR");

        Assert.True(session.PressInteractionKey(MenuKey.Character('F')));

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(
            EncounterMenu.MonstersFlee,
            session.WorldMemory.ReadWord(Answer));
        Assert.Contains(EncounterMenu.MonstersFleeMessage, session.SceneText);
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

        Assert.Equal(EncounterMenu.Combat, session.WorldMemory.ReadWord(Answer));
    }

    [Fact]
    public void TheFirstPassStartsWhereTheLastMenuLeftTheHighlight()
    {
        // Lines 1273-1314 never reset GDVars.horizontalChoice; the
        // HORIZONTAL MENU's E (its third option) leaves it on FLEE.
        var session = CreateSessionAfter(
            HorizontalMenu("ACE"),
            3,
            "NEAR",
            "MIDDLE",
            "FAR");

        session.PressInteractionKey(MenuKey.Character('E'));

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.Equal(2, session.InteractionSelection);
    }

    [Fact]
    public void AHighlightPastTheFourOptionsStartsOnCombat()
    {
        // menucore.pas, lines 209-210: the HORIZONTAL MENU's fifth option
        // is past ENCOUNTER's four.
        var session = CreateSessionAfter(
            HorizontalMenu("ACEGI"),
            3,
            "NEAR",
            "MIDDLE",
            "FAR");

        session.PressInteractionKey(MenuKey.Character('I'));

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.Equal(4, session.SharedHorizontalChoice);
        Assert.Equal(0, session.InteractionSelection);
    }

    [Fact]
    public void AfterWaitingTheNextPassStartsOnWait()
    {
        // Reaction 1, Wait (lines 1328-1332), then the repeat (line 1414)
        // with horizontalChoice left on WAIT.
        var session = CreateSession(1, "NEAR", "MIDDLE", "FAR");

        session.PressInteractionKey(MenuKey.Character('W'));
        session.ShowEncounterWindow();

        Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        Assert.Equal(1, session.InteractionSelection);
    }

    [Fact]
    public void TheEncounterSpriteNearsWithEachAdvance()
    {
        // eclmenu.pas:DisplayMonster: frame distance + 1 (lines 387, 405),
        // drawn at line 1272 and again on each approach (line 1404).
        var session = CreateSession(4, "NEAR", "MIDDLE", "FAR");

        Assert.Equal(30, session.MonsterSpriteFrame?.OriginX);
        session.PressInteractionKey(MenuKey.Character('A'));
        Assert.Equal(20, session.MonsterSpriteFrame?.OriginX);
        session.PressInteractionKey(MenuKey.Character('A'));
        Assert.Equal(10, session.MonsterSpriteFrame?.OriginX);
        // Lines 410-418: at distance 0 the menu shows the PIC close-up
        // (ENCOUNTER's picture, $29); line 412's SOURCE DEFECT is fixed so
        // pictures always display.
        Assert.Equal((byte)0x29, session.ScenePictureId);
    }

    [Fact]
    public void SetupMonsterAtDistanceZeroShowsThePicCloseUp()
    {
        // eclvm.pas:EclSetupMonster, line 223; eclmenu.pas:DisplayMonster,
        // lines 410-418, with $7EE1 = 255 from EclInit (eclmenu.pas,
        // line 283). SETUP MONSTER 35, distance 0, picture 41; then EXIT.
        var session = CreateScene([0x0C, 0, 35, 0, 0, 0, 41, 0x00]);

        Assert.Equal(10, session.MonsterSpriteFrame?.OriginX);
        Assert.Equal((byte)41, session.ScenePictureId);
    }

    [Fact]
    public void SpriteOffRemovesTheSprite()
    {
        // eclvm.pas:EclSpriteOff, lines 1578-1587.
        var session = CreateScene([0x0C, 0, 35, 0, 2, 0, 41, 0x31, 0x00]);

        Assert.True(session.SceneCompleted, session.Status);
        Assert.Null(session.MonsterSpriteFrame);
    }

    [Fact]
    public void MovingDrawsTheViewOverTheSprite()
    {
        var session = CreateScene([0x0C, 0, 35, 0, 2, 0, 41, 0x00]);
        Assert.NotNull(session.MonsterSpriteFrame);

        session.Execute(ExplorationAction.TurnLeft);

        Assert.Null(session.MonsterSpriteFrame);
    }

    private static ExplorationSession CreateScene(
        byte[] body,
        bool overland = false)
    {
        var code = new byte[Math.Max(0x60, 0x20 + body.Length + 0x10)];
        body.CopyTo(code, 0x20);
        var session = CreateSession(code, overland: overland);
        Assert.True(session.InitializeScene(), session.Status);
        return session;
    }

    /// <summary>
    /// A scene whose search-location script is <paramref name="body"/>;
    /// in the 3D view it runs on the event square ahead (5, 4).
    /// </summary>
    private static ExplorationSession CreateStepScene(
        byte[] body,
        bool overland = false)
    {
        var code = new byte[Math.Max(0x60, 0x20 + body.Length + 0x10)];
        body.CopyTo(code, 0x20);
        var events = new byte[256];
        events[4 * 16 + 5] = 1;
        var session = new ExplorationSession(
            new Party([Member(1), Member(2)]),
            new GameClock(),
            new GeoMap(new byte[256], new byte[256], events, new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            new EclScript(
                [0x8000, 0x8020, 0x8000, 0x8000, 0x8000],
                code,
                0),
            pictureLoader: id => new DaxPicture(1, 1, 0, 0, [new byte[8]]),
            worldState: overland ? OverlandWorld() : new KrynnWorldState(),
            spriteLoader: Sprite);
        Assert.True(session.InitializeScene(), session.Status);
        Assert.False(session.AwaitingEclInput, session.Status);
        return session;
    }

    // DAMAGE: 9 points to the current member (eclvm.pas:EclDamage).
    private static readonly byte[] Damage =
    [
        0x2E, 0, 0xE0, 0, 0, 0, 0, 0, 9, 0, 0,
    ];

    /// <summary>The initial script's DAMAGE line, once its pause is passed.</summary>
    private static string Flat(string text) => text.Replace('\n', ' ');

    private static string PassDamage(ExplorationSession session)
    {
        Assert.Equal(EclEventKind.Damage, session.InteractionKind);
        var line = session.SceneText;
        Assert.Contains("Member 1", line);
        session.SubmitInteraction();
        return line;
    }

    /// <summary>PRINT of an inline string.</summary>
    private static byte[] Print(string text)
    {
        var packed = Pack(text);
        return [0x11, 0x80, (byte)packed.Length, .. packed];
    }

    private static ExplorationSession CreateSession(
        byte[] code,
        bool overland = false) =>
        new(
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
            pictureLoader: id => new DaxPicture(1, 1, 0, 0, [new byte[8]]),
            worldState: overland ? OverlandWorld() : new KrynnWorldState(),
            spriteLoader: Sprite);

    /// <summary>A SPRIT animation whose frame N has origin X of N times 10.</summary>
    private static DaxSpriteAnimation Sprite(byte id) =>
        new(Enumerable.Range(1, 3)
            .Select(frame => new DaxSpriteFrame(
                1,
                1,
                frame * 10,
                0,
                new(new byte[8], new bool[8])))
            .ToArray());

    private static ExplorationSession CreateSession(
        byte reaction,
        params string[] messages) =>
        CreateSession([], reaction, messages, true);

    /// <summary>The ENCOUNTER scene on the overland map (view3dFlag 0).</summary>
    private static ExplorationSession CreateOverlandSession(
        byte reaction,
        params string[] messages) =>
        CreateSession([], reaction, messages, true, overland: true);

    /// <summary>A restored world on the overland map at 1, 3.</summary>
    private static KrynnWorldState OverlandWorld()
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        zone0[0x186] = 1;
        zone0[0x188] = 3;
        return new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            5,
            5,
            0,
            0,
            0,
            3,
            2,
            [-1, -1, -1],
            [0, 0, 0]);
    }

    /// <summary>
    /// The ENCOUNTER scene after <paramref name="before"/>, which must stop
    /// for input first.
    /// </summary>
    private static ExplorationSession CreateSessionAfter(
        byte[] before,
        byte reaction,
        params string[] messages) =>
        CreateSession(before, reaction, messages, false);

    private static ExplorationSession CreateSession(
        byte[] before,
        byte reaction,
        string[] messages,
        bool expectEncounter,
        bool overland = false)
    {
        var body = new List<byte>(before);
        body.AddRange(EncounterBody(reaction, messages));
        body.Add(0x00);
        var code = new byte[Math.Max(0x60, 0x20 + body.Count + 0x10)];
        body.CopyTo(code, 0x20);
        var session = CreateSession(code, overland);
        Assert.True(session.InitializeScene(), session.Status);
        Assert.True(session.AwaitingEclInput, session.Status);
        if (expectEncounter)
        {
            Assert.Equal(EclEventKind.EncounterMenu, session.InteractionKind);
        }
        return session;
    }

    /// <summary>
    /// ENCOUNTER with sprite $23, wanted distance 2, picture $29, result
    /// address $4B00, <paramref name="reaction"/> for every answer, the
    /// three messages and flee values 9 and 12.
    /// </summary>
    private static byte[] EncounterBody(byte reaction, params string[] messages)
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
        body.AddRange([0, 9, 0, 12]);
        return body.ToArray();
    }

    /// <summary>
    /// HORIZONTAL MENU writing to $4B02 with one option per hotkey, each
    /// the hotkey followed by B.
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
            new())
        {
            // Enough to stay in play through DAMAGE's 9 points.
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
