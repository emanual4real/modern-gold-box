using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// eclvm.pas:GameLoop, lines 2126-2142: what follows a step that ended
/// explore.pas:MapMainMenu.
/// </summary>
public sealed class ExplorationGameLoopStepTests
{
    private const ushort First = 0x4B00;
    private const ushort Second = 0x4B01;
    private const ushort Step = 10;

    [Fact]
    public void AForwardStepRunsVmRunStepsAndRunsSearchLocationOnAnEmptyCell()
    {
        // Line 2127 vmRun; lines 2130-2131 prevX/prevY; 2132
        // ResolveMovement (explore.pas:MovePartyForward3D plays the step
        // sound, line 266); 2136-2137 the sound again as the position
        // changed; 2140 searchLocation on every step, event or not.
        var sounds = new List<ushort>();
        var session = CreateSession(
            vmRun: Save(1, First),
            searchLocation: Save(2, Second),
            sounds: sounds);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        Assert.Equal(1, session.WorldMemory.ReadWord(First));
        Assert.Equal(2, session.WorldMemory.ReadWord(Second));
        Assert.Equal((5, 5), PreviousPosition(session));
        Assert.Equal([Step, Step], sounds);
        Assert.False(session.GameLoopStepPending);
    }

    [Fact]
    public void AStepMarksTheEnteredCellExplored()
    {
        // User decision 2026-12-21: the area map shows entered cells.
        var session = CreateSession(
            vmRun: Save(1, First),
            searchLocation: Save(2, Second),
            sounds: []);

        Assert.False(session.IsExplored(5, 4));

        session.Execute(ExplorationAction.MoveForward);

        Assert.True(session.IsExplored(5, 4));
        Assert.False(session.IsExplored(5, 3));
    }

