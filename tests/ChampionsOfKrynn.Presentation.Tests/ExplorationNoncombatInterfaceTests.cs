using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.Status;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// charhlp.pas:DisplayNoncombatInterface (lines 1521-1560) as the map
/// screen runs it.
/// </summary>
public sealed class ExplorationNoncombatInterfaceTests
{
    [Fact]
    public void ALoadedThreeDGameRedrawsTheInterfaceBeforeTheFirstMenu()
    {
        // eclvm.pas:GameLoop, lines 2064 (enteringLoop := 1 with a previous
        // script), 2093-2096 (loadedSave, not OVERLAND, enteringLoop = 1:
        // DisplayNoncombatInterface), then MapMainMenu (line 2103). The
        // VIEW_3D branch prints the position line (charhlp.pas:1548).
        var session = CreateSession(
            RestoredWorld(view3d: true, previousEcl: 5),
            ExitScript());

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Null(session.PositionAndTime);

        session.BeginMapMenu();

        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
    }

    [Fact]
    public void ANewGameOrANonLoadedStartDoesNotRedraw()
    {
        // Lines 2065-2068: no previous script clears enteringLoop; line
        // 2094 needs loadedSave.
        var newGame = CreateSession(
            RestoredWorld(view3d: true, previousEcl: 0),
            ExitScript());
        var notLoaded = CreateSession(new KrynnWorldState(), ExitScript());

        Assert.True(newGame.InitializeScene(), newGame.Status);
        Assert.True(notLoaded.InitializeScene(), notLoaded.Status);
        newGame.BeginMapMenu();
        notLoaded.BeginMapMenu();

        Assert.Null(newGame.PositionAndTime);
        Assert.Null(notLoaded.PositionAndTime);
    }

    [Fact]
    public void CombatInTheThreeDViewRedrawsThePositionLine()
    {
        // eclvm.pas:EclCombat, lines 996-1004: back in VIEW_3D,
        // DisplayNoncombatInterface prints the position line.
        var session = CreateSession(new KrynnWorldState(), CombatScript());

        Assert.True(session.InitializeScene(), session.Status);
        Assert.Null(session.PositionAndTime);
        Assert.True(session.SubmitCombat(
            CombatOutcome.Continuing,
            0x80,
            1,
            bankFlagRaised: false), session.Status);

        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
    }

    [Fact]
    public void AnInterruptedCampRedrawsThePositionLine()
    {
        // eclvm.pas:EnterCamp, lines 1777-1778: DisplayNoncombatInterface
        // before the campInterrupted entry.
        var session = CreateSession(new KrynnWorldState(), null);

        Assert.True(session.RunCampInterrupted());

        Assert.Equal("5,5 N 00:00", session.PositionAndTime);
    }

    [Fact]
    public void TheThreeDScreenShowsTheViewUnlessAnAreaViewIsUp()
    {
        // charhlp.pas:1544-1551; zone0^.areaView is $270.
        var session = CreateSession(new KrynnWorldState(), null);

        Assert.False(session.AreaView);
        Assert.Equal(NoncombatBackdrop.MapView, session.NoncombatLayout.Backdrop);
        Assert.True(session.NoncombatLayout.Party);
        Assert.True(session.NoncombatLayout.PositionAndTime);
        Assert.Equal(17, session.PartyPanelColumn);

        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x270 / 2, 1);

