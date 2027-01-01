using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Scripting;

namespace DeathKnightsOfKrynn.Presentation.Tests;

/// <summary>The game loop over synthetic pictures and scripts: what DKK's ECL host, map menu and screen drawing do.</summary>
public sealed class DkkGameControllerTests
{
    private const ushort InDungeonAddress = 0x4BE6;

    // The pictures' colors, so that a pixel says which picture was drawn.
    private const byte Portrait = 9, CampPicture = 2, LootPicture = 3, BigPicture = 11, MapPicture = 14, Marker = 12;

    // Cell (3, 3), counted as Portrait.DisplayImageBuf counts it: pixel (24, 24); a clear corner of the portrait.
    private const int PortraitPixel = 30 * 320 + 30;

    private static readonly CanvasText Font = new([.. Enumerable.Range(0, CanvasText.GlyphCount * 8).Select(at => (byte)(at / 8))]);

    private sealed class Sound : IDkkSound
    {
        public List<string> Calls { get; } = [];
        public void SendSoundCommand(ushort command) => Calls.Add($"effect {command}");
        public void StartMusic(ushort block) => Calls.Add($"music {block}");
        public void StopMusic() => Calls.Add("stop");
        public void EffectsCommand(ushort command) => Calls.Add($"direct {command}");
        public bool EffectsResident => true;
        public bool Muted { set { } }
    }

    private sealed class Game
    {
        public required DkkGameController Controller { get; init; }
        public required ScriptMachine Machine { get; init; }
        public required Sound Sound { get; init; }
        public IndexedCanvas Canvas => Controller.Canvas;
        public DkkSession Session => Controller.Session;
        public byte Pixel(int at) => Canvas.Pixels[at];

        public void Update(params GameInput[] inputs) => Controller.Update(100, () => inputs);

        public void Press(char key, bool extended = false) => Update(new GameInput(key, extended));

        public void Show(params ScriptEvent[] events) => Session.Play(events);
    }

    // A PIC entry of one frame (portrait.pas:LoadAnimation): a count, a 21-byte header and the packed pixels.
    private static byte[] Animation(int height, int width, byte color, int frames = 1, byte originX = 0)
    {
        var data = new List<byte> { (byte)frames };
        for (var frame = 0; frame < frames; frame++)
        {
            data.AddRange([0, 0, 0, 0, (byte)height, 0, (byte)width, 0, originX, 0, 0, 0]);
            data.AddRange(new byte[9]);
            var paint = (byte)(color + frame);
            data.AddRange(Enumerable.Repeat((byte)(frame == 0 || originX > 0 || frames == 3 ? paint << 4 | paint : 0), height * width * 4));
        }
        return [.. data];
    }

    private static DkkGraphics Graphics()
    {
        byte[] Archive(params (int Id, byte[] Data)[] entries) => DkkViewRendererTests.Archive(entries);
        byte[] Picture(int height, int width, int frames, byte color) => DkkViewRendererTests.Picture(height, width, frames, _ => color);

        var files = new Dictionary<string, byte[]>
        {
            ["8X8D1.DAX"] = Archive((202, DkkViewRendererTests.Picture(8, 1, 45, frame => (byte)(frame % 15 + 1))), (204, Picture(8, 1, 1, Marker))),
            ["SKYGRND.DAX"] = Archive((1, Picture(44, 11, 1, 5)), (2, Picture(88, 11, 1, 6))),
            ["PIC1.DAX"] = Archive((7, Animation(88, 11, Portrait))),
            ["PIC4.DAX"] = Archive((59, Animation(88, 11, CampPicture)), (60, Animation(88, 11, LootPicture))),
            ["BIGPIC1.DAX"] = Archive((112, Picture(120, 38, 1, MapPicture)), (113, Picture(120, 38, 1, BigPicture))),
            // Three frames, for the distances 1 to 3, in colors 1, 2 and 3.
            ["SPRIT1.DAX"] = Archive((30, Animation(16, 2, 1, frames: 3))),
            ["WILDCOM.DAX"] = Archive((1, Picture(24, 3, 38, 7))),
        };
        var graphics = new DkkGraphics(name => files[name]);
        graphics.LoadStartupPictures();
        return graphics;
    }

    private static DeathKnightsCharacter Fighter(string name)
    {
        var member = PartyPanelTests.Member(name);
        member.Progression.ClassLevels = new sbyte[8];
        var blows = new[] { new AttackProfile(1, 1, 2, 0), new AttackProfile(1, 1, 2, 0) };
        member.Combat.Unarmed = blows;
        member.Combat.Current = blows;
        member.Abilities = [.. Enumerable.Range(0, 6).Select(_ => new AbilityScore(12, 12))];
        return member;
    }

