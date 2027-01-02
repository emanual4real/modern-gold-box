using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Formats.World;
using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Status;
using ChampionsOfKrynn.Presentation.Temple;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationSessionTests
{
    [Theory]
    [InlineData(CombatOutcome.PlayerDefeat, 0x80, 0)]
    [InlineData(CombatOutcome.Continuing, 0x80, 9)]
    [InlineData(CombatOutcome.Continuing, 0x81, 9)]
    public void PausedCombatPersistsResultAndStopsOnlyAfterPartyDestruction(
        CombatOutcome outcome, ushort sourceResult, ushort expected)
    {
        // EclCombat and EclRun, eclvm.pas:982-1004, 2005.
        var code = new byte[0x40];
        byte[] instructions = [0x24, 0x09, 0, 9, 2, 0, 0x4B, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);
        var world = new KrynnWorldState();
        var session = CreateSession(CreateOpenMap(), 5, 5, script, worldState: world);
        session.WorldMemory.WriteWord(KrynnZone1Registers.ReviveFlag, 7);
        session.WorldMemory.WriteWord(KrynnZone1Registers.PartySize, 2);
        session.Encounter.SetDuel(true);

        Assert.True(session.InitializeScene(), session.Status);
        Assert.True(session.CombatReviveZone);
        Assert.True(session.CombatDuel);
        Assert.True(session.SubmitCombat(outcome, sourceResult, 1, bankFlagRaised: false), session.Status);

        Assert.Equal(expected, session.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(sourceResult, world.CombatResult);
        Assert.Equal(1, world.MonstersDefeated);
        Assert.False(session.CombatReviveZone);
        Assert.False(session.CombatDuel);
        Assert.Equal(outcome == CombatOutcome.PlayerDefeat ? 0 : 2,
            session.WorldMemory.ReadWord(KrynnZone1Registers.PartySize));
    }

    [Fact]
    public void MovementUsesFacingClockSearchAndAutomapServices()
    {
        var session = CreateSession(CreateOpenMap(), 5, 5);

        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.TurnLeft);
        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.ToggleSearch);
        session.Execute(ExplorationAction.MoveForward);
        session.Execute(ExplorationAction.ToggleAutomap);

        Assert.Equal(3, session.Map.X);
        Assert.Equal(4, session.Map.Y);
        Assert.Equal(MapFacing.West, session.Map.Facing);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
        Assert.True(session.Searching);
        Assert.True(session.AutomapVisible);
    }

    [Fact]
    public void MapMenuSharesExtendedModeWithMovement()
    {
        // eclvm.pas:GameLoop, line 2101: extendedMode 0, so a turn needs
        // Move first (explore.pas, lines 335-338 and 397-405).
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.MapMenu.ResetMovementMode();

        session.Execute(ExplorationAction.TurnLeft);
        Assert.Equal(MapFacing.North, session.Map.Facing);

        session.MapMenu.Begin(overland: false);
        session.MapMenu.HandleKey(MenuKey.Character('M'));
        var result = session.MapMenu.HandleKey(MenuKey.Left);
        Assert.Equal(MapMainMenuCommand.TurnLeft, result.Command);
        session.Execute(ExplorationAction.TurnLeft);

        Assert.Equal(MapFacing.West, session.Map.Facing);
    }

    [Theory]
    [InlineData('A', ExplorationAction.ToggleAutomap, 1)]
    [InlineData('S', ExplorationAction.ToggleSearch, 5)]
    public void AreaAndSearchKeepTheMapMenuHighlight(
        char key,
        ExplorationAction action,
        int option)
    {
        // explore.pas, lines 339-345 and 358-361 leave horizontalChoice
        // alone and keep the menu up.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.MapMenu.ResetMovementMode();
        session.MapMenu.Begin(overland: false);
        session.MapMenu.HandleKey(MenuKey.Character(key));

        session.Execute(action);

        Assert.Equal(option, session.SharedHorizontalChoice);
        Assert.Equal(option, session.MapMenu.Selection);
    }

    [Fact]
    public void AreaTogglesTheAutomapWhenTheAreaIsNotLocked()
    {
        // explore.pas, lines 340-342: zone0^.areaLock = 0.
        var session = CreateSession(CreateOpenMap(), 5, 5);

        session.Execute(ExplorationAction.ToggleAutomap);
        Assert.True(session.AutomapVisible);
        session.Execute(ExplorationAction.ToggleAutomap);

        Assert.False(session.AutomapVisible);
        Assert.False(session.HasTimeMessage);
    }

    [Fact]
    public void AreaInALockedAreaPrintsNotHereAndKeepsTheView()
    {
        // explore.pas, lines 340-344: zone0^.areaLock ($1F6) set and no
        // developer password: PrintAndPause('Not Here', Yellow, Black)
        // (textrend.pas:506-512), the automap left alone.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.WorldMemory.WriteWord(
            GbvmMemory.Zone0Base + 0x1F6 / 2,
            1);

        session.Execute(ExplorationAction.ToggleAutomap);

        Assert.False(session.AutomapVisible);
        var prompt = Assert.IsType<CreatureMessage>(session.TimePrompt);
        Assert.Equal("Not Here", prompt.Text);
        Assert.Equal(14, prompt.Foreground);
        Assert.Equal(0, prompt.Background);
        Assert.Null(session.TimeMessageWindow);
        Assert.Null(session.TimeBottomLine);
        session.AdvanceTimeMessage();
        Assert.False(session.HasTimeMessage);
    }

    [Fact]
    public void AreaInALockedAreaTogglesWithTheDeveloperPassword()
    {
        // explore.pas, line 340: ParamStr(2) = cmpStr overrides areaLock.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.WorldMemory.WriteWord(
            GbvmMemory.Zone0Base + 0x1F6 / 2,
            1);
        session.DeveloperUnlocked = true;

        session.Execute(ExplorationAction.ToggleAutomap);

        Assert.True(session.AutomapVisible);
        Assert.False(session.HasTimeMessage);
    }

    [Fact]
    public void ReturnToMapMenuAfterViewPrintsThePositionLine()
    {
        // viewchar.pas:383 DisplayNoncombatInterface prints the position
        // line (charhlp.pas:1548); View prints no message.
        var session = CreateSession(CreateOpenMap(), 5, 5);

        session.ReturnToMapMenu(redraw: true);

        Assert.False(session.HasTimeMessage);
        Assert.NotNull(session.PositionAndTime);
    }

    [Fact]
    public void ReturnToMapMenuWithoutARedrawChangesNothing()
    {
        var session = CreateSession(CreateOpenMap(), 5, 5);

        session.ReturnToMapMenu(redraw: false);

        Assert.False(session.HasTimeMessage);
        Assert.Null(session.PositionAndTime);
    }

    [Fact]
    public void StepIntoALockedDoorShowsTheLockedMenuAndWaits()
    {
        // explore.pas:ResolveMovement, lines 480-494: Bash, Pick with a
        // thief, Exit; the party does not move and the position line
        // waits for the answer (line 535).
        var party = new Party([DoorThief(openLocks: 0)]);
        var session = CreateSession(party, CreateDoorMap(2), 5, 5, null);

        session.Execute(ExplorationAction.MoveForward);
        var printedBeforeTheMenu = session.PositionAndTime;

        Assert.True(session.LockedDoorMenu.IsActive);
        Assert.Equal("Bash Pick Exit", session.LockedDoorMenu.MenuText);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        // explore.pas:MapMainMenu, line 386 printed before the menu ended.
        Assert.Equal("5,5 N 00:00", printedBeforeTheMenu);
    }

    [Fact]
    public void FailedPickClosesPickAtThisDoor()
    {
        // explore.pas:PickLock, line 173: doorOpen[1] := 0 whatever the
        // result; the next step at the door offers Bash and Exit only.
        var party = new Party([DoorThief(openLocks: 0)]);
        var session = CreateSession(party, CreateDoorMap(2), 5, 5, null);
        session.Execute(ExplorationAction.MoveForward);

        var result = session.HandleLockedDoorKey(MenuKey.Character('P'));

        Assert.True(result.Ended);
        Assert.False(session.LockedDoorMenu.IsActive);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal("Bash Exit", session.LockedDoorMenu.MenuText);
    }

    [Fact]
    public void AStepReopensEveryChoice()
    {
        // explore.pas:MovePartyForward3D, line 275: FillChar(doorOpen, 1)
        // after the party steps through, so the next door offers Pick
        // again.
        var thief = DoorThief(openLocks: 0);
        thief.Abilities[Ability.Strength] = new(25, 25);
        var session = CreateSession(
            new Party([thief]),
            CreateDoorMap(2, doorRows: [5, 4]),
            5,
            5,
            null);
        session.Execute(ExplorationAction.MoveForward);
        session.HandleLockedDoorKey(MenuKey.Character('P'));
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal("Bash Exit", session.LockedDoorMenu.MenuText);

        session.HandleLockedDoorKey(MenuKey.Character('B'));
        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal("Bash Pick Exit", session.LockedDoorMenu.MenuText);
    }

    [Fact]
    public void SuccessfulPickStepsThroughAndPrints()
    {
        var session = CreateSession(
            new Party([DoorThief(openLocks: 100)]),
            CreateDoorMap(2),
            5,
            5,
            null);
        session.Execute(ExplorationAction.MoveForward);

        session.HandleLockedDoorKey(MenuKey.Character('P'));

        // Lines 532-535: MovePartyForward3D, then PrintPositionAndTime.
        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        Assert.Equal("5,4 N 00:01", session.PositionAndTime);
    }

    [Fact]
    public void PickAtAHeldBarrierOnlyClosesPick()
    {
        // explore.pas:ResolveMovement, line 518: at a held barrier Pick
        // sets doorOpen[1] := 0 and does not roll. A party too weak to
        // bash still has Bash; once it fails, only Exit is left and no
        // menu shows (lines 512-513).
        var session = CreateSession(
            new Party([DoorThief(openLocks: 100)]),
            CreateDoorMap(3),
            5,
            5,
            null);
        session.Execute(ExplorationAction.MoveForward);
        session.HandleLockedDoorKey(MenuKey.Character('P'));
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));

        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal("Bash Exit", session.LockedDoorMenu.MenuText);
        // explore.pas:BashDoor, line 127: Strength below 18 at a held
        // barrier closes Bash.
        session.HandleLockedDoorKey(MenuKey.Character('B'));
        session.Execute(ExplorationAction.MoveForward);

        Assert.False(session.LockedDoorMenu.IsActive);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
    }

    [Fact]
    public void EscapeLeavesTheDoorAndItsChoicesAsTheyWere()
    {
        var session = CreateSession(
            new Party([DoorThief(openLocks: 100)]),
            CreateDoorMap(2),
            5,
            5,
            null);
        session.Execute(ExplorationAction.MoveForward);

        var result = session.HandleLockedDoorKey(MenuKey.Escape);

        Assert.True(result.Ended);
        Assert.Null(result.Action);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal("Bash Pick Exit", session.LockedDoorMenu.MenuText);
    }

    [Fact]
    public void KnockSpendsTheSpellAndStepsThrough()
    {
        // explore.pas:PartyCastsKnock (lines 208-219): the first member
        // with Knock memorized loses it and the door opens.
        var mage = new Character(
            new(new(1), "Mage", Race.Human, CharacterClass.Mage, 0, 0),
            new(),
            new());
        mage.Spells.SetMemorized(0, new(SpellKind.Knock));
        var session = CreateSession(
            new Party([mage]),
            CreateDoorMap(2),
            5,
            5,
            null);
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal("Bash Knock Exit", session.LockedDoorMenu.MenuText);

        session.HandleLockedDoorKey(MenuKey.Character('K'));

        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        Assert.True(mage.Spells.Memorized[0]!.Pending);
    }

    private static Character DoorThief(byte openLocks)
    {
        var thief = new Character(
            new(new(1), "Thief", Race.Human, CharacterClass.Thief, 0, 0),
            new(),
            new());
        thief.Progression.SetClassLevel(6, 1);
        thief.Runtime.SetThiefSkill(1, openLocks);
        thief.Abilities[Ability.Strength] = new(10, 10);
        return thief;
    }

    // A wall north of (5, y) for each row in doorRows, whose barrier is
    // barrierType.
    private static GeoMap CreateDoorMap(
        byte barrierType,
        int[]? doorRows = null)
    {
        var walls = new byte[256];
        var barriers = new byte[256];
        foreach (var row in doorRows ?? [5])
        {
            walls[row * 16 + 5] = 0x10;
            barriers[row * 16 + 5] = barrierType;
        }
        return new(walls, new byte[256], new byte[256], barriers);
    }

    [Theory]
    // viewchar.pas:SelectPrevNextChar, lines 1094-1105: Up selects the
    // previous member and the last from the head; Down the next and the
    // head after the last. Other extended keys do nothing (user decision of
    // 2026-12-27; CoK takes them to the head).
    [InlineData(MenuScanCode.Up, 0, 2)]
    [InlineData(MenuScanCode.Up, 1, 0)]
    [InlineData(MenuScanCode.Up, 2, 1)]
    [InlineData(MenuScanCode.Down, 0, 1)]
    [InlineData(MenuScanCode.Down, 1, 2)]
    [InlineData(MenuScanCode.Down, 2, 0)]
    public void UpAndDownInTheCommandMenuSelectThePreviousOrNextMember(
        byte scanCode,
        int start,
        int expected)
    {
        Character Member(int id) => new(
            new(new(id), $"Member {id}", Race.Human,
                CharacterClass.Fighter, 0, 0),
            new(),
            new());
        var party = new Party([Member(1), Member(2), Member(3)]);
        var session = CreateSession(
            party,
            CreateOpenMap(),
            5,
            5,
            sceneScript: null);
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();
        party.TrySelectIndex(start);

        var result = session.MapMenu.HandleKey(MenuKey.Scan(scanCode));
        Assert.Equal(MapMainMenuCommand.SelectCharacter, result.Command);
        Assert.False(result.Ended);
        session.SelectCharacter(result.Character!.Value);

        Assert.Same(party.Members[expected], party.Current);
        // explore.pas, lines 372-373: DisplayParty, then
        // PrintPositionAndTime; the menu stays up (line 375).
        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
        Assert.True(session.MapMenu.IsActive);
    }

    [Theory]
    // explore.pas:MapMainMenu, lines 389-414: Left and Right play the
    // step sound (soundIds[6]); Down does not.
    [InlineData(ExplorationAction.TurnLeft, MapFacing.West, true)]
    [InlineData(ExplorationAction.TurnRight, MapFacing.East, true)]
    [InlineData(ExplorationAction.TurnAround, MapFacing.South, false)]
    public void TurnsPlayTheStepSoundOnlyForLeftAndRight(
        ExplorationAction action,
        MapFacing facing,
        bool sound)
    {
        var commands = new List<ushort>();
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            soundCommand: commands.Add);

        session.Execute(action);

        Assert.Equal(facing, session.Map.Facing);
        Assert.Equal(
            sound ? [KrynnSoundCommands.Step] : Array.Empty<ushort>(),
            commands);
    }

    [Fact]
    public void TurnsPrintPositionAndTimeAndKeepTheMenuUp()
    {
        // Lines 397-405: PrintPositionAndTime after the redraw, and the
        // Exit menu stays up.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();
        session.MapMenu.HandleKey(MenuKey.Character('M'));
        var result = session.MapMenu.HandleKey(MenuKey.Character('4'));
        Assert.Equal(MapMainMenuCommand.TurnLeft, result.Command);

        session.Execute(ExplorationAction.TurnLeft);

        Assert.Equal("5,5 W 00:00", session.PositionAndTime);
        Assert.True(session.MapMenu.IsActive);
    }

    [Fact]
    public void TurnsOutsideMovementModeDoNothing()
    {
        var commands = new List<ushort>();
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            soundCommand: commands.Add);
        session.MapMenu.ResetMovementMode();

        session.Execute(ExplorationAction.TurnLeft);

        Assert.Equal(MapFacing.North, session.Map.Facing);
        Assert.Empty(commands);
        Assert.Null(session.PositionAndTime);
    }

    [Fact]
    public void ForwardStepEndsTheMenuAndPrintsTheNewPosition()
    {
        // Lines 383-388 end the menu; ResolveMovement (explore.pas,
        // lines 533-535) steps and prints the position again.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();
        session.MapMenu.HandleKey(MenuKey.Character('M'));
        var result = session.MapMenu.HandleKey(MenuKey.Character('8'));
        Assert.True(result.Ended);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        Assert.Equal("5,4 N 00:01", session.PositionAndTime);
        Assert.False(session.MapMenu.IsActive);
    }

    [Fact]
    public void ForwardStepOffTheMapSetsLeaveMapAndWraps()
    {
        // explore.pas:MoveForward (lines 238-257) sets zone1^.leaveMap;
        // MovePartyForward3D (lines 268-273) then wraps to the far edge.
        var session = CreateSession(CreateOpenMap(), 5, 0);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(1, session.WorldMemory.ReadWord(KrynnZone1Registers.LeaveMap));
        Assert.Equal((5, 15), (session.Map.X, session.Map.Y));

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(0, session.WorldMemory.ReadWord(KrynnZone1Registers.LeaveMap));
    }

    [Fact]
    public void BeginMapMenuClearsMoveLocked()
    {
        // explore.pas:MapMainMenu, line 324.
        var world = new KrynnWorldState();
        world.SetMoveLocked(255);
        var session = CreateSession(CreateOpenMap(), 5, 5, worldState: world);

        session.BeginMapMenu();

        Assert.Equal(0, world.MoveLocked);
        Assert.Equal(0, session.WorldMemory.ReadWord(KrynnZone1Registers.MoveLocked));
        Assert.True(session.MapMenu.IsActive);
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
    }

    [Fact]
    public void BlockedWallDoesNotMoveOrAdvanceClock()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        var barriers = new byte[256];
        northEast[0] = 0x10;
        var session = CreateSession(
            new GeoMap(
                northEast,
                southWest,
                new byte[256],
                barriers),
            0,
            0);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal((0, 0), (session.Map.X, session.Map.Y));
        Assert.Equal(0, session.Clock[GameClockUnit.Minute]);
        Assert.Contains("blocked", session.Status);
    }

    [Fact]
    public void RestoredMoveLockCancelsOneStepAndClearsRegister()
    {
        var world = new KrynnWorldState();
        world.SetMoveLocked(255);
        world.SetSearchFlags(3);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            worldState: world);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.True(session.Searching);
        Assert.Equal(0, world.MoveLocked);
        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(
                KrynnZone1Registers.MoveLocked));
        session.Execute(ExplorationAction.MoveForward);
        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
    }

    [Fact]
    public void ViewportFindsFrontAndSideWallsAtSourceDepth()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        northEast[4 * 16 + 5] = 0x20;
        northEast[3 * 16 + 4] = 0x30;
        northEast[3 * 16 + 6] = 0x40;
        northEast[4 * 16 + 3] = 0x70;
        northEast[5 * 16 + 4] = 0x50;
        northEast[5 * 16 + 6] = 0x60;
        southWest[5 * 16 + 5] = 0x03;
        southWest[4 * 16 + 5] = 0x02;
        var map = new ExplorationMapState(
            new(
                northEast,
                southWest,
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North);

        var viewport = new ExplorationViewportService().Build(map);

        Assert.Equal(2, viewport.FrontWall);
        Assert.Equal(1, viewport.FrontDistance);
        Assert.Equal(3, viewport.LeftWall);
        Assert.Equal(0, viewport.RightWall);
        // view3d.pas: the party's row is drawn last (lines 455-485).
        Assert.Contains(new ExplorationWallSlice(3, 7, 0, 0), viewport.Slices);
        Assert.Contains(new ExplorationWallSlice(5, 6, -5, 1), viewport.Slices);
        Assert.Contains(new ExplorationWallSlice(6, 6, 9, 1), viewport.Slices);
    }

    [Fact]
    public void LoadedMapAndWallSetsAreRecordedForSaving()
    {
        // eclvm.pas:EclLoadFiles, line 507, and view3d.pas:LoadWallSet,
        // lines 532-546: only the first slot of a block is recorded.
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x21, 0, 32, 0, 2, 0, 255,
            0x37, 0, 1, 0, 255, 0, 255,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var world = CreateOverlandWorld();
        var block = new byte[DaxWallSetCodec.BlockLength];
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            mapLoader: _ => new(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            wallSetLoader: id => new(id, id, [block, block]),
            worldState: world);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(32, world.GeoMapId);
        Assert.Equal([1, -1, -1], world.WallIds.ToArray());
        Assert.Equal([1, -1, -1], world.WallSlots.ToArray());
    }

    [Fact]
    public void ViewDrawsBeyondAWallDirectlyAhead()
    {
        // view3d.pas:Display3DMapView draws every row, far to near, so the
        // hall shows through an archway in the party's own cell.
        var northEast = new byte[256];
        northEast[5 * 16 + 5] = 0x10;
        northEast[3 * 16 + 5] = 0x20;
        var map = new ExplorationMapState(
            new(northEast, new byte[256], new byte[256], new byte[256]),
            5,
            5,
            MapFacing.North);

        var viewport = new ExplorationViewportService().Build(map);

        // Both sweeps of a row start at the middle cell, so it is drawn
        // twice.
        Assert.Equal(
            [
                new ExplorationWallSlice(2, 0, 5, 4),
                new ExplorationWallSlice(2, 0, 5, 4),
                new ExplorationWallSlice(1, 6, 2, 1),
                new ExplorationWallSlice(1, 6, 2, 1),
            ],
            viewport.Slices);
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(6, 6)]
    public void FarWallHasNoGapBetweenNeighbouringFronts(
        int neighbourX,
        int fillerColumn)
    {
        // view3d.pas:Display3DMapView, lines 311-374: form 9 fills the view
        // column between two fronts two cells ahead.
        var northEast = new byte[256];
        northEast[3 * 16 + 5] = 0x10;
        northEast[3 * 16 + neighbourX] = 0x10;
        var map = new ExplorationMapState(
            new(northEast, new byte[256], new byte[256], new byte[256]),
            5,
            5,
            MapFacing.North);

        var viewport = new ExplorationViewportService().Build(map);

        Assert.Contains(
            new ExplorationWallSlice(1, 9, fillerColumn, 4),
            viewport.Slices);
    }

    [Fact]
    public void EgaBackdropBandsFillElevenByElevenView()
    {
        var backdrop = ExplorationBackdropLayout.Ega;

        Assert.Equal(88, backdrop.Width);
        Assert.Equal(
            backdrop.Height,
            backdrop.SkyHeight +
            backdrop.HorizonHeight +
            backdrop.FloorHeight);
    }

    [Fact]
    public void MovementEventRunsSearchLocationEntry()
    {
        var events = new byte[256];
        events[15 * 16] = 1;
        var map = new GeoMap(
            new byte[256],
            new byte[256],
            events,
            new byte[256]);
        var code = new byte[0x40];
        code[0] = 0x0A;
        code[0x20] = 0x00;
        var script = new EclScript(
        [
            0x8000,
            0x8020,
            0x8000,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            map,
            0,
            0,
            script);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(15, session.Map.Y);
        Assert.Contains("Event 1", session.Status);
        Assert.Null(session.Ecl.UnsupportedEvent);
    }

    [Fact]
    public void EclResourceEventsPrepareMapAndPicture()
    {
        var map = CreateOpenMap();
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[0, 0, 0, 0, 0, 0, 0, 0]]);
        var wallSet = new WallSetDefinition(
            3,
            3,
            [new byte[DaxWallSetCodec.BlockLength]]);
        var handler = new ExplorationEclEventHandler(
            id => id == 12 ? map : throw new KeyNotFoundException(),
            id => id == 7 ? picture : throw new KeyNotFoundException(),
            wallSetLoader:
                id => id == 3 ? wallSet : throw new KeyNotFoundException());
        var scriptSession = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));
        // eclmenu.pas:EclInit, line 283: no portrait staged, so
        // eclvm.pas:EclPicture, line 350 loads PIC.
        scriptSession.Memory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);

        handler.Handle(
            new(EclEventKind.LoadFiles, Values: [12, 0, 0]),
            scriptSession);
        handler.Handle(
            new(EclEventKind.Picture, 7),
            scriptSession);
        handler.Handle(
            new(EclEventKind.LoadPieces, Values: [3, 255, 255]),
            scriptSession);

        Assert.Same(map, handler.PendingMap);
        Assert.Same(picture, handler.PendingPicture);
        Assert.Same(wallSet.Blocks[0], handler.WallSetChanges[1]?.Blocks[0]);
        Assert.Null(handler.WallSetChanges[2]);
    }

    [Fact]
    public void RefreshMapRedrawsTheViewOverAShownPicture()
    {
        // eclvm.pas:EclCall $AE11, lines 1726-1738: eclGraphics makes the
        // map view replace the picture; PICTURE (line 351) sets it.
        var picture = new DaxPicture(1, 1, 0, 0, [[0, 0, 0, 0, 0, 0, 0, 0]]);
        var handler = new ExplorationEclEventHandler(
            pictureLoader: id => id == 7
                ? picture
                : throw new KeyNotFoundException());
        var scriptSession = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));
        scriptSession.Memory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);

        handler.Handle(new(EclEventKind.Picture, 7), scriptSession);
        Assert.Same(picture, handler.PendingPicture);

        handler.Handle(new(EclEventKind.RefreshMap), scriptSession);

        Assert.Null(handler.PendingPicture);
        Assert.True(handler.ClearPicture);
    }

    [Fact]
    public void RefreshMapAfterAPartyMoveClearsThePictureAndTheRequest()
    {
        // eclmenu.pas:688, 694 and 711 set partyMoved.
        var handler = new ExplorationEclEventHandler();
        var scriptSession = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));
        scriptSession.Memory.WriteWord(0xC04B, 13);
        Assert.True(scriptSession.Memory.PartyMoved);

        handler.Handle(new(EclEventKind.RefreshMap), scriptSession);

        Assert.True(handler.ClearPicture);
        Assert.False(scriptSession.Memory.PartyMoved);
    }

    [Fact]
    public void AScriptStepForwardMarksThePartyMoved()
    {
        // eclmenu.pas:EclMoveForward, line 1031.
        var handler = new ExplorationEclEventHandler();
        var scriptSession = new EclSession(
            new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8000], new byte[1], 0));

        handler.Handle(new(EclEventKind.MoveForward), scriptSession);

        Assert.True(scriptSession.Memory.PartyMoved);
    }

    [Fact]
    public void RefreshMapWithNothingToRedrawLeavesThePicture()
    {
        var handler = new ExplorationEclEventHandler();
        var scriptSession = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(new(EclEventKind.RefreshMap), scriptSession);

        Assert.False(handler.ClearPicture);
    }

    [Theory]
    [InlineData(8, 10)]
    [InlineData(10, 11)]
    public void EclSoundEffectDispatchesSourceCommand(
        ushort effect,
        ushort command)
    {
        ushort? played = null;
        var handler = new ExplorationEclEventHandler(
            soundCommand: id => played = id);
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(
            new(EclEventKind.SoundEffect, effect),
            session);

        Assert.Equal(command, played);
    }

    [Fact]
    public void ProgramZeroRequestsMainMenu()
    {
        var handler = new ExplorationEclEventHandler();
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(
            new(
                EclEventKind.ProgramMenu,
                Values: [0]),
            session);

        Assert.True(handler.MainMenuProgramRequested);
        Assert.False(handler.CampProgramRequested);
        Assert.Null(handler.UnsupportedEvent);
    }

    [Fact]
    public void ProgramNineRequestsCamp()
    {
        var handler = new ExplorationEclEventHandler();
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(
            new(
                EclEventKind.ProgramMenu,
                Values: [9]),
            session);

        Assert.True(handler.CampProgramRequested);
        // eclvm.pas:1817-1821: with no area map up the script ends after camp.
        Assert.True(session.State.Stopped);
        Assert.False(handler.MainMenuProgramRequested);
        Assert.Null(handler.UnsupportedEvent);
    }

    [Fact]
    public void OversizedEclMessagePausesForPagedContinuation()
    {
        var handler = new ExplorationEclEventHandler();
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));
        var text = string.Join(
            " ",
            Enumerable.Range(0, 50)
                .Select(index =>
                    $"message{index:D2}"));

        Assert.Throws<EclInteractionRequiredException>(
            () => handler.Handle(
                new(EclEventKind.Print, Text: text),
                session));
        var first = Assert.Single(handler.Messages);
        Assert.True(handler.AdvanceMessagePage());
        var second = Assert.Single(handler.Messages);
        Assert.NotEqual(first, second);
        Assert.True(handler.AdvanceMessagePage());
        Assert.False(handler.AdvanceMessagePage());
    }

    [Fact]
    public void SuccessfulMovementDispatchesStepSound()
    {
        var commands = new List<ushort>();
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            soundCommand: commands.Add);

        session.Execute(
            ExplorationAction.MoveForward);

        // explore.pas:MovePartyForward3D, line 266, then
        // eclvm.pas:GameLoop, lines 2136-2137 again because the position
        // changed.
        Assert.Equal(
            [10, 10],
            commands);
    }

    [Fact]
    public void AreaGraphicsLoadPiecesUsesFirstAndThirdArguments()
    {
        var definition = new WallSetDefinition(
            1,
            1,
            [
                new byte[DaxWallSetCodec.BlockLength],
                new byte[DaxWallSetCodec.BlockLength],
            ]);
        var handler = new ExplorationEclEventHandler(
            wallSetLoader: id =>
                id == 1
                    ? definition
                    : throw new InvalidOperationException(
                        $"WALLDEF {id} must not be requested."));
        var scriptSession = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));
        scriptSession.Memory.WriteWord(0x4BE7, 1);
        scriptSession.Memory.WriteWord(0x4BE8, 1);

        handler.Handle(
            new(EclEventKind.LoadPieces, Values: [1, 2, 255]),
            scriptSession);

        Assert.NotNull(handler.WallSetChanges[1]);
        Assert.NotNull(handler.WallSetChanges[2]);
        Assert.Equal(
            0,
            handler.WallSetChanges[1]!.SymbolShift);
        Assert.Equal(
            0,
            handler.WallSetChanges[2]!.SymbolShift);
        Assert.Null(handler.WallSetChanges[3]);
    }

    [Fact]
    public void NewScriptLoadsAndRunsOriginalEntrySequence()
    {
        var events = new byte[256];
        events[15 * 16] = 1;
        var oldCode = new byte[0x40];
        oldCode[0] = 0x0A;
        oldCode[0x20] = 0x20;
        oldCode[0x21] = 0;
        oldCode[0x22] = 12;
        var oldScript = new EclScript(
        [
            0x8000,
            0x8020,
            0x8000,
            0x8000,
            0x8000,
        ],
            oldCode,
            0);
        var newCode = new byte[0x40];
        var newScript = new EclScript(
            Enumerable.Repeat((ushort)0x8010, 5).ToArray(),
            newCode,
            0);
        var loaded = new List<byte>();
        var session = CreateSession(
            new GeoMap(
                new byte[256],
                new byte[256],
                events,
                new byte[256]),
            0,
            0,
            oldScript,
            id =>
            {
                loaded.Add(id);
                return newScript;
            });

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal([12], loaded);
        Assert.Contains("Event 1", session.Status);
        Assert.Null(session.Ecl.UnsupportedEvent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NewScriptResumesRemainingEntryPointsAfterPrompt(
        int pausedEntry)
    {
        // NewEclDone, eclvm.pas:2020-2048 runs Initial, VmRun and Search.
        var oldCode = new byte[] { 0x20, 0, 12, 0x00 };
        var oldScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            oldCode,
            0);
        var newCode = new byte[0x60];
        WriteNewScriptEntry(newCode, 0x10, 1, pausedEntry == 0);
        WriteNewScriptEntry(newCode, 0x20, 2, pausedEntry == 1);
        WriteNewScriptEntry(newCode, 0x30, 3, pausedEntry == 2);
        var newScript = new EclScript(
        [
            0x8020,
            0x8030,
            0x8000,
            0x8000,
            0x8010,
        ], newCode, 0);
        var session = CreateSession(
            CreateOpenMap(), 0, 0, oldScript,
            id =>
            {
                Assert.Equal(12, id);
                return newScript;
            });

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Equal(EclEventKind.InputNumber, session.InteractionKind);
        Assert.Equal(pausedEntry + 1, session.WorldMemory.ReadWord(0x4B00));

        session.TypeInteraction('7');
        Assert.True(session.SubmitInteraction(), session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(3, session.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(7, session.WorldMemory.ReadWord(0x4B01));
    }

    [Fact]
    public void NewScriptClearsTheTemporaryScriptWords()
    {
        // eclvm.pas:EclNewEcl, line 484, runs eclmenu.pas:EclInit, whose
        // lines 296-299 zero $4C00..$4C1F. The outpost's tithe flag $4C06
        // is also the overland step counter.
        byte[] oldCode =
        [
            0x09, 0, 1, 2, 0x06, 0x4C, // SAVE 1 -> $4C06
            0x09, 0, 1, 2, 0x27, 0x4C, // SAVE 1 -> $4C27, which persists
            0x20, 0, 12,
            0x00,
        ];
        var oldScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            oldCode,
            0);
        var newScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            new byte[] { 0x00 },
            0);
        var session = CreateSession(
            CreateOpenMap(), 0, 0, oldScript, _ => newScript);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(0, session.WorldMemory.ReadWord(0x4C06));
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4C27));
        // eclvm.pas:NewEclDone, lines 2032-2033: prevEcl names the new
        // script once its initial entry has run.
        Assert.Equal(12, session.WorldMemory.ReadWord(0x4BF2));
    }

    [Fact]
    public void NewScriptRequestedAfterPromptStartsANestedEntrySequence()
    {
        // NewEclDone repeats for NEWECL from any entry script, eclvm.pas:2022-2048.
        var oldScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            new byte[] { 0x20, 0, 12, 0x00 },
            0);
        var firstCode = new byte[0x40];
        byte[] firstEntry =
        [
            0x0F, 0, 0, 2, 1, 0x4B,
            0x20, 0, 13,
            0x00,
        ];
        Array.Copy(firstEntry, 0, firstCode, 0x10, firstEntry.Length);
        var first = new EclScript(
        [
            0x8030, 0x8030, 0x8000, 0x8000, 0x8010,
        ], firstCode, 0);
        var finalCode = new byte[0x40];
        WriteNewScriptEntry(finalCode, 0x10, 4, false);
        WriteNewScriptEntry(finalCode, 0x20, 5, false);
        WriteNewScriptEntry(finalCode, 0x30, 6, false);
        var final = new EclScript(
        [
            0x8020, 0x8030, 0x8000, 0x8000, 0x8010,
        ], finalCode, 0);
        var loaded = new List<byte>();
        var session = CreateSession(
            CreateOpenMap(), 0, 0, oldScript,
            id =>
            {
                loaded.Add(id);
                return id == 12 ? first : final;
            });

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Equal(EclEventKind.InputNumber, session.InteractionKind);
        session.TypeInteraction('8');
        Assert.True(session.SubmitInteraction(), session.Status);

        Assert.Equal([12, 13], loaded);
        Assert.False(session.AwaitingEclInput);
        Assert.Equal(6, session.WorldMemory.ReadWord(0x4B00));
    }

    [Fact]
    public void NewScriptRestoresTheSavedCharacterAfterItsSearchScript()
    {
        // eclvm.pas:NewEclDone, lines 2029 and 2042-2044: the block saves
        // the current character before its entry scripts and makes it
        // current again after them, whatever restoreChar holds (here a
        // top-level RETURN, which does not restore, ends LOAD CHARACTER's
        // script).
        var oldScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            new byte[] { 0x20, 0, 12, 0x00 },
            0);
        var newCode = new byte[0x20];
        newCode[0] = 0x13;
        byte[] initial = [0x0A, 0, 1, 0x13];
        Array.Copy(initial, 0, newCode, 0x10, initial.Length);
        var newScript = new EclScript(
        [
            0x8000, 0x8000, 0x8000, 0x8000, 0x8010,
        ], newCode, 0);
        var (party, first, second) = CreateTwoMemberParty();
        var session = CreateSession(
            party, CreateOpenMap(), 0, 0, oldScript, _ => newScript);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Same(first, party.Current);
        Assert.NotSame(second, party.Current);
    }

    [Fact]
    public void MainMenuStepSavesTheCharacterExitRestores()
    {
        // eclvm.pas:GameLoop, line 2104: the character current when the
        // main menu ends is saved; LOAD CHARACTER (line 182) and EXIT
        // (lines 59-62) bring it back.
        var events = new byte[256];
        events[15 * 16] = 1;
        var code = new byte[0x40];
        byte[] search = [0x09, 0, 7, 2, 0, 0x4B, 0x0A, 0, 0, 0x00];
        Array.Copy(search, 0, code, 0x20, search.Length);
        var script = new EclScript(
        [
            0x8000, 0x8020, 0x8000, 0x8000, 0x8000,
        ], code, 0);
        var (party, _, second) = CreateTwoMemberParty();
        var session = CreateSession(
            party,
            new GeoMap(new byte[256], new byte[256], events, new byte[256]),
            0,
            0,
            script);
        Assert.True(session.InitializeScene(), session.Status);
        party.TrySelectIndex(1);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(7, session.WorldMemory.ReadWord(0x4B00));
        Assert.Same(second, party.Current);
    }

    private static (Party Party, Character First, Character Second)
        CreateTwoMemberParty()
    {
        Character Member(int id) => new(
            new(new(id), $"Member {id}", Race.Human,
                CharacterClass.Fighter, 0, 0),
            new(),
            new());
        var first = Member(1);
        var second = Member(2);
        return (new Party([first, second]), first, second);
    }

    private static ExplorationSession CreateSession(
        Party party,
        GeoMap map,
        int x,
        int y,
        EclScript? sceneScript,
        Func<byte, EclScript>? scriptLoader = null) =>
        new(
            party,
            new GameClock(),
            map,
            x,
            y,
            MapFacing.North,
            new FixedRandom(),
            sceneScript,
            scriptLoader: scriptLoader);

    // eclvm.pas:1909-1912: the award says so and waits before the script goes on.
    [Fact]
    public void AnExperienceAwardIsAnnounced()
    {
        var events = new byte[256];
        events[0] = 1;
        var code = new byte[0x40];
        // AWARD EXPERIENCE ($41) for the whole party, 10 points.
        byte[] instructions = [0x41, 0, 1, 0, 10, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var member = new Character(new(new(1), "Explorer", Race.Human, CharacterClass.Fighter, 0, 0), new(), new());
        member.Progression.SetClassLevel((int)CharacterClass.Fighter, 1);
        var session = CreateSession(
            new Party([member]), new GeoMap(new byte[256], new byte[256], events, new byte[256]), 0, 0,
            new EclScript([0x8000, 0x8020, 0x8000, 0x8000, 0x8000], code, 0));

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(EclEventKind.Print, session.InteractionKind);
        Assert.StartsWith("Congratulations the party gains", string.Join(" ", session.Ecl.Messages));
    }

    [Fact]
    public void NumericEclPromptPausesAndResumesCurrentSession()
    {
        var events = new byte[256];
        events[15 * 16] = 1;
        var code = new byte[0x40];
        var instructions = new byte[]
        {
            0x0F, 0, 0, 2, 0, 0x4B,
            0x00,
        };
        Array.Copy(
            instructions,
            0,
            code,
            0x20,
            instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8020,
            0x8000,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            new GeoMap(
                new byte[256],
                new byte[256],
                events,
                new byte[256]),
            0,
            0,
            script);

        session.Execute(ExplorationAction.MoveForward);
        Assert.True(session.AwaitingEclInput);
        Assert.Equal(EclEventKind.InputNumber, session.InteractionKind);

        session.TypeInteraction('4');
        session.TypeInteraction('2');

        Assert.True(session.SubmitInteraction());
        Assert.False(session.AwaitingEclInput);
        Assert.Contains("continued", session.Status);
    }

    [Fact]
    public void InitialEntryLoadsPictureBeforeMovement()
    {
        var code = new byte[0x40];
        var instructions = new byte[]
        {
            0x0E, 0, 7,
            0x00,
        };
        Array.Copy(
            instructions,
            0,
            code,
            0x20,
            instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8000,
            0x8000,
            0x8020,
        ],
            code,
            0);
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[0, 0, 0, 0, 0, 0, 0, 0]]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: id =>
                id == 7 ? picture : throw new KeyNotFoundException());

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Same(picture, session.ScenePicture);
    }

    [Fact]
    public void LoadFiles127IsANoOpWithoutConfiguredMapLoader()
    {
        // EclLoadFiles, eclvm.pas:496-548 treats 127 as no map request.
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x21, 0, 127, 0, 127, 0, 127,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script);

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Null(session.Ecl.PendingMap);
        Assert.Null(session.InteractionKind);
    }

    [Fact]
    public void DemoAdvancesAndCyclesPictureFrames()
    {
        var code = new byte[0x50];
        byte[] instructions =
        [
            0x0E, 0, 7,
            0x2D, 2, 0x03, 0x68,
            0x2D, 2, 0x03, 0x68,
            0x00,
        ];
        Array.Copy(
            instructions,
            0,
            code,
            0x20,
            instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8000,
            0x8000,
            0x8020,
        ],
            code,
            0);
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [
                new byte[8],
                new byte[8],
            ]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: _ => picture);

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Equal(EclEventKind.AdvancePictureFrame,
            session.InteractionKind);
        Assert.Equal(0, session.ScenePictureFrame);

        Assert.True(session.SubmitAutomaticInteraction());
        Assert.Equal(1, session.ScenePictureFrame);
        Assert.Equal(EclEventKind.AdvancePictureFrame,
            session.InteractionKind);

        Assert.True(session.SubmitAutomaticInteraction());
        Assert.True(session.SceneCompleted);
    }

    [Fact]
    public void Picture255In3DViewKeepsThePositionLine()
    {
        // eclvm.pas:366-374 with mapview.pas:75-92: with view3dFlag
        // ($4BE6) set only the view inset is drawn again, so the line
        // printed at explore.pas:535 stays.
        var code = new byte[0x40];
        byte[] instructions =
            [0x09, 0, 1, 2, 0xE6, 0x4B, 0x0E, 0, 255, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8020, 0x8020, 0x8020, 0x8020, 0x8020],
            code,
            0);
        var session = CreateSession(CreateOpenMap(), 5, 5, script);
        session.ReturnToMapMenu(redraw: true);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal("5,4 N 00:01", session.PositionAndTime);
    }

    [Fact]
    public void Picture255PreservesInitialWallAssets()
    {
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x37, 0, 1, 0, 2, 0, 255, 0,
            0x0E, 0, 255,
            0x00,
        ];
        Array.Copy(
            instructions,
            0,
            code,
            0x20,
            instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8000,
            0x8000,
            0x8020,
        ],
            code,
            0);
        var first = new WallSetDefinition(
            1,
            1,
            [new byte[DaxWallSetCodec.BlockLength]]);
        var second = new WallSetDefinition(
            2,
            2,
            [new byte[DaxWallSetCodec.BlockLength]]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            wallSetLoader: id => id switch
            {
                1 => first,
                2 => second,
                _ => throw new KeyNotFoundException(),
            },
            pictureLoader: _ =>
                throw new InvalidOperationException(
                    "PICTURE 255 must not load a DAX entry."));

        Assert.True(session.InitializeScene());
        Assert.NotNull(session.WallSets[0]);
        Assert.NotNull(session.WallSets[1]);
        Assert.Null(session.ScenePicture);
    }

    [Fact]
    public void RestoredOverlandWorldLeavesWallSetsUnloaded()
    {
        // saveload.pas:702-706: no reload on the overland, where the saved
        // wall set can be another disk's than the current one.
        var world = new KrynnWorldState(
            new byte[KrynnWorldState.Zone0Length],
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            3,
            5,
            5,
            0,
            0,
            0,
            1,
            4,
            [5, -1, -1],
            [1, 0, 0]);

        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            wallSetLoader: id => throw new KeyNotFoundException(),
            worldState: world);

        Assert.All(session.WallSets, Assert.Null);
    }

    [Fact]
    public void RestoredWorldReloadsSavedWallSets()
    {
        var definition = new WallSetDefinition(
            11,
            3,
            [new byte[DaxWallSetCodec.BlockLength]]);
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        zone0[(GbvmMemory.View3DAddress - 0x4B00) * 2] = 1;
        var world = new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            5,
            5,
            0,
            0,
            0,
            1,
            4,
            [11, -1, -1],
            [2, 0, 0]);

        Assert.True(world.View3D);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            wallSetLoader: id =>
            {
                Assert.Equal(11, id);
                return definition;
            },
            worldState: world);

        // saveload.pas:706 reloads with view3d.pas:LoadWallSet: in slot 2
        // the symbols move up one set (line 520), and a single block loads
        // the symbol set of its own number (line 543).
        var restored = session.WallSets[1]!;
        Assert.Equal(70, restored.SymbolShift);
        Assert.Equal(11, restored.SymbolSetId);
        Assert.Null(session.WallSets[0]);
    }

    [Fact]
    public void CampLifecycleRunsPreCheckAndInterruptedEntries()
    {
        var code = new byte[0x40];
        byte[] preCamp =
        [
            0x0E, 0, 7,
            0x00,
        ];
        byte[] interrupted =
        [
            0x0E, 0, 8,
            0x00,
        ];
        Array.Copy(preCamp, 0, code, 0x20, preCamp.Length);
        Array.Copy(interrupted, 0, code, 0x30, interrupted.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8020,
            0x8030,
            0x8000,
        ],
            code,
            0);
        var preCampPicture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[7, 0, 0, 0, 0, 0, 0, 0]]);
        var interruptedPicture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[8, 0, 0, 0, 0, 0, 0, 0]]);
        var loaded = new List<byte>();
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: id =>
            {
                loaded.Add(id);
                return id switch
                {
                    7 => preCampPicture,
                    8 => interruptedPicture,
                    _ => throw new KeyNotFoundException(),
                };
            });
        // eclmenu.pas:EclInit, line 283 sets $7EE1 to 255 when the area's
        // ECL loads, before any camp; without it eclvm.pas:EclPicture,
        // line 350 would take PICTURE as a portrait's body.
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);

        Assert.True(session.BeginCamp());
        Assert.True(session.CampEntryReady);
        Assert.Same(preCampPicture, session.ScenePicture);
        Assert.True(session.ConsumeCampEntry());
        Assert.True(session.RunCampInterrupted());
        Assert.Equal([7, 8], loaded);
        // eclvm.pas:EnterCamp, lines 1781-1782: once the camp-interrupted
        // script ends, DisplayMapView draws the 3D view over its picture
        // (mapview.pas:76-93).
        Assert.Null(session.ScenePicture);
        Assert.Null(session.ScenePictureId);
    }

    [Fact]
    public void CampEpilogueWaitsForTheInterruptedScriptsPrompt()
    {
        // eclvm.pas:EnterCamp, lines 1777-1784: the campInterrupted entry
        // shows a picture and asks for a number; the map view redraw and
        // recentlySaved := 0 come only after the script ends.
        var code = new byte[0x40];
        byte[] interrupted =
        [
            0x0E, 0, 8,
            0x0F, 0, 0, 2, 0, 0x4B,
            0x00,
        ];
        Array.Copy(interrupted, 0, code, 0x30, interrupted.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8000,
            0x8030,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: CreatePicture);
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);
        var cleared = 0;
        session.ClearRecentlySaved = () => cleared++;

        Assert.False(session.RunCampInterrupted());
        Assert.True(session.AwaitingEclInput);
        Assert.Equal((byte)8, session.ScenePictureId);
        Assert.Equal(0, cleared);

        session.TypeInteraction('1');
        Assert.True(session.SubmitInteraction(), session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Null(session.ScenePictureId);
        Assert.Equal(1, cleared);
    }

    [Fact]
    public void CampEpilogueRedrawsTheThreeDViewOverThePreCampPicture()
    {
        // eclvm.pas:EnterCamp, lines 1775 and 1781-1783: a picture the
        // preCampCheck entry shows stays through camp; after an
        // uninterrupted camp DisplayMapView draws the 3D view over it and
        // recentlySaved is cleared.
        var code = new byte[0x40];
        byte[] preCamp = [0x0E, 0, 7, 0x00];
        Array.Copy(preCamp, 0, code, 0x20, preCamp.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8020,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: CreatePicture);
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);
        var cleared = 0;
        session.ClearRecentlySaved = () => cleared++;

        Assert.True(session.BeginCamp());
        Assert.True(session.ConsumeCampEntry());
        Assert.Equal((byte)7, session.ScenePictureId);
        session.ReturnFromCamp(6);
        session.EndCamp();

        Assert.Null(session.ScenePicture);
        Assert.Null(session.ScenePictureId);
        Assert.Equal(1, cleared);
        Assert.False(session.OverlandCursorVisible);
    }

    [Fact]
    public void CampEpilogueKeepsTheViewUnderAnAreaView()
    {
        // eclvm.pas:EnterCamp, lines 1782 and 1784: with zone0^.areaView
        // set neither DisplayMapView nor DrawCursor runs; recentlySaved is
        // still cleared (line 1783).
        var code = new byte[0x40];
        byte[] preCamp = [0x0E, 0, 7, 0x00];
        Array.Copy(preCamp, 0, code, 0x20, preCamp.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8020,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: CreatePicture);
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);
        var cleared = 0;
        session.ClearRecentlySaved = () => cleared++;

        Assert.True(session.BeginCamp());
        Assert.True(session.ConsumeCampEntry());
        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x270 / 2, 1);
        session.EndCamp();

        Assert.Equal((byte)7, session.ScenePictureId);
        Assert.Equal(1, cleared);
    }

    [Fact]
    public void EncampThroughTheMenuReturnsToTheMenuWithoutVmRunOrMovement()
    {
        // eclvm.pas:GameLoop, lines 2107-2125: for cmd = 'E' the loop runs
        // PrimeCamp and EnterCamp (preCampCheck, then the camp menu) and
        // shows MapMainMenu again; vmRun (line 2128), ResolveMovement and
        // searchLocation (lines 2131-2141) do not run.
        var code = new byte[0x40];
        code[0] = 0x00;
        byte[] vmRun = [0x0E, 0, 9, 0x00];
        byte[] searchLocation = [0x0E, 0, 10, 0x00];
        Array.Copy(vmRun, 0, code, 0x10, vmRun.Length);
        Array.Copy(searchLocation, 0, code, 0x18, searchLocation.Length);
        var script = new EclScript(
        [
            0x8010,
            0x8018,
            0x8000,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[9, 0, 0, 0, 0, 0, 0, 0]]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: _ => picture);
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);
        var minutes = session.Clock[GameClockUnit.TenMinutes];
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();

        var result = session.MapMenu.HandleKey(MenuKey.Character('E'));
        Assert.Equal(MapMainMenuCommand.Encamp, result.Command);
        Assert.True(result.Ended);
        Assert.True(session.BeginCamp());
        Assert.True(session.ConsumeCampEntry());
        // camp.pas:CampMainMenu ends on its Exit option (7 of 7).
        session.ReturnFromCamp(6);
        session.BeginMapMenu();

        Assert.Null(session.ScenePicture);
        Assert.Equal(5, session.Map.X);
        Assert.Equal(5, session.Map.Y);
        Assert.Equal(MapFacing.North, session.Map.Facing);
        Assert.Equal(minutes, session.Clock[GameClockUnit.TenMinutes]);
        Assert.True(session.MapMenu.IsActive);
        Assert.False(session.MapMenu.InMovementMode);
        // User decision of 2026-12-27: the map menu comes back on its own
        // last word (Encamp), not the camp menu's highlight.
        Assert.Equal(4, session.MapMenu.Selection);
    }

    // searchLocation copies searchFlags (zone 1 $594, word $7ECA) to
    // $4B02, a zone 0 word the port gives no meaning, so a test sees the
    // flags the script ran with.
    private static readonly byte[] SaveSearchFlags =
        [0x09, 1, 0xCA, 0x7E, 2, 0x02, 0x4B];

    private static ExplorationSession CreateLookSession(
        byte[] searchLocation)
    {
        var code = new byte[0x40];
        code[0] = 0x00;
        byte[] vmRun = [0x0E, 0, 9, 0x00];
        Array.Copy(vmRun, 0, code, 0x10, vmRun.Length);
        Array.Copy(searchLocation, 0, code, 0x18, searchLocation.Length);
        var script = new EclScript(
        [
            0x8010,
            0x8018,
            0x8000,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[9, 0, 0, 0, 0, 0, 0, 0]]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script,
            pictureLoader: _ => picture);
        session.WorldMemory.WriteWord(
            KrynnZone1Registers.PictureLoading,
            255);
        session.WorldMemory.WriteWord(0x4B02, 0xFFFF);
        session.MapMenu.ResetMovementMode();
        return session;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LookRunsSearchLocationAsASearchAndRestoresTheSearchBit(
        bool searching)
    {
        // explore.pas:MapMainMenu, lines 362-368: searchFlags or 2, the
        // position line, ten minutes, and the menu ends. GameLoop, lines
        // 2113-2120: searchFlags := 1 for the searchLocation run, then
        // bit 0 as it was. No vmRun (its PICTURE) and no step.
        var session = CreateLookSession([.. SaveSearchFlags, 0x00]);
        if (searching)
        {
            session.Execute(ExplorationAction.ToggleSearch);
        }
        var hours = session.Clock[GameClockUnit.Hour];
        var minutes = session.Clock[GameClockUnit.TenMinutes] * 10 +
            session.Clock[GameClockUnit.Minute];
        session.BeginMapMenu();

        var result = session.MapMenu.HandleKey(MenuKey.Character('L'));
        Assert.Equal(MapMainMenuCommand.Look, result.Command);
        Assert.True(result.Ended);
        session.Look();

        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B02));
        Assert.Equal(
            searching ? 1 : 0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.SearchFlags));
        Assert.Equal(searching, session.Searching);
        Assert.Equal(
            minutes + 10,
            session.Clock[GameClockUnit.TenMinutes] * 10 +
                session.Clock[GameClockUnit.Minute]);
        // Line 364 prints before AdvanceTime (line 365); its suffix is
        // bit 0 only (charhlp.pas:1595).
        Assert.EndsWith(
            $"{hours:00}:{minutes:00}" + (searching ? " search" : string.Empty),
            session.PositionAndTime);
        Assert.Null(session.ScenePicture);
        Assert.Equal(5, session.Map.X);
        Assert.Equal(5, session.Map.Y);
        Assert.False(session.MapMenu.IsActive);
        session.BeginMapMenu();
        Assert.True(session.MapMenu.IsActive);
    }

    [Fact]
    public void LookRestoresTheFlagsOnlyAfterAPausedSearchScriptEnds()
    {
        // The searchLocation run asks for a number; searchFlags stays 1
        // until the script has ended (GameLoop, lines 2117-2120).
        var session = CreateLookSession(
            [0x0F, 0, 0, 2, 0, 0x4B, .. SaveSearchFlags, 0x00]);
        session.BeginMapMenu();
        session.MapMenu.HandleKey(MenuKey.Character('L'));

        session.Look();

        Assert.True(session.AwaitingEclInput);
        Assert.Equal(
            1,
            session.WorldMemory.ReadWord(KrynnZone1Registers.SearchFlags));
        session.TypeInteraction('1');
        Assert.True(session.SubmitInteraction());
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B02));

        session.BeginMapMenu();

        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.SearchFlags));
        Assert.False(session.Searching);
    }

    [Fact]
    public void ReturnFromCampPrintsThePositionLineAndClearsTheMessageWindow()
    {
        // camp.pas:1196-1197: PrintPositionAndTime in the map's interface
        // state, then ClearMessageWindow.
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.Execute(ExplorationAction.ToggleSearch);
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();
        session.MapMenu.HandleKey(MenuKey.Character('V'));

        session.ReturnFromCamp(null);

        Assert.EndsWith(" search", session.PositionAndTime);
        Assert.Equal(string.Empty, session.SceneText);
        // Null keeps the map's highlight.
        Assert.Equal(0, session.SharedHorizontalChoice);
    }

    [Fact]
    public void SearchPrintsThePositionLineWithTheNewSearchState()
    {
        // explore.pas:MapMainMenu, lines 358-361: searchFlags xor 1, then
        // PrintPositionAndTime (charhlp.pas:1594-1595 adds ' search').
        var session = CreateSession(CreateOpenMap(), 5, 5);
        session.MapMenu.ResetMovementMode();
        session.BeginMapMenu();

        var result = session.MapMenu.HandleKey(MenuKey.Character('S'));
        Assert.False(result.Ended);
        session.Execute(ExplorationAction.ToggleSearch);
        Assert.EndsWith(" search", session.PositionAndTime);

        session.Execute(ExplorationAction.ToggleSearch);
        Assert.False(session.PositionAndTime!.EndsWith(
            " search",
            StringComparison.Ordinal));
        Assert.True(session.MapMenu.IsActive);
    }

    [Fact]
    public void PreCampEclPromptResumesBeforeCampEntry()
    {
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x0F, 0, 0, 2, 0, 0x4B,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8020,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script);

        Assert.False(session.BeginCamp());
        Assert.True(session.AwaitingEclInput);
        Assert.False(session.CampEntryReady);

        session.TypeInteraction('1');
        Assert.True(session.SubmitInteraction());

        Assert.False(session.AwaitingEclInput);
        Assert.True(session.ConsumeCampEntry());
    }

    [Fact]
    public void EclCombatPausesAndResumesPreCampScene()
    {
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
        [
            0x8000,
            0x8000,
            0x8020,
            0x8000,
            0x8000,
        ],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            5,
            script);

        Assert.False(session.BeginCamp());
        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.Equal(1, session.Encounter.CreatureCount);

        Assert.True(session.SubmitCombat(
            CombatOutcome.PlayerVictory,
            sourceCombatResult: 0,
            monstersDefeated: 1,
            bankFlagRaised: true));

        Assert.Equal(0, session.Encounter.CreatureCount);
        Assert.True(session.ConsumeCampEntry());
    }

    [Fact]
    public void SharedWorldZonesPersistAcrossExplorationMemory()
    {
        var zone0 = new byte[
            KrynnWorldState.Zone0Length];
        zone0[0x40] = 0x34;
        zone0[0x41] = 0x12;
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1CC, 2),
            1);
        var world = new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            5,
            6,
            0,
            0,
            0,
            0,
            0,
            [-1, -1, -1],
            [0, 0, 0]);
        var session = CreateSession(
            CreateOpenMap(),
            5,
            6,
            worldState: world);

        Assert.Equal(
            0x1234,
            session.WorldMemory.ReadWord(0x4B20));

        session.WorldMemory.WriteWord(
            0x4B21,
            0x5678);
        session.SynchronizeWorldState();

        Assert.Equal(5, world.MapX);
        Assert.Equal(6, world.MapY);
        Assert.Equal(0x78, world.Zone0[0x42]);
        Assert.Equal(0x56, world.Zone0[0x43]);
    }

    [Fact]
    public void RestoredOverlandCursorDoesNotReplaceMapState()
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x186, 2),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x188, 2),
            3);
        var world = new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            0,
            0,
            0,
            3,
            2,
            [-1, -1, -1],
            [0, 0, 0]);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);

        session.ExecuteOverland(
            ExplorationInput.Down);
        session.SynchronizeWorldState();

        Assert.Equal(7, world.MapX);
        Assert.Equal(13, world.MapY);
        Assert.Equal(1, session.OverlandX);
        Assert.Equal(4, session.OverlandY);
        Assert.Equal(4, world.OverlandY);
    }

    [Fact]
    public void RestoredOverlandMovementRunsSearchEncounterEntry()
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x186, 2),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x188, 2),
            3);
        var world = new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            0,
            0,
            0,
            3,
            2,
            [-1, -1, -1],
            [0, 0, 0]);
        world.Facing = (byte)OverlandFacing.NorthEast;
        var code = new byte[0x40];
        byte[] encounter =
        [
            0x09,
            0x80, 1, 0x04,
            0x81, 0x00, 0x4B,
            0x12, 0x80, 1, 0x04,
            0x0C, 0, 9, 0, 9, 0, 9,
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        ];
        Array.Copy(encounter, 0, code, 0x20, encounter.Length);
        var script = new EclScript(
            [0x8000, 0x8020, 0x8000, 0x8000, 0x8000],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            worldState: world);

        session.ExecuteOverland(ExplorationInput.Right);

        Assert.Equal(2, session.OverlandX);
        Assert.Equal(3, session.OverlandY);
        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.Equal(1, session.Encounter.CreatureCount);
        Assert.Equal(2, session.Encounter.Distance);
        Assert.Equal(2, world.OverlandX);
        Assert.Equal("A", session.WorldMemory.ReadString(0x4B00));
        Assert.Equal("A", session.SceneText);
        Assert.Equal(OverlandFacing.East, session.OverlandFacing);
        Assert.Equal(
            (byte)OverlandFacing.East,
            world.Facing);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(111, true)]
    [InlineData(112, false)]
    [InlineData(120, false)]
    [InlineData(121, true)]
    [InlineData(122, false)]
    [InlineData(255, true)]
    public void OverlandCursorShowsOnlyOverTheMapOrSmallPictures(
        byte pictureId,
        bool cursorVisible)
    {
        // eclvm.pas:EclPicture, lines 353-358: a big picture (112 and
        // above) covers the map; only 121, the overland map, redraws the
        // party cursor. 255 is the map redraw, not a picture.
        var code = new byte[0x40];
        byte[] instructions = [0x0E, 0, pictureId, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            pictureLoader: CreatePicture,
            worldState: CreateOverlandWorld());

        Assert.True(session.InitializeScene(), session.Status);

        Assert.True(session.IsOverland);
        Assert.Equal(cursorVisible, session.OverlandCursorVisible);
    }

    [Fact]
    public void ScriptDelayShowsTheMonsterBeforeItApproaches()
    {
        // eclvm.pas:EclDelay, lines 1470-1475: the sprite drawn by SETUP
        // MONSTER is on screen for the message delay before APPROACH.
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x0C, 0, 9, 0, 1, 0, 9,
            0x3A,
            0x0D,
            0x3A,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            pictureLoader: CreatePicture);

        session.InitializeScene();

        Assert.Equal(EclEventKind.Delay, session.InteractionKind);
        Assert.Equal(1, session.Encounter.Distance);

        session.SubmitAutomaticInteraction();

        Assert.Equal(EclEventKind.Delay, session.InteractionKind);
        Assert.Equal(0, session.Encounter.Distance);
    }

    [Fact]
    public void AdjacentMonsterHoldsItsSpriteBeforeTheCloseUp()
    {
        // eclmenu.pas:DisplayMonster: at distance 0 the sprite frame is
        // drawn and then the close-up over it.
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x0C, 0, 9, 0, 0, 0, 9,
            0x3A,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var frame = new DaxSpriteFrame(8, 1, 0, 0, null!);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            pictureLoader: CreatePicture,
            spriteLoader: _ => new([frame, frame, frame]));

        session.InitializeScene();

        Assert.True(session.CloseUpHeld);
        Assert.NotNull(session.MonsterSpriteFrame);

        session.RevealCloseUp();

        Assert.False(session.CloseUpHeld);
    }

    [Fact]
    public void OverlandFightRestoresTheMapPictureAndCursor()
    {
        // eclvm.pas:EclCombat, lines 982-987 and 1000-1005: after a fight
        // on the overland, picture 121 is loaded and redrawn with the
        // party cursor.
        var code = new byte[0x40];
        byte[] encounter =
        [
            0x0E, 0, 130,
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        ];
        Array.Copy(encounter, 0, code, 0x20, encounter.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            pictureLoader: CreatePicture,
            worldState: CreateOverlandWorld());

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.Equal((byte)130, session.ScenePictureId);
        Assert.False(session.OverlandCursorVisible);

        Assert.True(session.SubmitCombat(
            CombatOutcome.PlayerVictory,
            sourceCombatResult: 0,
            monstersDefeated: 1,
            bankFlagRaised: false), session.Status);

        Assert.Equal((byte)121, session.ScenePictureId);
        Assert.NotNull(session.ScenePicture);
        Assert.False(session.ViewFrameVisible);
        Assert.True(session.OverlandCursorVisible);
    }

    [Fact]
    public void CampEpilogueDrawsTheOverlandCursorOverABigPicture()
    {
        // eclvm.pas:EnterCamp, lines 1781-1784 on the overland: the big
        // picture is drawn again under the row divider
        // (portrait.pas:DisplayBigPic) and MapCurs.DrawCursor draws the
        // party cursor over it, even over a picture that is not the map.
        // The next big picture covers it (eclvm.pas:EclPicture, lines
        // 353-357).
        var code = new byte[0x40];
        byte[] initial = [0x0E, 0, 130, 0x00];
        byte[] preCamp = [0x0E, 0, 131, 0x00];
        Array.Copy(initial, 0, code, 0x10, initial.Length);
        Array.Copy(preCamp, 0, code, 0x20, preCamp.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8020, 0x8000, 0x8010],
            code,
            0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            script,
            pictureLoader: CreatePicture,
            worldState: CreateOverlandWorld());

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Equal((byte)130, session.ScenePictureId);
        Assert.False(session.OverlandCursorVisible);

        session.EndCamp();

        Assert.True(session.IsOverland);
        Assert.Equal((byte)130, session.ScenePictureId);
        Assert.False(session.ViewFrameVisible);
        Assert.True(session.OverlandCursorVisible);

        Assert.True(session.BeginCamp());
        Assert.Equal((byte)131, session.ScenePictureId);
        Assert.False(session.OverlandCursorVisible);
    }

    private static DaxPicture CreatePicture(byte _) =>
        new(1, 1, 0, 0, [[0, 0, 0, 0, 0, 0, 0, 0]]);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void OverlandMapMenuNeedsWildOn(ushort wildOn, bool shown)
    {
        // explore.pas, line 420: zone0^.wildOn ($3EE). Line 324 clears
        // moveLocked either way.
        var world = CreateOverlandWorld();
        BinaryPrimitives.WriteUInt16LittleEndian(
            world.Zone0Storage.Span.Slice(0x3EE, sizeof(ushort)),
            wildOn);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);
        session.WorldMemory.WriteWord(KrynnZone1Registers.MoveLocked, 255);
        session.MapMenu.ResetMovementMode();

        var immediate = session.BeginMapMenu();

        Assert.True(session.IsOverland);
        Assert.Equal(shown, session.MapMenu.IsActive);
        Assert.Equal(0, session.WorldMemory.ReadWord(KrynnZone1Registers.MoveLocked));
        if (shown)
        {
            Assert.Null(immediate);
            Assert.Equal(
                "Move Encamp",
                session.MapMenu.MenuText);
        }
        else
        {
            Assert.Equal(MapMainMenuCommand.OverlandStep, immediate?.Command);
            Assert.True(immediate?.Ended);
            Assert.Null(immediate?.Facing);
        }
    }

    // eclmenu.pas:WriteGbvm, lines 655-662: a script write of VIEW_3D 1
    // on the overland (ECL1 #16 before NEWECL into a 3D area) switches to
    // the 3D view and records the overland as previousLocationType.
    [Fact]
    public void AView3DWriteOnTheOverlandSwitchesTo3D()
    {
        var world = CreateViewWorld(view3D: 0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);
        Assert.True(session.IsOverland);
        // $C04D 1 faces the party east; the facing is shared by both
        // views (mapState.facing, explore.pas:296-297).
        session.WorldMemory.WriteWord(0xC04D, 1);

        session.WorldMemory.WriteWord(GbvmMemory.View3DAddress, 1);

        Assert.False(session.IsOverland);
        Assert.Equal(InterfaceState.View3D, session.InterfaceState);
        Assert.Equal(InterfaceState.Overland, session.PreviousLocationType);
        Assert.Equal(MapFacing.East, session.Map.Facing);
        Assert.Equal((byte)InterfaceState.View3D, world.InterfaceState);
        Assert.Equal(
            (byte)InterfaceState.Overland,
            world.PreviousLocationType);
    }

    // eclmenu.pas:655-662 with ECL1 #16's initial entry ($801A, $803E,
    // $8044): VIEW_3D 0, then the cursor written to partyX/partyY
    // ($4BC3/$4BC4), which the overland draws from (mapcurs.pas:29-41).
    [Fact]
    public void AView3DWriteOfZeroIn3DSwitchesToTheOverlandAtPartyXY()
    {
        var world = CreateViewWorld(view3D: 1);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);
        Assert.False(session.IsOverland);

        session.WorldMemory.WriteWord(GbvmMemory.View3DAddress, 0);
        session.WorldMemory.WriteWord(0x4BC3, 1);
        session.WorldMemory.WriteWord(0x4BC4, 3);

        Assert.True(session.IsOverland);
        Assert.Equal(InterfaceState.Overland, session.InterfaceState);
        Assert.Equal(InterfaceState.View3D, session.PreviousLocationType);
        Assert.Equal(1, session.OverlandX);
        Assert.Equal(3, session.OverlandY);
        Assert.Equal(OverlandFacing.North, session.OverlandFacing);
        Assert.Equal((byte)InterfaceState.Overland, world.InterfaceState);
        // explore.pas:420: the overland map menu is shown with wildOn set.
        session.WorldMemory.WriteWord(0x4CF7, 1);
        Assert.Null(session.BeginMapMenu());
        Assert.True(session.MapMenu.IsOverland);
    }

    // eclmenu.pas:656: writing the value the word already holds changes
    // neither interfaceState nor previousLocationType.
    [Fact]
    public void WritingTheSameView3DValueKeepsTheInterface()
    {
        var world = CreateViewWorld(view3D: 0);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);

        session.WorldMemory.WriteWord(GbvmMemory.View3DAddress, 0);

        Assert.True(session.IsOverland);
        Assert.Equal(InterfaceState.MainMenu, session.PreviousLocationType);
        Assert.Equal((byte)InterfaceState.MainMenu, world.PreviousLocationType);
    }

    // explore.pas:294-302: an overland step after the switch moves the
    // zone-0 cursor words the scripts read.
    [Fact]
    public void AnOverlandStepAfterTheSwitchMovesPartyXY()
    {
        var world = CreateViewWorld(view3D: 1);
        var session = CreateSession(
            CreateOpenMap(),
            7,
            13,
            worldState: world);
        session.WorldMemory.WriteWord(GbvmMemory.View3DAddress, 0);
        session.WorldMemory.WriteWord(0x4BC3, 4);
        session.WorldMemory.WriteWord(0x4BC4, 5);

        session.ExecuteOverland(ExplorationInput.Right);

        Assert.Equal(5, session.WorldMemory.ReadWord(0x4BC3));
        Assert.Equal(5, session.WorldMemory.ReadWord(0x4BC4));
        Assert.Equal(5, world.OverlandX);
    }

    private static KrynnWorldState CreateViewWorld(ushort view3D)
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1CC, 2),
            view3D);
        return new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            0,
            0,
            0,
            (byte)InterfaceState.MainMenu,
            view3D == 0
                ? (byte)InterfaceState.Overland
                : (byte)InterfaceState.View3D,
            [-1, -1, -1],
            [0, 0, 0]);
    }

    private static KrynnWorldState CreateOverlandWorld()
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x186, 2),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x188, 2),
            3);
        return new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            0,
            0,
            0,
            3,
            2,
            [-1, -1, -1],
            [0, 0, 0]);
    }

    private static ExplorationSession CreateSession(
        GeoMap map,
        int x,
        int y,
        EclScript? sceneScript = null,
        Func<byte, EclScript>? scriptLoader = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        Func<byte, WallSetDefinition>? wallSetLoader = null,
        Action<ushort>? soundCommand = null,
        KrynnWorldState? worldState = null,
        Func<byte, DaxSpriteAnimation>? spriteLoader = null,
        Func<byte, GeoMap>? mapLoader = null) =>
        new(
            new Party([new Character(
                new(
                    new(1),
                    "Explorer",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())]),
            new GameClock(),
            map,
            x,
            y,
            MapFacing.North,
            new FixedRandom(),
            sceneScript,
            scriptLoader: scriptLoader,
            pictureLoader: pictureLoader,
            wallSetLoader: wallSetLoader,
            soundCommand: soundCommand,
            worldState: worldState,
            spriteLoader: spriteLoader,
            mapLoader: mapLoader);

    private static GeoMap CreateOpenMap() =>
        new(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);

    private static void WriteNewScriptEntry(
        byte[] code,
        int offset,
        byte value,
        bool pause)
    {
        byte[] instructions =
        [
            0x09, 0, value, 2, 0, 0x4B,
            0x0F, 0, 0, 2, 1, 0x4B,
            0x00,
        ];
        Array.Copy(
            instructions, 0, code, offset,
            pause
                ? instructions.Length
                : 7);
        if (!pause)
        {
            code[offset + 6] = 0;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
