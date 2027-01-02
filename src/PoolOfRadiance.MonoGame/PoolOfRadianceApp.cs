using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Emulation.Audio.Effects;
using ModernGoldBox.Formats;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Developer;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Items;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Formats.Scripting;
using PoolOfRadiance.Presentation;

namespace PoolOfRadiance.MonoGame;

/// <summary>Starts Pool of Radiance from its content directory.</summary>
public static class PoolOfRadianceApp
{
    private const long MaximumArchiveBytes = 4 * 1024 * 1024;

    // The new game is in tile set 3 (OVL16.PAS:187), and New Phlan is map block 0 with wall block 0 (ECL3 block 0).
    private const int NewGameTileSet = 3;

    /// <param name="sound">The device of the sound effects, or Off.</param>
    /// <param name="skipIntro">A testing aid, not source behavior: no title pictures or credits.</param>
    /// <param name="developerUnlocked">Developer mode: the console, the Alt-X victory cheat and the 'J' training cheat.</param>
    public static void Run(string contentDirectory, string saveDirectory, bool skipIntro = false, bool developerUnlocked = false,
        SoundMode sound = SoundMode.PcSpeaker)
    {
        byte[] Read(string name) => BoundedFile.Read(Path.Combine(contentDirectory, name), MaximumArchiveBytes);

        var graphics = new PoolOfRadianceGraphics(Read);
        graphics.LoadWallSet(NewGameTileSet, 0, 1);
        var font = new GameFontCodec().Read(Read("8X8D1.DAX"));
        var text = new CanvasText(font);
        var geo = new DaxGeoMapCodec();
        var map = geo.Read(Read($"GEO{NewGameTileSet}.DAX"), 0);
        var exploration = new PartyExploration((column, row, facing) => map.BarrierType(column, row, (MapFacing)facing));
        // ECL3 block 0 is New Phlan's script.
        var scripts = new PoolScriptMachine(new SystemRandom());
        var archives = new DaxArchiveCodec();
        scripts.Blocks = (tileSet, number) =>
            archives.TryGetEntry(archives.Read(Read($"ECL{tileSet}.DAX")), number)?.Data.ToArray();
        var baseItems = new BaseItemFileReader().Read(Read("ITEMS"));
        scripts.ItemBlocks = (tileSet, number) =>
            archives.TryGetEntry(archives.Read(Read($"ITEM{tileSet}.DAX")), number) is { } entry
                ? PoolItemBlock.Read(entry.Data.ToArray(), baseItems)
                : null;
        scripts.Monsters = (tileSet, number) =>
        {
            byte[] Block(string kind) => File.Exists(Path.Combine(contentDirectory, $"MON{tileSet}{kind}.DAX")) &&
                archives.TryGetEntry(archives.Read(Read($"MON{tileSet}{kind}.DAX")), number) is { } entry
                    ? entry.Data.ToArray()
                    : [];
            var record = Block("CHA");
            return record.Length == 0
                ? null
                : PoolMonsterRecord.Read(record, Block("ITM"), Block("SPC"), baseItems);
        };
        // The developer console's item templates: the records of every tile set's item blocks, in order.
        var templates = developerUnlocked
            ? Enumerable.Range(1, 8)
                .Select(tileSet => $"ITEM{tileSet}.DAX")
                .Where(name => File.Exists(Path.Combine(contentDirectory, name)))
                .SelectMany(name => archives.Read(Read(name)).Entries)
                .SelectMany(entry => PoolItemBlock.Read(entry.Data.ToArray(), baseItems))
                .ToList()
            : [];
        using var sounds = new PoolSoundEffects(sound);
        // OVL03.PAS:2053-2057.
        scripts.PlaySound = sounds.Play;
        scripts.Load(scripts.Blocks(NewGameTileSet, 0) ?? throw new InvalidDataException("New Phlan's script is missing."));
        var front = new PoolOfRadianceFrontEnd(
            new SystemRandom(), graphics, text, new PoolCharacterFiles(saveDirectory),
            baseItems, new PoolGameSaves(saveDirectory), exploration, scripts)
        {
            DeveloperUnlocked = developerUnlocked,
            Templates = templates,
        };
        using var game = new PoolOfRadianceGame(
            font,
            skipIntro ? null : PoolOfRadianceTitle.Create(graphics, text),
            front,
            // The party walks on the map the scripts last loaded.
            () => new ExplorationScreen(graphics, text, map, front.Party, exploration, scripts, () => front.GameSpeed,
                (tileSet, block) => map = geo.Read(Read($"GEO{tileSet}.DAX"), block), baseItems,
                explored: front.Explored)
            {
                SpeedChanged = speed => front.GameSpeed = speed,
                DeveloperUnlocked = developerUnlocked,
                Sound = sounds.Play,
                BattleSound = sounds.PlayInFight,
            },
            sounds,
            new GamePointer(new MouseSettings(saveDirectory, "por-settings.json")),
            developerUnlocked);
        game.Run();
    }