    private static Game Start(byte[]? script = null, bool demo = false, Func<byte, DeathKnightsCharacter>? monsters = null, bool partyMenu = false)
    {
        var machine = new ScriptMachine(
            _ => script ?? Script(0x00),
            _ => new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
            new Lowest())
        {
            MonsterSource = monsters ?? (_ => throw new NotSupportedException()),
        };
        machine.Party = [Fighter("Sturm")];
        machine.SelectCharacter(0);
        var sound = new Sound();
        var graphics = Graphics();
        var controller = new DkkGameController(
            new DkkSessionOptions(null, null, Path.GetTempPath(), SkipIntro: true, SkipCopyProtection: true),
            (_, _) => new DkkSession(graphics, machine, 1, 0) { IsDemo = demo, PartyMenu = partyMenu },
            new QuickFightMagic(),
            Font,
            sound,
            exit: () => { });
        return new Game { Controller = controller, Machine = machine, Sound = sound };
    }

    // The party exploring: the first turn draws the interface and the map menu.
    private static Game Exploring(Action<ScriptMachine>? setup = null)
    {
        var game = Start();
        setup?.Invoke(game.Machine);
        game.Update();
        return game;
    }

    private static void InADungeon(ScriptMachine machine)
    {
        machine.Memory[InDungeonAddress] = 1;
        machine.Resume(7, 13, MapFacing.North, 0, 0);
    }

    private static void OnTheOverlandMap(ScriptMachine machine)
    {
        machine.Memory[InDungeonAddress] = 0;
        machine.Memory[PartyMovement.WildOnAddress] = 1;
        machine.Memory[PartyMovement.WildXAddress] = 5;
        machine.Memory[PartyMovement.WildYAddress] = 4;
    }

    // A script block: a two-byte prefix, five header entries and the code; the move entries do nothing.
    private static byte[] Script(params byte[] main)
    {
        const int header = 20;
        var mainAt = 0x8000 + header;
        byte[] Entry(int address) => [0, 2, (byte)address, (byte)(address >> 8)];
        return
        [
            0, 0,
            .. Entry(mainAt + main.Length), .. Entry(mainAt + main.Length), .. Entry(mainAt), .. Entry(mainAt), .. Entry(mainAt),
            .. main, 0x00,
        ];
    }

    private sealed class Lowest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    // A row's text, compared with the same words drawn on a clear screen.
    private static bool RowShows(Game game, int row, byte color, string words, int column = 0)
    {
        var expected = new IndexedCanvas(320, 200);
        Font.DisplayString(expected, column, row, color, 0, words);
        return Enumerable.Range(row * 8, 8).All(line =>
            expected.Pixels.AsSpan(line * 320 + column * 8, words.Length * 8).SequenceEqual(game.Canvas.Pixels.AsSpan(line * 320 + column * 8, words.Length * 8)));
    }

    // eclvm.pas:EclPicture (502-518) and portrait.pas:DisplayImageBuf: a picture below 112 goes into the frame at cell (3, 3).
    [Fact]
    public void APictureGoesIntoTheFrame()
    {
        var game = Exploring(InADungeon);

        game.Show(new PictureEvent(7));

        Assert.Equal(Portrait, game.Pixel(PortraitPixel));
        Assert.Equal(Portrait, game.Pixel(24 * 320 + 24));
        Assert.NotEqual(Portrait, game.Pixel(23 * 320 + 23));
    }

    // eclvm.pas:EclPicture (509-515), portrait.pas:DisplayBigPic (161) and mapcurs.pas:DrawCursor (19-27): 112 and up is drawn at cell
    // (1, 1); only 112, the overland map, gets the party's marker, one cell in from the party's cell.
    [Theory]
    [InlineData(112, MapPicture, Marker)]
    [InlineData(113, BigPicture, BigPicture)]
    public void ABigPictureCoversTheScreenAndTheMapHasTheMarker(byte id, byte color, byte atThePartysCell)
    {
        var game = Exploring(OnTheOverlandMap);
        game.Canvas.Clear(0);

        game.Show(new PictureEvent(id));

        Assert.Equal(color, game.Pixel(8 * 320 + 8));
        Assert.Equal(atThePartysCell, game.Pixel((4 + 1) * 8 * 320 + (5 + 1) * 8));
    }