    [Fact]
    public void AVmRunPauseHoldsTheStepUntilItsScriptEnds()
    {
        // CallEclScript (line 2127) returns only when vmRun has ended;
        // ResolveMovement and searchLocation (lines 2132-2140) follow.
        var session = CreateSession(
            vmRun: [.. InputNumber(Second), 0x00],
            searchLocation: Save(2, First));

        session.Execute(ExplorationAction.MoveForward);

        Assert.True(session.AwaitingEclInput);
        Assert.False(session.GameLoopStepPending);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.Equal(0, session.WorldMemory.ReadWord(First));

        session.TypeInteraction('7');
        Assert.True(session.SubmitInteraction(), session.Status);

        Assert.True(session.GameLoopStepPending);
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));

        session.ContinueGameLoopStep();

        Assert.False(session.GameLoopStepPending);
        Assert.Equal(7, session.WorldMemory.ReadWord(Second));
        Assert.Equal((5, 4), (session.Map.X, session.Map.Y));
        Assert.Equal(2, session.WorldMemory.ReadWord(First));
    }

    [Fact]
    public void VmRunSeesLeaveMapBeforeThePartyWraps()
    {
        // explore.pas:MoveForward (lines 229-259, from MapMainMenu line
        // 384) sets zone1^.leaveMap; vmRun (eclvm.pas:2127) runs before
        // MovePartyForward3D wraps the position (explore.pas:270-273).
        var session = CreateSession(
            vmRun: [.. InputNumber(Second), 0x00],
            searchLocation: [0x00],
            y: 0);

        session.Execute(ExplorationAction.MoveForward);

        Assert.True(session.AwaitingEclInput);
        Assert.Equal(1, session.WorldMemory.ReadWord(KrynnZone1Registers.LeaveMap));
        Assert.Equal((5, 0), (session.Map.X, session.Map.Y));

        session.TypeInteraction('1');
        Assert.True(session.SubmitInteraction(), session.Status);
        session.ContinueGameLoopStep();

        Assert.Equal((5, 15), (session.Map.X, session.Map.Y));
    }

    [Fact]
    public void ANewEclInTheStepsVmRunSkipsTheStep()
    {
        // Lines 2128-2129: with newEclFlag set NewEclDone runs instead of
        // ResolveMovement and the old script's searchLocation.
        var sounds = new List<ushort>();
        var newCode = new byte[0x10];
        Save(3, Second).CopyTo(newCode, 0);
        var newScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            newCode,
            0);
        var session = CreateSession(
            vmRun: [0x20, 0, 12, 0x00],
            searchLocation: Save(2, First),
            sounds: sounds,
            scriptLoader: id =>
            {
                Assert.Equal(12, id);
                return newScript;
            });

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(3, session.WorldMemory.ReadWord(Second));
        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.Equal(0, session.WorldMemory.ReadWord(First));
        Assert.Empty(sounds);
        Assert.False(session.GameLoopStepPending);
    }

    [Fact]
    public void ANewScriptDoesNotSeeTheLeaveMapThatLoadedIt()
    {
        // eclvm.pas:NewEclDone, line 2028: leaveMap is cleared before the
        // new block's scripts, or Throtl's two stair scripts (33 and 34)
        // load each other forever.
        var newCode = new byte[0x10];
        var newScript = new EclScript(
            Enumerable.Repeat((ushort)0x8000, 5).ToArray(),
            newCode,
            0);
        var session = CreateSession(
            vmRun: [0x20, 0, 12, 0x00],
            searchLocation: [0x00],
            scriptLoader: _ => newScript,
            y: 0);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(0, session.WorldMemory.ReadWord(KrynnZone1Registers.LeaveMap));
    }

    [Fact]
    public void AStepWithMoveLockedStillRunsSearchLocation()
    {
        // explore.pas:ResolveMovement, lines 481 and 536-537: moveLocked
        // 255 skips the step and the print and clears moveLocked; GameLoop
        // still runs searchLocation (line 2140). No sound: the position
        // did not change.
        var sounds = new List<ushort>();
        var session = CreateSession(
            vmRun: Save(255, KrynnZone1Registers.MoveLocked),
            searchLocation: Save(2, First),
            sounds: sounds);

        session.Execute(ExplorationAction.MoveForward);
        var printed = session.PositionAndTime;

        Assert.Equal((5, 5), (session.Map.X, session.Map.Y));
        Assert.Equal(0, session.WorldMemory.ReadWord(KrynnZone1Registers.MoveLocked));
        Assert.Equal(2, session.WorldMemory.ReadWord(First));
        Assert.Empty(sounds);
        // Only the menu's print (explore.pas, line 385) happened.
        Assert.Equal("5,5 N 00:00", printed);
    }

    [Fact]
    public void AnOverlandStepTurnsMovesAndRunsBothEntries()
    {
        // explore.pas, lines 446-455 set the facing in the menu; vmRun;
        // ResolveMovement's MovePartyWilderness (lines 284-307) moves one
        // cell and twelve hours and stores the cell it left in
        // prevX/prevY; searchLocation.
        var session = CreateSession(
            vmRun: Save(1, First),
            searchLocation: Save(2, Second),
            world: OverlandWorld(1, 3));

        session.ExecuteOverland(ExplorationInput.Right);

        Assert.Equal(OverlandFacing.East, session.OverlandFacing);
        Assert.Equal((2, 3), (session.OverlandX, session.OverlandY));
        Assert.Equal(12, session.Clock[GameClockUnit.Hour]);
        Assert.Equal((1, 3), PreviousPosition(session));
        Assert.Equal(1, session.WorldMemory.ReadWord(First));
        Assert.Equal(2, session.WorldMemory.ReadWord(Second));
    }

    [Fact]
    public void AnOverlandVmRunPauseStillStepsOnceAnswered()
    {
        // The step follows vmRun however long it took (lines 2127-2140).
        var session = CreateSession(
            vmRun: [.. InputNumber(Second), 0x00],
            searchLocation: Save(2, First),
            world: OverlandWorld(1, 3));

        session.ExecuteOverland(ExplorationInput.Right);
        Assert.True(session.AwaitingEclInput);
        session.TypeInteraction('7');
        Assert.True(session.SubmitInteraction(), session.Status);
        session.ContinueGameLoopStep();

        Assert.Equal((2, 3), (session.OverlandX, session.OverlandY));
        Assert.Equal(2, session.WorldMemory.ReadWord(First));
    }

    [Theory]
    [InlineData(5, 5, 1)]
    [InlineData(1, 3, 0)]
    public void TheOverlandStepSoundComparesTheThreeDPositionWithTheCellLeft(
        int mapX,
        int mapY,
        int expectedSounds)
    {
        // SOURCE DEFECT kept (eclvm.pas:2130-2137, explore.pas:294-295):
        // MovePartyWilderness overwrites prevX/prevY with the overland
        // cell it left, so the sound plays when the 3D mapState differs
        // from that cell, not when the party moved.
        var sounds = new List<ushort>();
        var session = CreateSession(
            vmRun: [0x00],
            searchLocation: [0x00],
            sounds: sounds,
            world: OverlandWorld(1, 3),
            x: mapX,
            y: mapY);

        session.ExecuteOverland(ExplorationInput.Right);

        Assert.Equal((2, 3), (session.OverlandX, session.OverlandY));
        Assert.Equal(expectedSounds, sounds.Count);
    }

    [Fact]
    public void AnOverlandStepWithMoveLockedStaysLockedAndDoesNotMove()
    {
        // explore.pas:ResolveMovement, lines 527-530: no else for the
        // overland, so moveLocked stays 255 (the menu clears it, line
        // 324); prevX/prevY keep mapState, so no sound.
        var sounds = new List<ushort>();
        var session = CreateSession(
            vmRun: Save(255, KrynnZone1Registers.MoveLocked),
            searchLocation: Save(2, First),
            sounds: sounds,
            world: OverlandWorld(1, 3));

        session.ExecuteOverland(ExplorationInput.Right);

        Assert.Equal((1, 3), (session.OverlandX, session.OverlandY));
        Assert.Equal(255, session.WorldMemory.ReadWord(KrynnZone1Registers.MoveLocked));
        Assert.Equal(2, session.WorldMemory.ReadWord(First));
        Assert.Empty(sounds);
    }

    // SAVE (eclvm.pas:EclSave): an immediate value into a GBVM word.
    private static byte[] Save(byte value, ushort address) =>
        [0x09, 0, value, 2, (byte)address, (byte)(address >> 8), 0x00];

    // INPUT NUMBER (eclvm.pas:EclInputNumber) into a GBVM word.
    private static byte[] InputNumber(ushort address) =>
        [0x0F, 0, 0, 2, (byte)address, (byte)(address >> 8)];

    private static (int X, int Y) PreviousPosition(ExplorationSession session) =>
        (session.WorldMemory.ReadWord(GbvmMemory.Zone0Base + 0x1E0 / 2),
         session.WorldMemory.ReadWord(GbvmMemory.Zone0Base + 0x1E2 / 2));

    private static KrynnWorldState OverlandWorld(int x, int y)
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x186, 2), (ushort)x);
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x188, 2), (ushort)y);
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x3EE, 2), 1);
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
            3,
            [-1, -1, -1],
            [0, 0, 0]);
    }

    private static ExplorationSession CreateSession(
        byte[] vmRun,
        byte[] searchLocation,
        List<ushort>? sounds = null,
        Func<byte, EclScript>? scriptLoader = null,
        KrynnWorldState? world = null,
        int x = 5,
        int y = 5)
    {
        var code = new byte[0x60];
        vmRun.CopyTo(code, 0x10);
        searchLocation.CopyTo(code, 0x30);
        // vmRun, searchLocation, preCampCheck, campInterrupted, initial.
        var script = new EclScript(
            [0x8010, 0x8030, 0x8000, 0x8000, 0x8000],
            code,
            0);
        var session = new ExplorationSession(
            new Party([new Character(
                new(new(1), "Explorer", Race.Human, CharacterClass.Fighter, 0, 0),
                new(),
                new())]),
            new GameClock(),
            new GeoMap(new byte[256], new byte[256], new byte[256], new byte[256]),
            x,
            y,
            MapFacing.North,
            new FixedRandom(),
            script,
            scriptLoader: scriptLoader,
            soundCommand: sounds is null ? null : sounds.Add,
            worldState: world ?? new KrynnWorldState());
        Assert.True(session.InitializeScene(), session.Status);
        return session;
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
