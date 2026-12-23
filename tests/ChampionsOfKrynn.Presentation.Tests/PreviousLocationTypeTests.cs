using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.Status;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// GDVars.previousLocationType and its readers: eclvm.pas:EclPicture
/// (line 367), EclLoadFiles (lines 536-544) and NewEclDone (lines
/// 2034-2036 and 2049).
/// </summary>
public sealed class PreviousLocationTypeTests
{
    private const InterfaceState MainMenu = InterfaceState.MainMenu;
    private const InterfaceState Camping = InterfaceState.Camping;
    private const InterfaceState Overland = InterfaceState.Overland;
    private const InterfaceState View3D = InterfaceState.View3D;

    // eclvm.pas:367.
    [Theory]
    [InlineData(View3D, View3D, true)]
    [InlineData(View3D, Overland, false)]
    [InlineData(Overland, Overland, true)]
    [InlineData(Overland, View3D, true)]
    [InlineData(MainMenu, Overland, true)]
    public void PictureRedrawsUnlessTheThreeDViewWasLeft(
        InterfaceState previous,
        InterfaceState current,
        bool redraws) =>
        Assert.Equal(
            redraws,
            InterfaceTransitionRules.PictureMayRedrawView(previous, current));

    // eclvm.pas:2034-2036: staying in the 3D view redraws without loaded
    // files; anything else needs them, and leaving the 3D view never does.
    [Theory]
    [InlineData(View3D, View3D, false, true)]
    [InlineData(View3D, View3D, true, true)]
    [InlineData(View3D, Overland, true, false)]
    [InlineData(Overland, View3D, false, false)]
    [InlineData(Overland, View3D, true, true)]
    [InlineData(Overland, Overland, true, true)]
    [InlineData(MainMenu, View3D, false, false)]
    [InlineData(MainMenu, View3D, true, true)]
    public void NewEclDoneRedrawsTheViewOnTheSourceCondition(
        InterfaceState previous,
        InterfaceState current,
        bool filesLoaded,
        bool redraws) =>
        Assert.Equal(
            redraws,
            InterfaceTransitionRules.NewEclDoneRedrawsView(
                previous,
                current,
                filesLoaded));

    // eclvm.pas:536-544.
    [Theory]
    [InlineData(true, true, Overland, View3D, true, LoadFilesOutcome.DrawsInterface)]
    [InlineData(true, true, Overland, View3D, false, LoadFilesOutcome.ClearsEnteringLoop)]
    [InlineData(true, true, Overland, Overland, true, LoadFilesOutcome.ClearsEnteringLoop)]
    [InlineData(true, true, View3D, View3D, true, LoadFilesOutcome.None)]
    [InlineData(true, true, Camping, View3D, true, LoadFilesOutcome.None)]
    [InlineData(false, true, Overland, View3D, true, LoadFilesOutcome.None)]
    [InlineData(true, false, Overland, View3D, true, LoadFilesOutcome.None)]
    public void LoadFilesNeedsBothFilesAndTheOverlandBefore(
        bool piecesLoaded,
        bool mapLoaded,
        InterfaceState previous,
        InterfaceState current,
        bool enteringLoop,
        LoadFilesOutcome outcome) =>
        Assert.Equal(
            outcome,
            InterfaceTransitionRules.AfterLoadFiles(
                piecesLoaded,
                mapLoaded,
                previous,
                current,
                enteringLoop));

    [Fact]
    public void LoadingTheAreaAfterTheOverlandDrawsTheInterface()
    {
        // eclvm.pas:EclLoadFiles, lines 536-543: a loaded 3D game whose
        // interface before was the overland (enteringLoop 1, GameLoop line
        // 2064) loads its map and walls: the view frame and the position
        // line are drawn during the initial entry.
        var world = World(view3D: true, previous: Overland);
        var session = CreateSession(world, LoadAreaScript());

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
        Assert.True(session.ViewFrameVisible);
    }

    [Fact]
    public void LoadingTheAreaAfterTheThreeDViewDrawsNothing()
    {
        // Line 537: previousLocationType must be OVERLAND.
        var world = World(view3D: true, previous: View3D);
        var session = CreateSession(world, LoadAreaScript());

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Null(session.PositionAndTime);
    }

