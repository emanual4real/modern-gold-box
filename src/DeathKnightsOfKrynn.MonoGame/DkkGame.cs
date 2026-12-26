using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Emulation.Audio.Effects;
using Microsoft.Xna.Framework.Audio;
using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Developer;
using ModernGoldBox.Core.Developer;
using ModernGoldBox.Presentation.Developer;
using ModernGoldBox.Core;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Formats;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>The Death Knights of Krynn window.</summary>
public sealed class DkkGame : GoldBoxHost
{
    private readonly DkkOptions options;
    private readonly QuickFightMagic quickFightMagic;
    private DkkSession session;
    private readonly IndexedCanvas canvas = new(DkkViewRenderer.ScreenWidth, DkkViewRenderer.ScreenHeight);
    private readonly DkkViewRenderer renderer = new();
    private readonly Color[] colors = new Color[DkkViewRenderer.ScreenWidth * DkkViewRenderer.ScreenHeight];
    private Texture2D? texture;
    private readonly CanvasText? text;
    private readonly ExplorationMenus? menus;
    private readonly NoncombatInterface? interfaces;
    private DaxPicture? lastPicture;
    private FightSession? fight;
    private CombatView? combatView;
    private CombatControl? control;
    private double fightTimer;
    private bool fightEnding;
    private DaxPicture? lootPicture;
    private DaxPicture? campPicture;
    private readonly DkkInput input;

    private readonly string contentDirectory;
    private readonly ScriptPlayer? player;
    private IEnumerable<ScriptEvent>? pendingOpening;
    private bool pendingPartyMenu;
    private bool copyChecked;
    private bool copyPending;
    private bool interfaceDrawn;
    private bool wasActive;
    private CampMenu? camp;
    private PartyPanel? campPanel;
    private bool campPending;
    private bool townActive;

    // A shop, temple, vault or loot screen is up (townActive is also set for the party menu).
    private bool tradingOrLooting;

    // Developer tool: not present in the Pascal source; null unless developer mode is unlocked.
    private MonoGameDeveloperConsole? developerConsole;
    private DeveloperConsole? developerSession;
    private int developerChanges;

    // The camp a script asked for (PROGRAM 9): the script is held, and the keys go to the camp menu.
    private bool scriptCampActive;

    public DkkGame(string contentDirectory, DkkOptions options, DkkSession session, QuickFightMagic quickFightMagic)
        : base("Death Knights of Krynn", "death-knights-of-krynn", LoadFont(contentDirectory))
    {
        this.contentDirectory = contentDirectory;
        this.options = options;
        this.session = session;
        this.quickFightMagic = quickFightMagic;
        if (LoadFont(contentDirectory) is { } font)
        {
            text = new CanvasText(font);
            menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
            var panel = new PartyPanel(text);
            interfaces = new NoncombatInterface(renderer, panel);
            campPanel = panel;
            player = new ScriptPlayer(text)
            {
                Other = OnScriptEvent,
                // this.session: the field, which a new or loaded game replaces; the constructor's parameter is the startup session.
                SelectAdjacent = key =>
                {
                    this.session.Camp.SelectAdjacent(key);
                    campPanel!.DisplayParty(canvas, this.session.Party, this.session.CurrentCharacter, InterfaceState.View3D, false);
                },
                Failed = message => Console.Error.WriteLine($"A script stopped: {message}"),
            };
        }
        input = new DkkInput(new GameKeyState
        {
            MousePresent = new DkkSettings(options.SaveDirectory).MouseOn(),
            ExitGame = Exit,
            SoundMode = KeySoundMode(options),
            // gameio.pas:129-139: Ctrl-S sends soundOff (command 0) and, turning sound back on, soundOn (command 1) to the effects driver
            // when it is resident; Ctrl-U shuts the music driver down.
            SoundOff = () => sound?.EffectsCommand(SoundCommands.Enable),
            SoundOn = () => sound?.EffectsCommand(SoundCommands.Silence),
            StopMusic = () => sound?.Switch.StopMusic(),
        });
        if (options.DeveloperUnlocked)
        {
            developerSession = new DeveloperConsole(RunDeveloperCommand);
            developerConsole = new MonoGameDeveloperConsole(developerSession);
        }
        Window.TextInput += (sender, e) =>
        {
            if (developerConsole is { IsOpen: true })
            {
                developerConsole.OnTextInput(sender, e);
            }
            else if (developerConsole is null || e.Character is not ('`' or '~'))
            {
                input.Type(e.Character);
            }
        };
        Attach(session);
        StartSound();
        StartIntro();
    }

    private DkkAudio? sound;
    private IntroSequence? intro;
    private HorizontalMenuView? titleMenu;
    private double titleTimeout = TitleMenu.TimeoutMilliseconds;