        Assert.True(session.AreaView);
        Assert.Equal(NoncombatBackdrop.None, session.NoncombatLayout.Backdrop);
        Assert.Equal(17, session.PartyPanelColumn);
    }

    [Fact]
    public void TheOverlandShowsNoRosterWithoutAnAreaView()
    {
        // charhlp.pas:530 and 1552-1553.
        var session = CreateSession(
            RestoredWorld(view3d: false, previousEcl: 16),
            null);

        Assert.True(session.IsOverland);
        Assert.Null(session.PartyPanelColumn);
        Assert.False(session.NoncombatLayout.PositionAndTime);
        Assert.Equal(NoncombatBackdrop.MapView, session.NoncombatLayout.Backdrop);

        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x270 / 2, 1);

        Assert.Equal(17, session.PartyPanelColumn);
        Assert.Equal(NoncombatBackdrop.None, session.NoncombatLayout.Backdrop);
    }

    [Theory]
    // gdconsts.pas:313-314 skyMapArr, every entry.
    [InlineData(0, 0)]
    [InlineData(1, 15)]
    [InlineData(2, 4)]
    [InlineData(3, 11)]
    [InlineData(4, 13)]
    [InlineData(5, 2)]
    [InlineData(6, 9)]
    [InlineData(7, 14)]
    [InlineData(8, 0)]
    [InlineData(9, 15)]
    [InlineData(10, 4)]
    [InlineData(11, 11)]
    [InlineData(12, 13)]
    [InlineData(13, 2)]
    [InlineData(14, 9)]
    [InlineData(15, 14)]
    public void TheSkyColorComesFromTheSourceTable(int selector, int color)
    {
        Assert.Equal(color, ModernGoldBox.Presentation.DungeonViewTables.SkyColor((ushort)selector));
    }

    [Theory]
    // mapview.pas:76-80: only an event above $7F takes skyIndexHighEvent
    // ($1FC); otherwise skyIndexNormal ($1FA).
    [InlineData(0x00, 11)]
    [InlineData(0x7F, 11)]
    [InlineData(0x80, 4)]
    [InlineData(0xFF, 4)]
    public void TheCellEventPicksTheSkySelector(int cellEvent, int color)
    {
        var events = new byte[256];
        events[5 * 16 + 5] = (byte)cellEvent;
        var session = CreateSession(new KrynnWorldState(), null, events);

        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x1FA / 2, 3);
        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x1FC / 2, 2);

        Assert.Equal(color, session.SkyColor);
    }

    // view3d.pas:159-178, every hour and facing that draws the sun; its
    // view cell 2,2 is 0,0 here.
    private static readonly Dictionary<(int Hour, MapFacing Facing), (int Column, int Row)> Sun = new()
    {
        [(1, MapFacing.East)] = (7, 4),
        [(2, MapFacing.East)] = (7, 3),
        [(3, MapFacing.East)] = (7, 2),
        [(4, MapFacing.East)] = (7, 1),
        [(5, MapFacing.East)] = (7, 0),
        [(3, MapFacing.South)] = (0, 2),
        [(4, MapFacing.South)] = (1, 1),
        [(5, MapFacing.South)] = (2, 0),
        [(13, MapFacing.South)] = (5, 0),
        [(14, MapFacing.South)] = (6, 1),
        [(15, MapFacing.South)] = (7, 2),
        [(13, MapFacing.West)] = (0, 0),
        [(14, MapFacing.West)] = (0, 1),
        [(15, MapFacing.West)] = (0, 2),
        [(16, MapFacing.West)] = (0, 3),
        [(17, MapFacing.West)] = (0, 4),
        [(18, MapFacing.West)] = (0, 5),
    };

    [Fact]
    public void TheSkyPicturesFollowTheHourAndFacing()
    {
        for (var hour = 0; hour < 24; hour++)
        {
            foreach (var facing in Enum.GetValues<MapFacing>())
            {
                var expected = new List<SkyPicturePlacement>();
                if (Sun.TryGetValue((hour, facing), out var sun))
                {
                    expected.Add(new(SkyPictureKind.Sun, sun.Column, sun.Row));
                }
                if (facing == MapFacing.North)
                {
                    expected.Add(new(SkyPictureKind.North, 0, 0));
                }
                // view3d.pas:182, screen row 7.
                expected.Add(new(SkyPictureKind.Horizon, 0, 5));

                Assert.Equal(expected, ExplorationBackdropLayout.SkyPictures(11, 0, facing, hour));
            }
        }
    }

    [Theory]
    // view3d.pas:155: the sun and north sky need an event below $80 and a
    // light cyan (11) sky; line 182 draws the horizon regardless.
    [InlineData(11, 0x80)]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    public void OnlyTheHorizonShowsWithoutAnOpenSky(int skyColor, int cellEvent)
    {
        Assert.Equal(
            [new(SkyPictureKind.Horizon, 0, 5)],
            ExplorationBackdropLayout.SkyPictures((byte)skyColor, (byte)cellEvent, MapFacing.North, 3));
    }

    [Fact]
    public void TheSessionPlacesThePicturesFromItsSkyAndFacing()
    {
        var session = CreateSession(new KrynnWorldState(), null);
        session.WorldMemory.WriteWord(GbvmMemory.Zone0Base + 0x1FA / 2, 3);

        Assert.Equal(
            [new(SkyPictureKind.North, 0, 0), new(SkyPictureKind.Horizon, 0, 5)],
            session.SkyPictures);
    }

    private static EclScript ExitScript() =>
        new([0x8000, 0x8000, 0x8000, 0x8000, 0x8000], new byte[0x40], 0);

    // The COMBAT then EXIT of
    // ExplorationSessionTests.PausedCombatPersistsResultAndStopsOnlyAfterPartyDestruction.
    private static EclScript CombatScript()
    {
        var code = new byte[0x40];
        byte[] instructions = [0x24, 0x09, 0, 9, 2, 0, 0x4B, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        return new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);
    }

    private static KrynnWorldState RestoredWorld(bool view3d, byte previousEcl)
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x1CC, 2), view3d ? (ushort)1 : (ushort)0);
        BinaryPrimitives.WriteUInt16LittleEndian(zone0.AsSpan(0x1E4, 2), previousEcl);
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
            view3d ? (byte)4 : (byte)3,
            [-1, -1, -1],
            [0, 0, 0]);
    }

    private static ExplorationSession CreateSession(
        KrynnWorldState world,
        EclScript? script,
        byte[]? events = null) =>
        new(
            new Party([new Character(
                new(new(1), "Explorer", Race.Human, CharacterClass.Fighter, 0, 0),
                new(),
                new())]),
            new GameClock(),
            new GeoMap(new byte[256], new byte[256], events ?? new byte[256], new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            script,
            worldState: world);

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