    private sealed class PoolOfRadianceGame(
        byte[] font, TitleSequence? title, PoolOfRadianceFrontEnd front, Func<ExplorationScreen> explore,
        PoolSoundEffects sounds, GamePointer pointer,
        bool developerUnlocked)
        : GoldBoxHost("Pool of Radiance", "por", font)
    {
        private readonly MouseButtons buttons = new();
        private readonly CanvasLayer layer = new();
        private readonly Queue<char> typed = new();
        private ExplorationScreen? screen;
        private DeveloperConsole? developerSession;
        private MonoGameDeveloperConsole? developerConsole;
        private TitleSequence? title = title;
        private bool started;

        // The party menu has the keyboard before play, and in camp, a shop, a temple or a training hall.
        private bool InFront => screen is null || front.Camping || front.Visiting || front.InHall || front.Viewing;

        private bool TakesText => title is null && (InFront ? front.TakesText : screen!.TakesText);

        // The keys of this frame: a typed line reads the window's text and its editing keys, anything else the menu keys.
        private IEnumerable<(char Character, bool Extended)> Keystrokes(bool takesText, Keys[] pressed)
        {
            if (!takesText)
            {
                typed.Clear();
                foreach (var key in pressed)
                {
                    if (MenuKeys.Of(key) is { } input)
                    {
                        yield return input;
                    }
                }
                yield break;
            }
            while (typed.TryDequeue(out var character))
            {
                yield return (character, false);
            }
            if (MenuKeys.OfTypedLine(pressed.Contains) is { } edit)
            {
                yield return edit;
            }
        }

        protected override void Initialize()
        {
            // A typed line takes characters; menus take keys.
            if (developerUnlocked)
            {
                developerSession = new DeveloperConsole(line =>
                    front.RunDeveloperCommand(line, title is not null || screen?.BattleShown == true && !InFront));
                developerConsole = new MonoGameDeveloperConsole(developerSession);
            }

            Window.TextInput += (sender, e) =>
            {
                if (developerConsole is { IsOpen: true })
                {
                    developerConsole.OnTextInput(sender, e);
                }
                else if (TakesText && !char.IsControl(e.Character) &&
                    (developerConsole is null || e.Character is not ('`' or '~')))
                {
                    typed.Enqueue(e.Character);
                }
            };
            front.MouseOn = () => pointer.On;
            front.MouseSwitched = pointer.Switch;
            base.Initialize();
        }

        protected override void Update(GameTime gameTime)
        {
            var keyboard = Keyboard.GetState();
            UpdateKeys(keyboard);
            if (title is null && UpdateDeveloperConsole(keyboard))
            {
                base.Update(gameTime);
                return;
            }

            var pressed = keyboard.GetPressedKeys().Where(KeyPresses.IsPressed)
                .Where(key => key is < Keys.F1 or > Keys.F24)
                .ToArray();
            // RES04.PAS:ReadGameKey (44-66): Ctrl-S stops the sound, and a second one brings it back.
            if (pressed.Contains(Keys.S) && (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl)))
            {
                sounds.TogglePause();
                pressed = [.. pressed.Where(key => key != Keys.S)];
                typed.Clear();
            }
            var mouse = pointer.GetState();
            var button = buttons.Pressed(mouse);
            // The right button is Escape.
            var click = button == 1 ? buttons.Cell(mouse, FrameBounds()) : null;
            var escape = button == 2;
            var canvas = layer.Canvas;
            var elapsed = gameTime.ElapsedGameTime.TotalMilliseconds;
            if (!started)
            {
                started = true;
                if (title is null)
                {
                    front.Start(canvas);
                }
                else
                {
                    title.Start(canvas);
                }
            }
            else if (title is not null)
            {
                if (title.Advance(canvas, elapsed, pressed.Length > 0 || button != 0))
                {
                    title = null;
                    front.Start(canvas);
                }
            }
            else if (InFront)
            {
                foreach (var (character, extended) in Keystrokes(front.TakesText, pressed))
                {
                    front.PressKey(canvas, character, extended);
                }
                if (escape)
                {
                    front.PressKey(canvas, '\u001b', false);
                }
                if (click is var (column, row))
                {
                    front.PressClick(canvas, column, row);
                }
                front.Advance(canvas, elapsed);
                if (front.Exited)
                {
                    Exit();
                }
                else if (front.Begun && !front.Camping && !front.Visiting && !front.InHall && !front.Viewing)
                {
                    if (screen is null || front.AreaReplaced)
                    {
                        front.AreaRebuilt();
                        canvas.Clear();
                        screen = explore();
                        screen.Start(canvas);
                    }
                    else if (screen.VisitRequested is not null || screen.TrainingRequested is not null ||
                        screen.TreasureRequested)
                    {
                        screen.EndVisit(canvas);
                    }
                    else
                    {
                        screen.Draw(canvas);
                        if (front.TakeCampInterrupted())
                        {
                            screen.CampInterrupted(canvas);
                        }
                    }
                }
            }
            else
            {
                // A fight's Alt commands come as extended keys.
                var keys = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)
                    ? MenuKeys.OfAlt(pressed.Contains) is { } command ? [command] : []
                    : Keystrokes(screen!.TakesText, pressed).ToList();
                if (escape)
                {
                    keys.Add(('\u001b', false));
                }
                if (click is var (column, row))
                {
                    screen.PressClick(canvas, column, row);
                }
                foreach (var (character, extended) in keys)
                {
                    screen.PressKey(canvas, character, extended);
                    if (screen.CampRequested || screen.VisitRequested is not null || screen.TrainingRequested is not null ||
                        screen.TreasureRequested || screen.ViewRequested || screen.CastRequested)
                    {
                        break;
                    }
                }
                screen.Advance(canvas, elapsed);
                // OVL03.PAS:2384 and POOL.PAS:66-67: the game ends with a destroyed party.
                if (screen.PartyLost)
                {
                    Exit();
                }
                else if (screen.CampRequested && screen.ReadyToCamp(canvas))
                {
                    screen.CampRequested = false;
                    front.Encamp(canvas, screen);
                }
                else if (screen.CastRequested)
                {
                    screen.CastRequested = false;
                    front.Cast(canvas);
                }
                else if (screen.ViewRequested)
                {
                    screen.ViewRequested = false;
                    front.View(canvas, screen.BattleShown, screen.ViewUse, screen.ViewItemsFirst, screen);
                }
                else if (screen.VisitRequested is { } visit)
                {
                    front.Visit(canvas, screen, visit);
                }
                else if (screen.TreasureRequested)
                {
                    front.FindTreasure(canvas, screen, screen.BattleResult);
                }
                else if (screen.TrainingRequested is { } classes)
                {
                    front.VisitHall(canvas, classes);
                }
            }
            base.Update(gameTime);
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

            if (wasOpen && !developerConsole.IsOpen)
            {
                // Nothing typed at the console reaches the game.
                typed.Clear();
            }

            return wasOpen;
        }

        protected override void DrawFrame(SpriteBatch spriteBatch)
        {
            layer.DrawRegion(GraphicsDevice, spriteBatch, 0, 0, layer.Canvas.Width, layer.Canvas.Height);
            DrawPointer(spriteBatch, pointer.On);
            developerConsole?.Draw(spriteBatch, Screen);
        }

        protected override void UnloadContent()
        {
            layer.Dispose();
            base.UnloadContent();
        }
    }
}