    // fixmain.pas:62-68: the title menu is answered by a word, Escape, a click or the timeout; the music stops, and the game goes on.
    private void UpdateTitleMenu(KeyboardState keyboard, double elapsedMilliseconds)
    {
        var menu = titleMenu!;
        byte? answer = menu.Advance(elapsedMilliseconds);
        var extended = false;
        if (answer is null)
        {
            foreach (var press in input.Poll(keyboard, WindowPointer.GetState(), FrameBounds()))
            {
                if (press.IsClick)
                {
                    var clicked = menu.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, new MenuClickContext());
                    input.LastClick += clicked is null ? " -> none" : $" -> answer {clicked.Value}";
                    if (clicked is { } click)
                    {
                        answer = click.Value;
                        extended = click.Extended;
                    }
                }
                else
                {
                    // PORT DEFECT: menucore.pas ends the menu on Escape and on any extended key (the menu answers with that key), and
                    // fixmain.pas:64-66 then plays; user decision 2026-12-23: only Enter on Play (or its letter, or a click) plays, so
                    // these keys do nothing. Left and Right still move the highlight.
                    if ((press.Extended && press.Key is not ((char)75 or (char)77)) || (!press.Extended && press.Key == (char)27))
                    {
                        continue;
                    }
                    answer = menu.PressKey(canvas, press.Key, press.Extended);
                    extended = menu.Menu.ExtendedKey;
                }
                if (answer is not null)
                {
                    break;
                }
            }
        }
        if (answer is not { } chosen)
        {
            return;
        }
        titleMenu = null;
        canvas.Clear(0);
        // fixmain.pas:68: Music.StopMusic at the head of the game loop, after the menu.
        sound?.Switch.StopMusic();
        if (TitleMenu.ChoseDemo(chosen, extended))
        {
            // fixmain.pas:64, 69-72: demoMode, text delay 9, and the demo script in place of the party menu.
            titleTimeout = TitleMenu.AfterDemoTimeoutMilliseconds;
            Attach(DeathKnightsOfKrynnApp.Start(contentDirectory, options, quickFightMagic, demo: true));
        }
        else if (session.IsDemo)
        {
            // fixmain.pas:96-97: the menu after a demo answered Play; the game's own session replaces the demo's.
            Attach(DeathKnightsOfKrynnApp.Start(contentDirectory, options, quickFightMagic));
        }
    }

    // eclvm.pas:GameLoop (1764-1771) and fixmain.pas:90-101: the demo ended, so the introduction and the play-demo menu come again, the menu
    // with a ten second timeout (menuTimeout 1000) that also answers Demo.
    private void EndDemo()
    {
        canvas.Clear(0);
        sound?.Switch.StopMusic();
        StartIntro();
        if (intro is null)
        {
            // --skip-intro: no introduction to show, so the menu comes at once.
            titleMenu = TitleMenu.Open(canvas, text!, titleTimeout);
        }
    }

    // eclvm.pas:GameLoop (1828-1834) removes the defeated party, and fixmain.pas:74-89 resets the game's state and goes round again: the
    // party menu with no party, and the copy protection after it.
    private void EndGame()
    {
        canvas.Clear(0);
        sound?.Switch.StopMusic();
        camp = null;
        townActive = false;
        campPending = false;
        copyChecked = false;
        lastPicture = null;
        sprite = null;
        spriteLoaded = false;
        monsterPictureShown = false;
        if (campPanel is not null)
        {
            campPanel.BigPictureShown = false;
        }
        if (menus is not null)
        {
            menus.Overland = false;
        }
        Attach(DeathKnightsOfKrynnApp.Start(contentDirectory, options with { PartyPath = null, LoadPath = null }, quickFightMagic));
    }

    // fixmain.pas:57-59: the introduction comes first, with the opening music (intro.pas:70).
    private void StartIntro()
    {
        if (options.SkipIntro || text is null || session.Graphics is not { } graphics)
        {
            return;
        }
        intro = new IntroSequence(graphics.LoadTitlePicture, text, new DkkFrames(graphics));
        intro.Start(canvas);
        sound?.Switch.StartMusic(intro.MusicBlock);
    }

    /// <summary>
    /// GDVars.soundMode as gameboot.pas:187-194 leaves it, for the key that toggles it: Off, Tandy, Speaker, or one of the cards whose
    /// mode the key cannot turn back on (CMS and AdLib).
    /// </summary>
    // PORT DEFECT: gameio.pas:129-135 turn sound back on only from a saved Tandy or speaker mode, so a game on CMS or AdLib is muted for good
    // by one Ctrl-S; user decision 2026-12-23: Ctrl-S works for every card (see GameKeyRules.Apply).
    // SOURCE DEFECT: gameio.pas:136-141 flip musicOn, which nothing else reads (gameinit.pas:208): Ctrl-U only shuts the music driver
    // down, and the music that follows plays as before; kept.
    // SOURCE DEFECT: gameio.pas:131-132 and 135 name the commands soundOff (0) and soundOn (1), but sounddrv.pas:57-58 and 51-53 make 0 the
    // output-enable byte (sounddrv.asm:816-828, 436, 472) and 1 the silencing of both voices, so Ctrl-S off does not cut a sound that is
    // playing and Ctrl-S on silences the voices; kept.
    private static DeathKnightsOfKrynn.Core.Input.SoundMode KeySoundMode(DkkOptions options) =>
        options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Off
            ? DeathKnightsOfKrynn.Core.Input.SoundMode.Off
            : options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Tandy
                ? DeathKnightsOfKrynn.Core.Input.SoundMode.Tandy
                : options.Music is DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard.AdLib or DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard.Cms
                    ? DeathKnightsOfKrynn.Core.Input.SoundMode.Other
                    : DeathKnightsOfKrynn.Core.Input.SoundMode.Speaker;

    // sounddrv.pas:StartSound (76-84): with the sound mode OFF there are no effects.
    private void StartSound()
    {
        if (options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Off && options.Music is null)
        {
            return;
        }
        try
        {
            var effects = new DkkSoundEffects(options.Sound);
            effects.Send(SoundCommands.Silence);
            sound = new DkkAudio(effects, DkkAudio.OpenMusic(contentDirectory, options.Music));
        }
        catch (NoAudioHardwareException exception)
        {
            Console.Error.WriteLine($"Native audio is unavailable: {exception.Message}");
            sound = null;
        }
    }

    /// <summary>Music.SendSoundCommand.</summary>
    private void PlaySound(ushort command) => sound?.Switch.SendSoundCommand(command);

    // The session's scripts play through the player, so the story's text and questions are shown and answered.
    private void Attach(DkkSession attached)
    {
        session = attached;
        interfaceDrawn = false;
        pendingOpening = attached.Opening;
        attached.Opening = null;
        pendingPartyMenu = attached.PartyMenu;
        attached.PartyMenu = false;
        if (player is not null)
        {
            attached.Host = events => player.Start(canvas, events);
        }
    }

    // What the player does not show itself (eclvm.pas:EclPicture 502-533, EclClearBox 1272-1284, EclLoadFiles).
    // The portraits (eclvm.pas:EclPicture), the fight and the shops are played below. The 3D monster sprite is ShowSprite.
    private void OnScriptEvent(ScriptEvent item)
    {
        switch (item)
        {
            case WallSetsEvent wallSets:
                session.Graphics.Apply(wallSets);
                break;
            case SoundEvent { Cue: > 0 and < 7 } cue:
                // eclvm.pas:EclPlaySound (1566-1575): the cue's sound.
                PlaySound(SoundCommands.ForCue(cue.Cue));
                break;
            case SoundEvent { Cue: > 0x7F } music:
                // eclvm.pas:EclPlaySound (1570-1572): a cue past $7F starts the music block of its low seven bits.
                sound?.Switch.StartMusic((ushort)(music.Cue & 0x7F));
                break;
            case PictureEvent { Id: 255 }:
                monsterPictureShown = false;
                spriteLoaded = false;
                sprite = null;
                RedrawView();
                break;
            case PictureEvent picture:
                // eclvm.pas:EclPicture (502-533): a PIC (below 112) stays loaded in portraitAnimation for the shop, temple and vault screens.
                // A big picture (112 and up) frees it (portrait.pas:LoadBigPic) and covers the screen below the row divider; the party panel
                // then draws nothing (bigPictureShown), except for 112, the overland map.
                monsterPictureShown = true;
                if (picture.Id < 112)
                {
                    lastPicture = session.Graphics.LoadPicture(picture.Id);
                    pictureFrame = 1;
                    if (lastPicture is not null)
                    {
                        // Portrait.DisplayImageBuf(3, 3, True, frames[1]): cell (3, 3), counted from 1 like ShowPic (1, 1) at pixel (8, 8), is pixel (24, 24): the inside of the frame. Only frame 1 is drawn.
                        canvas.Draw(lastPicture.Frames[0], lastPicture.PixelWidth, lastPicture.Height, 24, 24);
                    }
                }
                else
                {
                    lastPicture = null;
                    ShowBigPicture(picture.Id);
                    if (picture.Id == 112)
                    {
                        DrawCursor();
                    }
                }
                break;
            case CommandEvent { Opcode: 0x36 }:
                // eclvm.pas:EclAddNpc (1315): CharHlp.DisplayParty.
                if (interfaceDrawn)
                {
                    campPanel!.DisplayParty(canvas, session.Party, session.CurrentCharacter, InterfaceState.View3D, false);
                }
                break;
            case PartyMovedEvent when interfaceDrawn && !session.Movement.Overland:
                // eclvm.pas:1850-1851: the view and the position line are drawn for the new cell before the after-move script runs.
                monsterPictureShown = false;
                spriteLoaded = false;
                sprite = null;
                RedrawView();
                break;
            case MonsterEvent monster:
                ShowMonster(monster);
                break;
            case CommandEvent { Opcode: 0x2D, Values: [var address, ..] }:
                CallRoutine(address);
                break;
            case CommandEvent { Opcode: 0x3D }:
                // eclvm.pas:EclClearBox (1272-1284) clears bigPictureShown.
                campPanel!.BigPictureShown = false;
                ClearBox();
                break;
            case CommandEvent { Opcode: 0x38, Values: [0, ..] }:
                // eclvm.pas:EclProgram 0 (1428-1434): CharGen.MainMenu, the party menu, from inside the script (the training hall's Train and
                // Knight choices, with the train mask the script set); the script goes on when the menu is left.
                StartParty(fromScript: true);
                break;
            case CampEvent:
                // eclvm.pas:EclProgram 9: the camp menu opens in the middle of the script, which goes on when it closes.
                StartScriptCamp();
                break;
            case ShopEvent shop:
                StartTown(TownKind.Shop, shop.Stock);
                break;
            case TempleEvent:
                StartTown(TownKind.Temple);
                break;
            case VaultEvent:
                StartTown(TownKind.Vault);
                break;
            case CombatEvent { Fight: { } played }:
                StartFight(played);
                break;
            case PartyDestroyedEvent:
                // postcbt.pas:562 and eclvm.pas:1238: Border.DrawWindowFrame(0), alone on the screen the player cleared.
                new DkkFrames(session.Graphics).DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, session.Camp.MoonPhases);
                break;
            case PauseEvent:
                player?.Pause(session.TextDelay * 100);
                break;
            case PostCombatEvent settled:
                // postcbt.pas:PostCombat: the summary, then the treasure menu.
                StartLoot(settled);
                break;
        }
    }

    // eclvm.pas:EclCall (1358-1385): the engine routines a script calls by address.
    // gdvars.pas:687 callSoundMode (what $3204 switches on) is never written, so it is 0 and the call plays the step (eclvm.pas:1367-1370); the 8 and 10
    // branches (step, fireball) are unreachable.
    private void CallRoutine(ushort address)
    {
        switch ((ushort)(address - 0x7FFF))
        {
            case 0x3204:
                PlaySound(SoundCommands.Step);
                break;
            case 0xADCC:
                // eclmenu.pas:UpdateEclDisplay (927-944): the map view is drawn again.
                // PORT DEFECT: the source redraws only when a picture, sprite, wall colors, a move or the sky changed; the port always does.
                if (interfaceDrawn)
                {
                    monsterPictureShown = false;
                    spriteLoaded = false;
                    sprite = null;
                    RedrawView();
                }
                break;
            case 0xE804:
                // The next frame of the picture box's animation, then PauseOnly (a text delay of tenths of a second).
                if (lastPicture is { } picture)
                {
                    pictureFrame %= picture.Frames.Count;
                    canvas.Draw(picture.Frames[pictureFrame], picture.PixelWidth, picture.Height, 24, 24);
                    pictureFrame++;
                }
                player?.Pause(session.TextDelay * 100);
                break;
        }
    }

    private int pictureFrame;

    // GDVars.monsterFlags[1]: a picture is up (eclvm.pas:EclPicture 514, eclmenu.pas:DisplayMonster 351-360); cleared by PICTURE 255 and by
    // UpdateEclDisplay's redraw.
    private bool monsterPictureShown;

    // eclmenu.pas:DisplayMonster (322-362): the monster's picture, in the picture box, when it is next to the party or has no sprite.
    // Unimplemented: the encounter menu's
    // monsterPictures option (GDVars.inEncounterMenu, treated as 0).
    private void ShowMonster(MonsterEvent monster)
    {
        if (!monsterPictureShown && monster.SpriteId != 255)
        {
            ShowSprite(monster);
        }
        if (monsterPictureShown || monster.PictureId == 255 || (monster.Distance != 0 && monster.SpriteId != 255))
        {
            return;
        }
        if (session.Graphics.LoadPicture(monster.PictureId) is { } picture)
        {
            lastPicture = picture;
            pictureFrame = 1;
            monsterPictureShown = true;
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, 24, 24);
        }
    }

    // GDVars.monsterFlags[0] and portraitAnimation for a sprite: the monster's frames for the distances 1 to 3, loaded once in the dungeon.
    private bool spriteLoaded;
    private IReadOnlyList<ModernGoldBox.Formats.DaxPicture>? sprite;

    // eclmenu.pas:DisplayMonster (336-349) and portrait.pas:Show3DSprite (136-147): the sprite's first showing loads it (and turns the automap off);
    // each later one draws the 3D view again; then the frame for the distance is drawn over the view, its colour 0 transparent.
    private void ShowSprite(MonsterEvent monster)
    {
        if (!spriteLoaded)
        {
            if (session.AutomapOn)
            {
                session.AutomapOn = false;
                RedrawView();
            }
            if (!session.Movement.Overland)
            {
                // PORT DEFECT: portrait.pas:LoadAnimation (93-94) reports 'PIC not found' and waits for a key when the entry is missing; the port
                // shows the view without the sprite.
                sprite = session.Graphics.LoadSprite(monster.SpriteId);
                spriteLoaded = true;
            }
        }
        else
        {
            RedrawView();
        }
        if (sprite is { } frames && monster.Distance < frames.Count)
        {
            var frame = frames[monster.Distance];
            DrawClipped(frame.Frames[0], frame.PixelWidth, frame.Height, (frame.OriginX + 3) * 8, (frame.OriginY + 3) * 8);
        }
    }

    // blit.pas:BlitTileClipped into the 11 by 11 cell view. The composite buffer's cell 2 is screen cell 3 (blit.pas:FlushView shows it one column and
    // one row in), so the origin's cell is originX + 3 and the view's top left is pixel 24. portrait.pas:LoadAnimation (113-114) masks colour 0 (ExpandPicFrames
    // transpColor 0) and then remaps colour 13 to black (gdconsts.pas:animationRemapTo), so black is clear and light magenta draws as black.
    private void DrawClipped(byte[] pixels, int width, int height, int x, int y)
    {
        const int Left = 24, Top = 24, Size = 88, Transparent = 0, Remapped = 13;
        for (var row = 0; row < height; row++)
        {
            var py = y + row;
            if (py < Top || py >= Top + Size)
            {
                continue;
            }
            for (var column = 0; column < width; column++)
            {
                var px = x + column;
                var color = pixels[row * width + column];
                if (px >= Left && px < Left + Size && color != Transparent)
                {
                    canvas.Draw([color == Remapped ? (byte)0 : color], 1, 1, px, py);
                }
            }
        }
    }

    // eclvm.pas:EclCombat (no monsters): Shop.ShopMainMenu, Temple.TempleMainMenu or Vault.PoolVault runs, and the script goes on after it.
    // Unimplemented: the picture behind the screens (A5); the exploration view stands in for it.
    // portrait.pas:LoadBigPic and DisplayBigPic (146-163): the row divider frame and the picture at cell (1, 1).
    private void ShowBigPicture(byte id)
    {
        if (session.Graphics.LoadBigPicture(id) is { } big)
        {
            new DkkFrames(session.Graphics).DrawRowDivider(canvas, session.Scene?.MoonPhases ?? [0, 0, 0]);
            canvas.Draw(big.Frames[0], big.PixelWidth, big.Height, 8, 8);
        }
        campPanel!.BigPictureShown = id != 112;
    }

    // eclvm.pas:EclClearBox (1272-1284): the frame, the party, the position line and the picture of the last PICTURE command.
    private void ClearBox()
    {
        interfaceDrawn = true;
        if (session.Scene is { } scene && interfaces is not null)
        {
            interfaces.DrawTown(canvas, session.Graphics, scene, session.Party, session.CurrentCharacter, InterfaceState.View3D, lastPicture, input.State.TraceActive);
        }
        else if (!session.IsDemo && interfaces is not null)
        {
            // eclvm.pas:1276-1281: with no map loaded (the party on the overland map) the clear still draws the frame and the party.
            interfaces.DrawTown(canvas, session.Graphics, session.PlaceScene, session.Party, session.CurrentCharacter, InterfaceState.View3D, lastPicture, input.State.TraceActive);
        }
        else if (session.IsDemo)
        {
            // eclvm.pas:1276-1278: the demo has no map, so no scene; the clear still draws the frame and the party, but not the portrait
            // or the position line.
            new DkkFrames(session.Graphics).DrawViewFrame(canvas, session.Camp.MoonPhases);
            campPanel!.DisplayParty(canvas, session.Party, session.CurrentCharacter, InterfaceState.View3D, false);
        }
    }

    // mapcurs.pas:DrawCursor (17-27): the party marker, one cell, over the overland map at the party's cell (one in from the map's corner).
    // PORT DEFECT: the source grabs the screen cell under the marker and puts it back to erase it (mapcurs.pas:29-32); the port draws the
    // map picture again and then the marker, which gives the same screen.
    // The marker is drawn opaque: gameinit.pas:227 loads it with GDConsts.pictureMode (0, gdconsts.pas:1399) as its mask flag, so blit.pas:AllocPic
    // (964) gives it no mask and Blit.BlitTileCell (480) draws it unmasked; the LightMagenta it names as transparent is never used.
    private void DrawCursor()
    {
        if (session.Graphics.Cursor is { } marker)
        {
            var (x, y) = session.Movement.WildCell;
            canvas.Draw(marker.Frames[0], marker.PixelWidth, marker.Height, (x + 1) * 8, (y + 1) * 8);
        }
    }

    // mapview.pas:DisplayMapView, overland (72-87): the map picture (112) and the party marker.
    private void DrawOverlandMap()
    {
        interfaceDrawn = true;
        ShowBigPicture(112);
        DrawCursor();
    }

    // eclvm.pas:EclCombat (955-1001) with monsters: charhlp.pas:DisplayCombatInterface, then combat.pas:CombatMain a turn at a time.
    // The combat menu is CombatControl's.
    private void StartFight(FightSession played)
    {
        fight = played;
        fightTimer = 0;
        combatView = new CombatView(session.Graphics, new DkkFrames(session.Graphics)) { Sound = PlaySound };
        combatView.Open(canvas, played, !session.Movement.Overland, session.Scene?.MoonPhases ?? [0, 0, 0]);
        // combat.pas:CreatureAction (239-266): a party member who is not quick-fighting is played by the player.
        control = new CombatControl(text!, campPanel!, new HorizontalMenuView(text!, new HorizontalMenu()), combatView, played, session.Camp.TextDelay);
        control.Attach(canvas);
        control.ViewSheet = ViewSheet;
        control.PickSpell = PickSpell;
        control.DeveloperUnlocked = options.DeveloperUnlocked;
        control.QuickFightMagic = quickFightMagic;
        control.AnnouncementClosed = () => combatView!.Open(canvas, played, !session.Movement.Overland, session.Scene?.MoonPhases ?? [0, 0, 0]);
        if (played.Leadership.Count > 0)
        {
            control.Announce(canvas, played.Leadership[0], new DkkFrames(session.Graphics), session.Scene?.MoonPhases ?? [0, 0, 0]);
        }
        cuePlayer = new CombatCuePlayer(text!, campPanel!, combatView) { TextDelay = session.Camp.TextDelay };
        control.TextDelayChanged = delay =>
        {
            session.Camp.TextDelay = delay;
            cuePlayer.TextDelay = delay;
        };
        played.Manual = control;
        player!.Hold();
    }

    // combat.pas:ManualControl, View (#10): the character sheet of the creature whose turn it is, over the party's own list; the fight takes
    // back what the sheet changed, and the combat screen is drawn again.
    // Unimplemented: Use in the sheet's Items menu (viewchar.pas:439-445 offers it in combat while canUseItem), which needs the fight's spells.
    private IEnumerable<bool> ViewSheet(RoundCreature creature)
    {
        var index = fight!.PartyIndexOf(creature);
        if (index < 0)
        {
            yield break;
        }
        var previous = session.CurrentCharacter;
        fight.PushParty();
        session.Camp.SelectMember(index);
        session.Camp.Interface = InterfaceState.InCombat;
        var viewer = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp = viewer;
        viewer.BeginView(canvas);
        while (viewer.IsOpen)
        {
            yield return true;
        }
        camp = null;
        session.Camp.Interface = InterfaceState.Camping;
        session.Camp.SelectMember(previous);
        fight.PullParty();
        combatView!.Open(canvas, fight, !session.Movement.Overland, session.Scene?.MoonPhases ?? [0, 0, 0]);
    }

    // cbtacts.pas:CastSpellCombat (1206-1207): the spell list of the creature whose turn it is, over the party's own list; the combat screen is drawn
    // again afterwards (1214).
    private IEnumerable<bool> PickSpell(DeathKnightsOfKrynn.Core.Combat.RoundCreature creature, Action<byte> picked)
    {
        var index = fight!.PartyIndexOf(creature);
        if (index < 0)
        {
            yield break;
        }
        var previous = session.CurrentCharacter;
        fight.PushParty();
        session.Camp.SelectMember(index);
        session.Camp.Interface = InterfaceState.InCombat;
        var lister = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp = lister;
        lister.BeginCombatSpell(canvas);
        while (lister.IsOpen)
        {
            yield return true;
        }
        picked(lister.CombatPickedSpell);
        camp = null;
        session.Camp.Interface = InterfaceState.Camping;
        session.Camp.SelectMember(previous);
        fight.PullParty();
        combatView!.Open(canvas, fight, !session.Movement.Overland, session.Scene?.MoonPhases ?? [0, 0, 0]);
        combatView.DrawCursor(canvas, fight, creature.X, creature.Y, 3);
    }

    private const double FightStepMilliseconds = 250;
    private const double PoseMilliseconds = 100;
    private double poseTimer;
    private CombatCuePlayer? cuePlayer;
    private readonly List<DeathKnightsOfKrynn.Core.Combat.RoundCreature> pendingPoses = [];
    private readonly Queue<DeathKnightsOfKrynn.Core.Combat.MissileFlight> flightsToPlay = new();
    private DeathKnightsOfKrynn.Core.Combat.MissileFlight? playingFlight;
    // The turn's cues, shown once its flights have flown (each flight's own cues come after it).
    private readonly List<ModernGoldBox.Core.Combat.CombatCue<DeathKnightsOfKrynn.Core.Combat.RoundCreature>> heldCues = [];
    private const double FightEndMilliseconds = 1000;
    private readonly Queue<TurnPart> partsToPlay = new();

    private void AdvanceFight(double elapsed)
    {
        control?.Advance(canvas, elapsed);
        // cbtacts.pas:CombatMoveCreature: the steps of the turn are shown first, the view following the creature.
        if (combatView!.Stepping)
        {
            combatView.AdvanceSteps(canvas, fight!, elapsed);
            if (combatView.Stepping)
            {
                return;
            }
            if (pendingPoses.Count > 0)
            {
                combatView.Posed = pendingPoses.ToList();
                pendingPoses.Clear();
                combatView.Draw(canvas, fight!);
                poseTimer = PoseMilliseconds;
            }
            return;
        }
        if (poseTimer > 0)
        {
            // cbtacts.pas:912, Delay(100): the attacker holds its second pose, then takes the first again (cbtacts.pas:956-957).
            poseTimer -= elapsed;
            if (poseTimer > 0)
            {
                return;
            }
            combatView!.Posed = [];
            combatView.Draw(canvas, fight!);
        }
        // cbtacts.pas:914-918: after the pose, the missile flies from the attacker to the defender, one after another.
        if (combatView!.Flying || flightsToPlay.Count > 0)
        {
            if (!combatView.Flying && cuePlayer!.Busy)
            {
                // What a bolt did to the creature it reached is shown before the next stretch flies.
                cuePlayer.Advance(canvas, fight!, elapsed);
                return;
            }
            if (!combatView.Flying)
            {
                playingFlight = flightsToPlay.Dequeue();
                combatView.BeginFlight(canvas, fight!, playingFlight);
            }
            if (!combatView.AdvanceFlight(canvas, fight!, elapsed))
            {
                if (playingFlight is { } done)
                {
                    cuePlayer!.Queue(done.After);
                    playingFlight = null;
                }
                if (flightsToPlay.Count == 0 && !cuePlayer!.Busy)
                {
                    combatView.Draw(canvas, fight!);
                }
            }
            return;
        }
        if (heldCues.Count > 0)
        {
            cuePlayer!.Queue(heldCues);
            heldCues.Clear();
        }
        // charhlp.pas:PrintCreatureMessage and PrintNameStringAnim: what the turn's effects said, and the flashes over the creatures.
        if (cuePlayer!.Busy)
        {
            cuePlayer.Advance(canvas, fight!, elapsed);
            return;
        }
        if (partsToPlay.Count > 0)
        {
            BeginPart(partsToPlay.Dequeue());
            return;
        }
        if (control is { Announcing: true } or { Noticing: true })
        {
            return;
        }
        fightTimer += elapsed;
        if (fightEnding)
        {
            if (fightTimer >= FightEndMilliseconds)
            {
                EndFight();
            }
            return;
        }
        if (fightTimer < FightStepMilliseconds)
        {
            return;
        }
        fightTimer = 0;
        var more = fight!.Step();
        List<TurnPart> parts = [.. fight.TakeEarlierParts(), new TurnPart(fight.TakeMoves(), fight.TakePoses(), fight.TakeFlights(), fight.TakeCues())];
        // A creature that went down keeps its icon until its fall is shown (cbtmap.pas:CreatureDowned), including while the view is redrawn.
        foreach (var cue in parts.SelectMany(part => part.Cues.Concat(part.Flights.SelectMany(flight => flight.After))))
        {
            if (cue is { Down: true, Creature: { } falling })
            {
                combatView!.Dying.Add(falling);
            }
        }
        var turnCursor = fight.TakeTurnCursor();
        foreach (var part in parts)
        {
            partsToPlay.Enqueue(part);
        }
        var first = partsToPlay.Dequeue();
        BeginPart(first);
        if (parts.Count == 1 && first.Posed.Count == 0 && control is not { InTurn: true } && !combatView!.Stepping && turnCursor is { } shown)
        {
            // combat.pas:CreatureAction (254): the turn's creature wears the cursor until the view is drawn again.
            // PORT DEFECT: combat.pas:254 puts the cursor on the creature where its turn begins, and the creature then walks off it; the port works
            // out a computer-played turn in one step, so the cursor is drawn where the turn ended, and a turn with moves shows none (the walk
            // redraws the view).
            combatView.DrawCursor(canvas, fight, shown.X, shown.Y, 2);
        }
        if (!more)
        {
            fightEnding = true;
            // combat.pas:446-448: after "no" the fight is over with no wait; the hold is for a last turn the player has had no time to see.
            if (control is { EndedByPlayer: true })
            {
                fightTimer = FightEndMilliseconds;
            }
        }
    }

    // One part of a turn: its steps, then the pose, the missiles and the messages, which AdvanceFight plays in that order.
    private void BeginPart(TurnPart part)
    {
        heldCues.AddRange(part.Cues);
        foreach (var missile in part.Flights)
        {
            flightsToPlay.Enqueue(missile);
        }
        combatView!.Ahead = [.. partsToPlay.SelectMany(later => later.Moves)];
        combatView.QueueSteps(part.Moves);
        // PORT DEFECT: cbtacts.pas:911-912 draw the pose as the attack starts, before its rolls; it is shown here once the turn's step is done.
        if (part.Posed.Count == 0)
        {
            return;
        }
        if (combatView.Stepping)
        {
            pendingPoses.AddRange(part.Posed);
        }
        else
        {
            combatView.Posed = part.Posed.ToList();
            combatView.Draw(canvas, fight!);
            poseTimer = PoseMilliseconds;
        }
    }

    private void EndFight()
    {
        fight = null;
        fightEnding = false;
        partsToPlay.Clear();
        combatView = null;
        cuePlayer = null;
        control = null;
        DrawInterface();
        player!.Release(canvas);
    }

    private void StartTown(TownKind kind, IEnumerable<Item>? stock = null)
    {
        // eclvm.pas:EclCombat (960) clears bigPictureShown.
        campPanel!.BigPictureShown = false;
        DrawInterface(kind == TownKind.Vault ? InterfaceState.InVault : InterfaceState.ShopTemple);
        camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp.TownClosed = TownClosed;
        townActive = true;
        tradingOrLooting = true;
        player!.Hold();
        camp.BeginTown(canvas, kind, stock);
    }

    // camp.pas:1304-1309 (EnterCamp) for a camp the script asked for: the camping interface with its picture, then the menu; the script waits.
    private void StartScriptCamp()
    {
        camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp.Closed = _ =>
        {
            scriptCampActive = false;
            interfaceDrawn = false;
            DrawInterface();
            player!.Release(canvas);
        };
        camp.QuitRequested = Exit;
        session.Camp.Interface = InterfaceState.Camping;
        DrawInterface(InterfaceState.Camping);
        player!.Hold();
        scriptCampActive = true;
        camp.Begin(canvas);
    }

    private void StartLoot(PostCombatEvent settled)
    {
        campPanel!.BigPictureShown = false;
        DrawInterface(InterfaceState.Loot);
        camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp.TownClosed = TownClosed;
        townActive = true;
        tradingOrLooting = true;
        player!.Hold();
        camp.BeginLoot(canvas, settled);
    }

    // chargen.pas:MainMenu: the party menu, until the player begins adventuring or leaves.
    // PORT DEFECT: saveload.pas:SaveGame also writes each party member to the roster (user addition, as the characters are what the party
    // menu has to show); the slot save records that the party menu was open, so it loads back to the party menu.
    private void StartParty(bool fromScript = false)
    {
        tradingOrLooting = false;
        DrawInterface();
        camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp.TownClosed = () => townActive = false;
        camp.LoadRequested = LoadSlot;
        camp.QuickLoadRequested = QuickLoad;
        camp.QuickSaveExists = () => File.Exists(Path.Combine(options.SaveDirectory, DkkSaveSlots.QuickName));
        camp.ExistingSlots = () => DkkSaveSlots.Existing(options.SaveDirectory);
        camp.SaveSlotRequested = letter =>
        {
            SaveParty();
            Save(DkkSaveSlots.FileName(letter), letter.ToString());
        };
        camp.BeginRequested = () => session.BeginNewGame();
        camp.ExitRequested = Exit;
        camp.MouseOn = () => input.State.MousePresent;
        camp.MouseSwitched = on =>
        {
            input.State.MousePresent = on;
            new DkkSettings(options.SaveDirectory).SaveMouse(on);
        };
        townActive = true;
        if (fromScript)
        {
            // Begin Adventuring (chargen.pas:211-235) only leaves the menu here: the game is already running.
            camp.BeginRequested = () => { };
            camp.TownClosed = () =>
            {
                townActive = false;
                camp = null;
                interfaceDrawn = false;
                DrawInterface();
                player!.Release(canvas);
            };
            player!.Hold();
        }
        camp.BeginParty(canvas);
    }

    // fixmain.pas:73-78: after the party menu, CopyProt.CopyProtection; a miss three times leaves the game (GameIo.ExitGame).
    // DECIDED: user override, developer.skipCopyProtection in appsettings.json (or --skip-copy-protection) leaves the question out.
    // The question is also asked when --party starts the game with no party menu; the source always asks after MainMenu.
    private void StartCopyProtection()
    {
        copyPending = true;
        camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp.StartJournal(canvas, new SystemRandom(), (_, passed) =>
        {
            camp = null;
            copyPending = false;
            if (passed)
            {
                DrawInterface();
            }
            else
            {
                Exit();
            }
        });
    }

    private void SaveParty()
    {
        foreach (var member in session.Party)
        {
            session.Roster?.Save(member);
        }
    }

    private void TownClosed()
    {
        townActive = false;
        tradingOrLooting = false;
        DrawInterface();
        player!.Release(canvas);
    }

    // CharHlp.DisplayNoncombatInterface, VIEW_3D: the frame, the view, the party and the position line.
    private void DrawInterface(InterfaceState? screen = null)
    {
        interfaceDrawn = true;
        var state = screen ?? (camp is { IsOpen: true } open ? open.Interface : InterfaceState.View3D);
        if (state == InterfaceState.MainMenu)
        {
            // charhlp.pas:DisplayNoncombatInterface, MAIN_MENU (1510-1511): only the window frame (layout 0), which clears what the
            // party menu's sheet and lists left; the party list is drawn by the caller.
            new DkkFrames(session.Graphics).DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, session.Camp.MoonPhases);
            return;
        }
        if (state is InterfaceState.ShopTemple or InterfaceState.InVault or InterfaceState.Loot or InterfaceState.Camping && interfaces is not null)
        {
            // charhlp.pas:DisplayNoncombatInterface, SHOP_TEMPLE, IN_VAULT, CAMPING and LOOT (1511-1545): the picture of the last PICTURE command,
            // PIC 59 for the camp or PIC 60 for the loot.
            var picture = state switch
            {
                InterfaceState.Loot => lootPicture ??= session.Graphics.LoadPicture(60),
                InterfaceState.Camping => campPicture ??= session.Graphics.LoadPicture(59),
                _ => lastPicture,
            };
            interfaces.DrawTown(canvas, session.Graphics, session.PlaceScene, session.Party, session.CurrentCharacter, state, picture, input.State.TraceActive);
        }
        else if (state == InterfaceState.View3D && session.Movement.Overland && session.Movement.WildernessOn)
        {
            // charhlp.pas:DisplayNoncombatInterface, OVERLAND: the map, with the party marker, and no party panel.
            DrawOverlandMap();
        }
        else if (session.Scene is { } scene && interfaces is not null)
        {
            interfaces.DrawView3D(canvas, session.Graphics, scene, session.Party, session.CurrentCharacter, input.State.TraceActive);
        }
    }

    // MapView.DisplayMapView and the position line, after a step or a picture.
    private void RedrawView()
    {
        if (!interfaceDrawn)
        {
            DrawInterface();
        }
        else if (session.Movement.Overland && session.Movement.WildernessOn)
        {
            // mapview.pas:DisplayMapView (DKK): the 3D view is drawn only in a dungeon or with the map pane off (wildOn <> 1); in the
            // wilderness it is the map. The party can face a diagonal there, which the 3D view cannot draw.
            DrawOverlandMap();
        }
        else if (session.Scene is { } scene && interfaces is not null)
        {
            interfaces.RedrawView(canvas, session.Graphics, scene, session.Party, session.CurrentCharacter, input.State.TraceActive);
        }
    }

    // The script has ended: the interface is there, and the map menu comes back under the last text.
    private void ScriptEnded()
    {
        if (session.Movement.Overland && session.Movement.WildernessOn && !campPending)
        {
            // explore.pas:MovePartyWilderness (66-81) and eclvm.pas:EnterCamp (1406): the overland map with the marker.
            lastPicture = null;
            DrawOverlandMap();
            if (menus is not null)
            {
                menus.Overland = true;
                menus.Open(canvas);
            }
            return;
        }
        // explore.pas:238: the map's main menu frees portraitAnimation.
        lastPicture = null;
        if (interfaceDrawn && sprite is not null)
        {
            // eclvm.pas:1783-1793: the loop goes straight to the map menu, which draws nothing, so a monster's sprite stays in the view until
            // the party moves or turns (the redraws that follow).
        }
        else if (interfaceDrawn)
        {
            RedrawView();
        }
        else
        {
            DrawInterface();
        }
        if (campPending && campPanel is not null)
        {
            // eclvm.pas:EnterCamp: the before-camp script has played; the camp menu comes next.
            campPending = false;
            camp = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
            camp.Closed = CampClosed;
            camp.QuitRequested = Exit;
            // camp.pas:1304-1309 (EnterCamp): the camping interface with its picture, then the menu.
            session.Camp.Interface = InterfaceState.Camping;
            DrawInterface(InterfaceState.Camping);
            camp.Begin(canvas);
            return;
        }
        if (menus is not null)
        {
            menus.Overland = session.Movement.Overland && session.Movement.WildernessOn;
            menus.Open(canvas);
        }
    }

    private void Settle()
    {
        var active = player?.Active ?? false;
        if (wasActive && !active)
        {
            if (session.IsDemo)
            {
                wasActive = false;
                EndDemo();
                return;
            }
            if (session.PartyDefeated)
            {
                wasActive = false;
                EndGame();
                return;
            }
            ScriptEnded();
        }
        wasActive = active;
    }

    // What ReadGameKey's Ctrl-S looks at (GDVars.soundActive = 1, the effects driver resident) and what it changes (soundMode).
    private void SyncSoundKeys()
    {
        if (sound is null)
        {
            return;
        }

        var state = input.State;
        state.SoundActive = sound.Switch.Active == ActiveSoundDriver.Effects;
        sound.Muted = state.SoundMode == DeathKnightsOfKrynn.Core.Input.SoundMode.Off;
    }

    protected override string DebugInfo => $"{input.LastClick} {input.ClickTrace} title={titleMenu is not null} intro={intro is not null}";

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        SyncSoundKeys();
        if (intro is not null)
        {
            // intro.pas:DelayOrKey (31-37): a key or a mouse button ends the wait.
            var pressed = input.Poll(keyboard, WindowPointer.GetState(), FrameBounds()).Any();
            if (intro.Advance(canvas, gameTime.ElapsedGameTime.TotalMilliseconds, pressed))
            {
                // fixmain.pas:58-63: the play-demo menu follows the introduction, with the music still playing.
                intro = null;
                canvas.Clear(0);
                titleMenu = TitleMenu.Open(canvas, text!, titleTimeout);
            }
            base.Update(gameTime);
            return;
        }
        if (titleMenu is not null)
        {
            UpdateTitleMenu(keyboard, gameTime.ElapsedGameTime.TotalMilliseconds);
            base.Update(gameTime);
            return;
        }
        if (UpdateDeveloperConsole(keyboard))
        {
            base.Update(gameTime);
            return;
        }
        if (KeyPresses.IsPressed(Keys.F5))
        {
            QuickSave();
        }
        else if (KeyPresses.IsPressed(Keys.F7))
        {
            QuickLoad();
        }
        if (menus is not null && text is not null && player is not null)
        {
            // eclvm.pas:564-574 and textrend.pas:323: a story text is written a character at a time, textDelay x 3 milliseconds apart.
            player.TextDelay = session.TextDelay;
            if (pendingPartyMenu)
            {
                pendingPartyMenu = false;
                StartParty();
            }
            if (session.Opening is { } begun)
            {
                // Begin Adventuring (chargen.pas:211-235) made the new game's script.
                pendingOpening = begun;
                session.Opening = null;
            }
            if (pendingOpening is not null && !copyChecked && !session.IsDemo)
            {
                copyChecked = true;
                if (!options.SkipCopyProtection)
                {
                    StartCopyProtection();
                }
            }
            if (pendingOpening is { } opening && !copyPending)
            {
                pendingOpening = null;
                wasActive = true;
                if (!session.IsDemo)
                {
                    // fixmain.pas:81-86: after the party menu (and the copy protection) the view frame and the party are drawn over the menu's
                    // screen before the game loop begins.
                    camp = null;
                    townActive = false;
                    ClearBox();
                }
                player.Start(canvas, opening);
                Settle();
            }
            else if (!wasActive && !interfaceDrawn && !townActive)
            {
                // A game loaded with no script to play.
                DrawInterface();
                menus.Open(canvas);
            }
            if (noticePause is not null && noticePause.Advance(canvas, gameTime.ElapsedGameTime.TotalMilliseconds))
            {
                menus.Open(canvas);
            }
            if (fight is not null)
            {
                AdvanceFight(gameTime.ElapsedGameTime.TotalMilliseconds);
            }
            else
            {
                player.Advance(canvas, gameTime.ElapsedGameTime.TotalMilliseconds);
            }
            if (camp is { IsOpen: true } open)
            {
                open.TraceActive = input.State.TraceActive;
                open.Advance(canvas, gameTime.ElapsedGameTime.TotalMilliseconds);
                if (open.RedrawRequested)
                {
                    // CharHlp.DisplayNoncombatInterface after the spell menus (in a fight, the combat interface).
                    if (fight is not null)
                    {
                        combatView!.Open(canvas, fight, !session.Movement.Overland, session.Scene?.MoonPhases ?? [0, 0, 0]);
                    }
                    else
                    {
                        DrawInterface();
                    }
                    open.InterfaceRedrawn(canvas);
                }
            }
            Settle();
            foreach (var press in input.Poll(keyboard, WindowPointer.GetState(), FrameBounds()))
            {
                if (session.IsDemo)
                {
                    // gameio.pas:126: in the demo the computer plays, so no key reaches a menu.
                    continue;
                }
                if (fight is not null && camp is { IsOpen: true } sheet)
                {
                    // The character sheet of the combat menu's View.
                    if (press.IsClick)
                    {
                        sheet.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, new MenuClickContext { Interface = InterfaceState.InCombat });
                    }
                    else
                    {
                        sheet.PressKey(canvas, press.Key, press.Extended);
                    }
                    continue;
                }
                if (fight is not null)
                {
                    // The player's keys go to the combat menu; the next frame plays on from the answer. A click does nothing yet.
                    var computerTurn = control is not ({ InTurn: true } or { Announcing: true } or { Paging: true });
                    if (computerTurn && !fightEnding && !press.IsClick && press.Key == '2')
                    {
                        // combatai.pas:CheckKeystroke: Alt-M, or a plain '2' (the source defect noted at CombatControl.ToggleMagic).
                        control?.ToggleMagic(canvas);
                    }
                    else if (computerTurn && !press.IsClick && press.Key == ' ' && !press.Extended)
                    {
                        // combatai.pas:CheckKeystroke: the space bar while the computer plays gives the party back to the player.
                        fight.State.ReleaseRequested = true;
                    }
                    else if (!fightEnding && control is { Waiting: true })
                    {
                        if (press.IsClick)
                        {
                            control.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value);
                        }
                        else
                        {
                            control.PressKey(canvas, press.Key, press.Extended);
                        }
                        fightTimer = FightStepMilliseconds;
                    }
                    continue;
                }
                if (explorationOverlay && camp is { IsOpen: true } overlay)
                {
                    if (press.IsClick)
                    {
                        overlay.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, new MenuClickContext { Interface = InterfaceState.View3D });
                    }
                    else
                    {
                        overlay.PressKey(canvas, press.Key, press.Extended);
                    }
                    continue;
                }
                if (townActive && camp is { IsOpen: true } town)
                {
                    if (press.IsClick)
                    {
                        town.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, new MenuClickContext { Interface = town.Interface });
                    }
                    else
                    {
                        town.PressKey(canvas, press.Key, press.Extended);
                    }
                    Settle();
                    continue;
                }
                if (player.Active && !scriptCampActive)
                {
                    if (press.IsClick)
                    {
                        player.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value);
                    }
                    else
                    {
                        player.PressKey(canvas, press.Key, press.Extended);
                    }
                    Settle();
                    continue;
                }
                if (camp is { IsOpen: true })
                {
                    var answer = press.IsClick
                        ? camp.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, new MenuClickContext { Interface = InterfaceState.Camping })
                        : camp.PressKey(canvas, press.Key, press.Extended);
                    if (answer is { } chosen)
                    {
                        ApplyCamp(camp, chosen);
                    }
                    continue;
                }
                if (press.Key == '\u001b' && !press.Extended && !press.IsClick && !menus.ExtendedMode)
                {
                    // Escape in the main menu leaves the game; the original's Escape there does nothing.
                    Exit();
                    break;
                }
                if (noticePause is { IsWaiting: true })
                {
                    continue;
                }
                var command = press.IsClick
                    ? menus.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, text)
                    : menus.PressKey(canvas, press.Key, press.Extended, text);
                if (command is { } move)
                {
                    // explore.pas:213: MapMainMenu clears the message window when a script wrote in it.
                    if (!player.BottomClear)
                    {
                        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                        player.BottomClear = true;
                    }
                    wasActive = true;
                    Apply(move);
                    if (explorationOverlay)
                    {
                        // Cast and View start no script: Settle would take the missing script for one that ended and draw the 3D view and
                        // the party over the sheet just opened. The overlay draws the interface again when it closes.
                        wasActive = false;
                        continue;
                    }
                    Settle();
                }
            }
        }
        base.Update(gameTime);
    }

    // Where the party stands: its cell on the overland map, else on the 3D map.
    private (int, int) Position() =>
        session.Movement.Overland ? session.Movement.WildCell : session.Scene is { } scene ? (scene.X, scene.Y) : (-1, -1);

    private void Apply(ExplorationCommand command)
    {
        if (command is ExplorationCommand.MoveForward or ExplorationCommand.TurnLeft or ExplorationCommand.TurnRight
            or ExplorationCommand.TurnAround or ExplorationCommand.Look)
        {
            // The view is drawn again for these, which takes a monster's sprite off it (see ScriptEnded).
            monsterPictureShown = false;
            spriteLoaded = false;
            sprite = null;
        }
        switch (command)
        {
            case ExplorationCommand.MoveForward:
                var before = Position();
                session.Step();
                if (Position() != before)
                {
                    // explore.pas:48 and 152 and 160: a step sounds as the party moves.
                    PlaySound(SoundCommands.Step);
                }
                break;
            case ExplorationCommand.TurnLeft:
                session.Movement.TurnLeft();
                PlaySound(SoundCommands.Step);
                break;
            case ExplorationCommand.TurnRight:
                session.Movement.TurnRight();
                PlaySound(SoundCommands.Step);
                break;
            case ExplorationCommand.TurnAround:
                session.Movement.TurnAround();
                break;
            case ExplorationCommand.ToggleSearch:
                session.ToggleSearch();
                break;
            case ExplorationCommand.Look:
                session.Look();
                break;
            case ExplorationCommand.StepOverland:
                var from = Position();
                session.StepOverland(menus!.OverlandDirection);
                if (Position() != from)
                {
                    // explore.pas:152-153 (the overland step): a move sounds once the party's cell changed.
                    PlaySound(SoundCommands.Step);
                }
                break;
            case ExplorationCommand.Cast:
                // explore.pas:114: only a member who is Okay casts.
                if (session.Party.Count > session.CurrentCharacter && session.CurrentCharacter >= 0
                    && session.Party[session.CurrentCharacter].Status == ModernGoldBox.Core.Characters.CreatureStatus.Okay)
                {
                    OpenExplorationOverlay(cast: true);
                }
                break;
            case ExplorationCommand.View:
                OpenExplorationOverlay(cast: false);
                break;
            case ExplorationCommand.Area:
                if (session.ToggleAutomap())
                {
                    // explore.pas:112: Display3DMapView draws the automap or the 3D view.
                    DrawInterface();
                }
                else
                {
                    // explore.pas:108-113: PrintAndPause(notHere, Yellow, Black); the menu comes back when the pause ends.
                    notice.PrintAndPause(canvas, NotHere, 14, 0);
                }
                break;
            case ExplorationCommand.SelectMember:
                // explore.pas:130-134: DisplayRoster off, SelectAdjacentCharacter, DisplayRoster on, PrintMiscInfo (the interface draws the roster).
                session.Camp.SelectAdjacent(menus!.MemberKey);
                DrawInterface();
                break;
            case ExplorationCommand.Encamp:
                // eclvm.pas:EnterCamp (1389-1405): the before-camp script, then the camp menu.
                campPending = true;
                session.EnterCamp();
                break;
        }
    }

    private bool explorationOverlay;

    // gdconsts.pas:notHere.
    private const string NotHere = "not here";

    private MessagePause? noticePause;

    private MessagePause notice => noticePause ??= new MessagePause(text!);

    // explore.pas:114-115: Cast (camp.pas:NoncombatCastMenu) and View (viewchar.pas:ViewCharMenu) from the exploration menu, over the 3D view
    // without the camp menu; the interface is drawn again and the menu comes back when they close.
    private void OpenExplorationOverlay(bool cast)
    {
        var viewer = new CampMenu(text!, new HorizontalMenuView(text!, new HorizontalMenu()), campPanel!, session.Camp, new DkkFrames(session.Graphics), session.Graphics);
        camp = viewer;
        explorationOverlay = true;
        session.Camp.Interface = InterfaceState.View3D;
        void Closed()
        {
            camp = null;
            explorationOverlay = false;
            DrawInterface();
            menus!.Open(canvas);
        }
        if (cast)
        {
            viewer.CastClosed = Closed;
            viewer.BeginCast(canvas);
        }
        else
        {
            viewer.ViewClosed = Closed;
            viewer.BeginView(canvas);
        }
    }

    // eclvm.pas:EnterCamp (1393-1405): after the camp the interface is drawn again; an interrupted rest runs the camp-interrupted script first.
    private void CampClosed(bool interrupted)
    {
        interfaceDrawn = false;
        if (!interrupted)
        {
            wasActive = false;
            ScriptEnded();
            return;
        }
        wasActive = true;
        DrawInterface();
        session.AfterCamp();
        Settle();
    }

    // camp.pas:CampMainMenu, 1327-1347.
    // PORT DEFECT: camp.pas:1332-1336 ask the rule-book question (RuleBookCheck, camp.pas:98) every tenth save; the developer setting
    // skipSaveRuleBookCheck (as in Champions of Krynn, camp.pas:1161-1166 there) leaves it out, which the source has no way to do.
    private void ApplyCamp(CampMenu menu, CampAnswer answer)
    {
        switch (answer.Choice)
        {
            case CampChoice.Save:
                // camp.pas:1332-1340: the tenth save asks the rule book question first; three wrong answers leave the game.
                if (session.CountSave() && !options.SkipSaveRuleBookCheck)
                {
                    menu.StartRuleBook(canvas, new SystemRandom(), (_, passed) =>
                    {
                        if (passed)
                        {
                            AskSlotAndSave(menu);
                        }
                        else
                        {
                            Exit();
                        }
                    }, abandoned: _ => menu.Reopen(canvas));
                    break;
                }
                AskSlotAndSave(menu);
                break;
            case CampChoice.QuitYes:
                Exit();
                break;
            case CampChoice.Exit:
                menu.Close(canvas, false);
                break;
            default:
                menu.Reopen(canvas);
                break;
        }
    }

    // saveload.pas:SaveGame: the slot menu, then the save; Escape goes back to the camp menu.
    private void AskSlotAndSave(CampMenu menu)
    {
        menu.ExistingSlots = () => DkkSaveSlots.Existing(options.SaveDirectory);
        menu.BeginSlotSave(canvas, letter =>
        {
            if (letter is not { } slot)
            {
                menu.Reopen(canvas);
                return;
            }
            Save(DkkSaveSlots.FileName(slot), slot.ToString());
            menu.AskQuit(canvas);
        });
    }

    /// <summary>F5: the quick save, outside the slots.</summary>
    private void QuickSave() => Save(DkkSaveSlots.QuickName, DkkVaultStore.QuickKey);

    /// <summary>F7: continues from the quick save.</summary>
    private void QuickLoad() => Load(DkkSaveSlots.QuickName);

    private void LoadSlot(char letter) => Load(DkkSaveSlots.FileName(letter));

    // saveload.pas:SaveGame (836-967): the game under the slot's letter, and the vault that goes with it.
    private void Save(string fileName, string vaultKey)
    {
        try
        {
            Directory.CreateDirectory(options.SaveDirectory);
            var path = Path.Combine(options.SaveDirectory, fileName);
            File.WriteAllBytes(path, new DkkGameSaveCodec().Write(session.ToSave()));
            session.CommitVault(vaultKey);
            Console.WriteLine($"Saved the game to {path}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the game: {exception.Message}");
        }
    }

    private void Load(string fileName)
    {
        var path = Path.Combine(options.SaveDirectory, fileName);
        try
        {
            player?.Cancel();
            Attach(DeathKnightsOfKrynnApp.Start(contentDirectory, options with { LoadPath = path }, quickFightMagic));
            wasActive = false;
            camp = null;
            townActive = false;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"Could not load the game: {exception.Message}");
        }
    }

    // The backtick opens and closes the console; the game stands still while it is open.
    private bool UpdateDeveloperConsole(KeyboardState keyboard)
    {
        if (developerConsole is null)
        {
            return false;
        }
        var wasOpen = developerConsole.IsOpen;
        if (KeyPresses.IsPressed(MonoGameDeveloperConsole.ToggleKey))
        {
            if (wasOpen)
            {
                developerConsole.Close();
            }
            else
            {
                developerConsole.Open(keyboard);
                return true;
            }
        }
        else if (wasOpen)
        {
            developerConsole.Update(keyboard);
        }
        if (!wasOpen)
        {
            return false;
        }
        if (!developerConsole.IsOpen)
        {
            // Keys still held (Escape, the backtick) are not the game's.
            input.Reset(keyboard, WindowPointer.GetState());
            // The exploration screen's party list shows what the commands changed; the other screens are drawn again as they are used.
            if (developerSession!.ChangeCount != developerChanges && camp is null && fight is null && interfaceDrawn)
            {
                campPanel!.DisplayParty(canvas, session.Party, session.CurrentCharacter, InterfaceState.View3D, false);
            }
            developerChanges = developerSession.ChangeCount;
        }
        return true;
    }

    private DeveloperCommandResult RunDeveloperCommand(string line) =>
        session.IsDemo || fight is not null || (townActive && tradingOrLooting)
            ? DeveloperCommandResult.Failure("Commands work in the party menu, exploring and camp.")
            : new DeathKnightsDeveloperCommandExecutor(session.DeveloperContext).Execute(line);

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        texture ??= new Texture2D(GraphicsDevice, canvas.Width, canvas.Height);
        for (var index = 0; index < colors.Length; index++)
        {
            colors[index] = EgaPalette.Color(canvas.Pixels[index]);
        }
        DrawMouseCursor();
        texture.SetData(colors);
        spriteBatch.Draw(texture, Vector2.Zero, Color.White);
        developerConsole?.Draw(spriteBatch, Screen);
    }

    // gameinit.pas:64-78: with a mouse the game shows its own arrow (DkkMouseCursor) over the screen; the system pointer is hidden while it
    // is over the game's frame and shown again outside it, in the border around a scaled frame.
    // PORT DEFECT: the source hides the pointer while it redraws (Mouse.HideMouse in blit.pas and border.pas) and the driver redraws it
    // when it moves; here it is drawn on top of every frame, so it never flickers or leaves a trace.
    // chargen.pas:2097-2101 and 2136-2137: with the mouse turned off (Initialize Mouse/Joystick) the arrow is hidden (Mouse.HideMouse),
    // and the system pointer stays hidden over the frame, so no pointer shows over the game.
    private void DrawMouseCursor()
    {
        var (frameX, frameY, frameWidth, frameHeight) = FrameBounds();
        var mouse = WindowPointer.GetState();
        var inside = frameWidth > 0 && frameHeight > 0
            && mouse.X >= frameX && mouse.X < frameX + frameWidth && mouse.Y >= frameY && mouse.Y < frameY + frameHeight;
        IsMouseVisible = !inside;
        if (!inside || !input.State.MousePresent)
        {
            return;
        }
        var cursor = DkkMouseCursor.Arrow;
        var left = ((mouse.X - frameX) * canvas.Width / frameWidth) - cursor.HotX;
        var top = ((mouse.Y - frameY) * canvas.Height / frameHeight) - cursor.HotY;
        for (var row = 0; row < MouseCursorMask.Size; row++)
        {
            var y = top + row;
            if (y < 0 || y >= canvas.Height)
            {
                continue;
            }
            for (var column = 0; column < MouseCursorMask.Size; column++)
            {
                var x = left + column;
                if (x < 0 || x >= canvas.Width || !cursor.Covers(column, row))
                {
                    continue;
                }
                var at = (y * canvas.Width) + x;
                colors[at] = EgaPalette.Color(cursor.Apply(column, row, canvas.Pixels[at], 15));
            }
        }
    }

    protected override void UnloadContent()
    {
        sound?.Dispose();
        sound = null;
        texture?.Dispose();
        base.UnloadContent();
    }

    private static byte[]? LoadFont(string contentDirectory)
    {
        var path = Path.Combine(contentDirectory, "8X8D1.DAX");
        return File.Exists(path) ? new GameFontCodec().Read(File.ReadAllBytes(path)) : null;
    }
}