    [Fact]
    public void LoadingOnlyTheMapDrawsNothing()
    {
        // Line 536: piecesLoaded and mapLoaded are both needed.
        var code = new byte[0x40];
        byte[] instructions = [0x21, 0, 127, 0, 127, 0, 127, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var world = World(view3D: true, previous: Overland);
        var session = CreateSession(world, InitialEntryScript(code));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Null(session.PositionAndTime);
    }

    [Theory]
    [InlineData(Overland, false)]
    [InlineData(View3D, true)]
    public void PictureNoneKeepsThePictureAfterLeavingTheThreeDView(
        InterfaceState previous,
        bool kept)
    {
        // eclvm.pas:EclPicture, line 367: on the overland, picture 255
        // redraws (clearing the picture) unless the interface before was
        // VIEW_3D.
        var code = new byte[0x40];
        byte[] instructions = [0x0E, 0, 1, 0x0E, 0, 255, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var world = World(view3D: false, previous: previous);
        var session = CreateSession(world, InitialEntryScript(code));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(kept, session.ScenePicture is not null);
    }

    [Fact]
    public void NewEclDoneRemembersTheInterface()
    {
        // eclvm.pas:NewEclDone, line 2049.
        var code = new byte[0x40];
        byte[] instructions = [0x20, 0, 2, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var world = World(view3D: true, previous: Overland);
        var session = CreateSession(world, InitialEntryScript(code));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(View3D, session.PreviousLocationType);
        Assert.Equal((byte)View3D, world.PreviousLocationType);
    }

    [Fact]
    public void WithoutANewEclThePreviousInterfaceStays()
    {
        // Line 2049 runs only in NewEclDone.
        var world = World(view3D: true, previous: Overland);
        var session = CreateSession(world, InitialEntryScript(new byte[0x40]));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(Overland, session.PreviousLocationType);
    }

    [Fact]
    public void ASwitchThenANewEclEndsWithTheNewInterface()
    {
        // ECL1 #16 ($80C0-$80C7): VIEW_3D 1 (eclmenu.pas:657 records
        // OVERLAND), then NEWECL; NewEclDone's line 2049 then records
        // VIEW_3D.
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x09, 0, 1, 1, 0xE6, 0x4B,
            0x20, 0, 2,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var world = World(view3D: false, previous: MainMenu);
        var session = CreateSession(world, InitialEntryScript(code));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.IsOverland);
        Assert.Equal(View3D, session.PreviousLocationType);
    }

    [Fact]
    public void TheSessionStartsFromTheWorldsPreviousInterface()
    {
        // gameinit.pas:191 (MAIN_MENU) for a new world; a world keeps the
        // value across a return to the main menu.
        var fresh = CreateSession(new KrynnWorldState(), null);
        var kept = CreateSession(World(view3D: true, previous: Camping), null);

        Assert.Equal(MainMenu, fresh.PreviousLocationType);
        Assert.Equal(Camping, kept.PreviousLocationType);
    }

    // LOAD FILES 127 (no map, mapLoaded), LOAD PIECES 127 (piecesLoaded),
    // EXIT.
    private static EclScript LoadAreaScript()
    {
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x21, 0, 127, 0, 127, 0, 127,
            0x37, 0, 127, 0, 255, 0, 255,
            0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        return InitialEntryScript(code);
    }

    // The initial entry at $8020; every other entry EXITs at $8000.
    private static EclScript InitialEntryScript(byte[] code) =>
        new([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);

    private static KrynnWorldState World(
        bool view3D,
        InterfaceState previous)
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1CC, 2),
            view3D ? (ushort)1 : (ushort)0);
        // zone0^.prevEcl: a previous script, so enteringLoop is 1
        // (eclvm.pas:2064-2068).
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x1E4, 2), 5);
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
            (byte)previous,
            (byte)(view3D ? View3D : Overland),
            [-1, -1, -1],
            [0, 0, 0]);
    }

    private static ExplorationSession CreateSession(
        KrynnWorldState world,
        EclScript? script) =>
        new(
            new Party([new Character(
                new(new(1), "Explorer", Race.Human, CharacterClass.Fighter, 0, 0),
                new(),
                new())]),
            new GameClock(),
            new GeoMap(new byte[256], new byte[256], new byte[256], new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            script,
            pictureLoader: _ => new(1, 1, 0, 0, [[0, 0, 0, 0, 0, 0, 0, 0]]),
            scriptLoader: _ => InitialEntryScript(new byte[0x40]),
            wallSetLoader: id => new WallSetDefinition(
                id,
                id,
                [new byte[DaxWallSetCodec.BlockLength]]),
            worldState: world);

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