    // eclvm.pas:EclPicture (519-532): 255 redraws the view over the picture.
    [Fact]
    public void Picture255TakesThePictureOffTheView()
    {
        var game = Exploring(InADungeon);
        game.Show(new PictureEvent(7));

        game.Show(new PictureEvent(255));

        Assert.NotEqual(Portrait, game.Pixel(PortraitPixel));
    }

    // eclvm.pas:EclPlaySound (1566-1575): past $7F the low seven bits start music; 1 to 6 play soundCueTable (gdconsts.pas:13-14);
    // anything else is silent.
    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "effect 12")]
    [InlineData(6, "effect 11")]
    [InlineData(7, null)]
    [InlineData(0x83, "music 3")]
    public void ASoundCommandPlaysItsCueOrItsMusic(byte cue, string? call)
    {
        var game = Exploring();
        game.Sound.Calls.Clear();

        game.Show(new SoundEvent(cue));

        Assert.Equal(call is null ? [] : [call], game.Sound.Calls);
    }

    // eclmenu.pas:DisplayMonster (322-362): the sprite's frame for the distance is drawn; the portrait replaces it next to the party, or
    // at any distance when there is no sprite.
    [Theory]
    [InlineData(30, 2, 3)]
    [InlineData(30, 1, 2)]
    [InlineData(30, 0, Portrait)]
    [InlineData(255, 2, Portrait)]
    public void AMonsterIsShownByItsDistance(byte sprite, byte distance, byte color)
    {
        var game = Exploring(InADungeon);

        game.Show(new MonsterEvent(sprite, 7, distance));

        // The sprite's origin is the view's top left cell, pixel (24, 24).
        Assert.Equal(color, game.Pixel(24 * 320 + 24));
    }

    // eclmenu.pas:DisplayMonster (329-343): a sprite turns the automap off, and on the overland map none is loaded.
    [Fact]
    public void ASpriteTurnsTheAutomapOffAndIsNotShownOutOfDoors()
    {
        var indoors = Exploring(InADungeon);
        indoors.Session.AutomapOn = true;
        indoors.Show(new MonsterEvent(30, 255, 1));
        Assert.False(indoors.Session.AutomapOn);

        var outdoors = Exploring(OnTheOverlandMap);
        outdoors.Canvas.Clear(0);
        outdoors.Show(new MonsterEvent(30, 255, 1));
        Assert.Equal(0, outdoors.Pixel(24 * 320 + 24));
    }

    // eclvm.pas:EclClearBox (1272-1283): the frame, the party and the picture of the last PICTURE command are drawn again.
    [Fact]
    public void ClearingTheBoxDrawsTheFrameThePartyAndThePicture()
    {
        var game = Exploring(InADungeon);
        game.Show(new PictureEvent(7));
        var drawn = game.Canvas.Pixels.ToArray();
        game.Canvas.Clear(0);

        game.Show(new CommandEvent(0x3D, []));

        Assert.Equal(Portrait, game.Pixel(PortraitPixel));
        // The frame's corner and the party list's first row.
        Assert.Equal(drawn[0], game.Pixel(0));
        Assert.NotEqual(0, game.Pixel(0));
        Assert.Contains(Enumerable.Range(16, 24), line => game.Canvas.Pixels.AsSpan(line * 320 + 17 * 8, 23 * 8).IndexOfAnyExcept((byte)0) >= 0);
    }

    // eclvm.pas:EclCall to eclmenu.pas:UpdateEclDisplay (927-944): the map view is drawn again over a picture.
    [Fact]
    public void UpdatingTheDisplayDrawsTheViewAgain()
    {
        var game = Exploring(InADungeon);
        game.Show(new PictureEvent(7));

        game.Show(new CommandEvent(0x2D, [unchecked((ushort)(0xADCC + 0x7FFF))]));

        Assert.NotEqual(Portrait, game.Pixel(PortraitPixel));
    }

    // mapview.pas:DisplayMapView (DKK): in the wilderness the view is the map picture with the party's marker; elsewhere the 3D view.
    [Fact]
    public void TheWildernessViewIsTheMapAndTheDungeonViewIsNot()
    {
        var wild = Exploring(OnTheOverlandMap);
        Assert.Equal(MapPicture, wild.Pixel(8 * 320 + 8));
        Assert.Equal(Marker, wild.Pixel(5 * 8 * 320 + 6 * 8));

        var dungeon = Exploring(InADungeon);
        Assert.NotEqual(MapPicture, dungeon.Pixel(PortraitPixel));
        Assert.Contains(dungeon.Pixel(PortraitPixel), new byte[] { 0, 5, 6 });
    }

    // explore.pas:MapMainMenu: the choices 'Move Area Cast View Encamp Search Look' (gdconsts.pas:1237). Search flips bit 0 of the search
    // flags, and Area flips the automap.
    [Fact]
    public void TheMapMenuSearchesAndShowsTheArea()
    {
        var game = Exploring(InADungeon);

        game.Press('S');
        Assert.Equal(1, game.Machine.Memory[PartyMovement.SearchFlagsAddress] & 1);
        game.Press('S');
        Assert.Equal(0, game.Machine.Memory[PartyMovement.SearchFlagsAddress] & 1);
        game.Press('A');
        Assert.True(game.Session.AutomapOn);
    }

    // explore.pas:108-113: with the automap locked, "not here" is shown instead.
    [Fact]
    public void ALockedAreaSaysNotHere()
    {
        var game = Exploring(machine =>
        {
            InADungeon(machine);
            machine.Memory[PartyMovement.AutomapLockAddress] = 1;
        });

        game.Press('A');

        Assert.False(game.Session.AutomapOn);
        Assert.True(RowShows(game, 24, 14, "not here"));
    }

    // User, 2027-01-01: Vingaard (ECL1 script 33) has an area map although its script locks it.
    [Fact]
    public void VingaardShowsTheAreaMapThoughLocked()
    {
        var game = Exploring(machine =>
        {
            InADungeon(machine);
            machine.Memory[0x4BF2] = 33;
            machine.Resume(5, 5, MapFacing.North, 0, 0);
            machine.Memory[PartyMovement.AutomapLockAddress] = 1;
        });

        game.Press('A');

        Assert.True(game.Session.Scene!.AutomapOn);
    }

    // explore.pas:MapMainMenu and eclvm.pas:EnterCamp (1389-1405): Encamp opens the camp after the before-camp script, with PIC 59
    // (charhlp.pas:DisplayNoncombatInterface, CAMPING).
    [Fact]
    public void EncampingShowsTheCampPicture()
    {
        var game = Exploring(InADungeon);

        game.Press('E');
        game.Update();

        Assert.Equal(CampPicture, game.Pixel(PortraitPixel));
    }

    // charhlp.pas:DisplayNoncombatInterface (1511-1545): a shop, temple or vault shows the last picture, the treasure PIC 60.
    [Fact]
    public void ATempleShowsTheLastPicture()
    {
        var game = Exploring(InADungeon);
        game.Show(new PictureEvent(7));
        game.Canvas.Clear(0);

        game.Show(new TempleEvent());

        Assert.Equal(Portrait, game.Pixel(PortraitPixel));
    }

    // charhlp.pas:DisplayNoncombatInterface (1510-1511), MAIN_MENU: the party menu has the window frame and the list from column 1,
    // with no view.
    [Fact]
    public void ThePartyMenuHasOnlyTheWindowFrame()
    {
        var game = Start(partyMenu: true);

        game.Update();

        var exploring = Exploring(InADungeon);
        Assert.NotEqual(0, game.Pixel(0));
        Assert.NotEqual(exploring.Canvas.Pixels.AsSpan(24 * 320 + 24, 88).ToArray(), game.Canvas.Pixels.AsSpan(24 * 320 + 24, 88).ToArray());
        // The list's first row starts at column 1, light cyan.
        Assert.Contains(new byte[] { 11, 15 }, color => RowShows(game, 4, color, "Sturm", column: 1));
    }

    // charhlp.pas:DisplayNoncombatInterface (1511-1545), LOOT: PIC 60.
    [Fact]
    public void TheTreasureScreenShowsItsPicture()
    {
        var game = Exploring(InADungeon);

        game.Machine.PooledMoney = (5, 0, 0);

        game.Show(new PostCombatEvent());
        // The summary waits for Enter; the treasure menu follows.
        game.Press('\r');
        for (var turn = 0; turn < 10; turn++)
        {
            game.Update();
        }

        Assert.Equal(LootPicture, game.Pixel(PortraitPixel));
    }

    // explore.pas:MapMainMenu: Up and Down outside Move pick the member (viewchar.pas:SelectAdjacentCharacter), and View opens the
    // character's sheet over the screen.
    [Fact]
    public void TheMapMenuPicksAMemberAndShowsTheSheet()
    {
        var game = Exploring(machine =>
        {
            InADungeon(machine);
            machine.Party = [Fighter("Sturm"), Fighter("Tas")];
            machine.SelectCharacter(0);
        });

        game.Press('P', extended: true); // Down
        Assert.Equal(1, game.Session.CurrentCharacter);
        var before = game.Canvas.Pixels.ToArray();
        game.Press('V');

        Assert.NotEqual(before, game.Canvas.Pixels.ToArray());
        Assert.NotEqual(Portrait, game.Pixel(PortraitPixel));
    }

    // explore.pas:MapMainMenu, Look: ten minutes pass (GameTime.AdvanceTime(1, 2)) and the after-move script runs.
    [Fact]
    public void LookingTakesTenMinutes()
    {
        var game = Exploring(InADungeon);

        game.Press('L');

        Assert.Equal(1, game.Machine.Memory[0x4BC8]);
    }

    // explore.pas:114: Cast opens the casting menu only for a member who is Okay.
    [Theory]
    [InlineData(CreatureStatus.Okay, true)]
    [InlineData(CreatureStatus.Unconscious, false)]
    public void OnlyAnOkayMemberCasts(CreatureStatus status, bool opens)
    {
        var game = Exploring(InADungeon);
        game.Session.Party[0].Status = status;
        var before = game.Canvas.Pixels.ToArray();

        game.Press('C');

        Assert.Equal(opens, !before.AsSpan(0, 160 * 320).SequenceEqual(game.Canvas.Pixels.AsSpan(0, 160 * 320)));
    }

    // gameinit.pas:InitializeGame and ResetGameState (236-324): the game starts, and starts again, with text delay 4, no automap, no
    // vault funds and the moons at phase 2.
    [Fact]
    public void AResetGameStartsAsANewOne()
    {
        var game = Exploring(InADungeon);
        game.Session.TextDelay = 7;
        game.Session.AutomapOn = true;
        game.Session.RecentlySaved = true;

        game.Session.ResetGame();

        Assert.Equal((4, false, false, 0), (game.Session.TextDelay, game.Session.AutomapOn, game.Session.RecentlySaved, game.Session.VaultFunds));
        Assert.Null(game.Machine.Map);
        game.Machine.StartNewGame().ToList();
        Assert.Equal([2, 2, 2], game.Session.Camp.MoonPhases);
    }

    // combatst.pas:831-833: the battle's opening line, light green on row 24. charhlp.pas:DisplayCombatInterface (1576-1580): the combat
    // frame and the arena replace the exploration screen.
    [Fact]
    public void AFightOpensWithItsLineOverTheArena()
    {
        var game = Start(
            Script(
                0x09, 0, 0, 1, unchecked((byte)InDungeonAddress), InDungeonAddress >> 8, // SAVE 0 to inDungeon: fought in the open
                0x0B, 0, 5, 0, 1, 0, 20, // LOAD MONSTER
                0x24), // COMBAT
            monsters: _ =>
            {
                var monster = Fighter("Ogre");
                monster.Combat.Side = 1;
                return monster;
            });
        var fight = game.Machine.StartNewGame().OfType<CombatEvent>().First();
        Assert.NotNull(fight.Fight);
        game.Update();

        game.Show(fight);

        // User decision of 2027-01-01: the screen is held for half a second (an update here is 100 milliseconds).
        for (var turn = 0; turn < 4; turn++)
        {
            game.Update();
        }
        Assert.False(RowShows(game, 24, 10, "A battle begins..."));
        game.Update();

        Assert.True(RowShows(game, 24, 10, "A battle begins..."));
        // The arena's ground fills the view.
        Assert.Contains((byte)7, game.Canvas.Pixels.ToArray()[..(160 * 320)]);
    }

    // eclvm.pas:GameLoop (1764-1771): when the demo's script ends, the introduction and the play-demo menu come again.
    [Fact]
    public void TheDemoEndsAtTheTitleMenu()
    {
        var game = Start(demo: true);
        game.Update();

        game.Show(new PauseEvent());
        game.Update();
        for (var turn = 0; turn < 10 && !game.Controller.InOpening; turn++)
        {
            game.Update();
        }

        Assert.True(game.Controller.InOpening);
    }

    // eclvm.pas:GameLoop (1809-1830): a step runs the move and the clock goes on a minute (explore.pas:MovePartyForward3D), with the step
    // sound (explore.pas:49).
    [Fact]
    public void AStepMovesThePartyWithItsSound()
    {
        var game = Exploring(InADungeon);
        game.Sound.Calls.Clear();

        game.Press('M'); // Move: the arrows now walk
        game.Press('H', extended: true); // Up

        Assert.Equal((7, 12), (game.Machine.Memory.X, game.Machine.Memory.Y));
        Assert.Equal("effect 10", game.Sound.Calls[0]);
    }
}
