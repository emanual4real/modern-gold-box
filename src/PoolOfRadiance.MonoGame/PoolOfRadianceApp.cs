using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Presentation;

namespace PoolOfRadiance.MonoGame;

/// <summary>Starts Pool of Radiance from its content directory.</summary>
public static class PoolOfRadianceApp
{
    private const long MaximumArchiveBytes = 4 * 1024 * 1024;

    // The new game is in tile set 3 (OVL16.PAS:187), and New Phlan is map block 0 with wall block 0 (ECL3 block 0).
    private const int NewGameTileSet = 3;

    /// <param name="skipIntro">A testing aid, not source behavior: no title pictures or credits.</param>
    public static void Run(string contentDirectory, string saveDirectory, bool skipIntro = false)
    {
        byte[] Read(string name) => BoundedFile.Read(Path.Combine(contentDirectory, name), MaximumArchiveBytes);

        var graphics = new PoolOfRadianceGraphics(Read);
        graphics.LoadWallSet(NewGameTileSet, 0, 1);
        var font = new GameFontCodec().Read(Read("8X8D1.DAX"));
        var text = new CanvasText(font);
        var map = new DaxGeoMapCodec().Read(Read($"GEO{NewGameTileSet}.DAX"), 0);
        var exploration = new PartyExploration((column, row, facing) => map.BarrierType(column, row, (MapFacing)facing));
        var front = new PoolOfRadianceFrontEnd(
            new SystemRandom(), graphics, text, new PoolCharacterFiles(saveDirectory),
            new BaseItemFileReader().Read(Read("ITEMS")), new PoolGameSaves(saveDirectory), exploration);
        using var game = new PoolOfRadianceGame(
            font,
            skipIntro ? null : PoolOfRadianceTitle.Create(graphics, text),
            front,
            () => new ExplorationScreen(graphics, text, map, front.Party, exploration));
        game.Run();
    }

    private sealed class PoolOfRadianceGame(
        byte[] font, TitleSequence? title, PoolOfRadianceFrontEnd front, Func<ExplorationScreen> explore)
        : GoldBoxHost("Pool of Radiance", "por", font)
    {
        private readonly CanvasLayer layer = new();
        private readonly Queue<char> typed = new();
        private ExplorationScreen? screen;
        private TitleSequence? title = title;
        private bool started;

        protected override void Initialize()
        {
            // A typed line takes characters; menus take keys.
            Window.TextInput += (_, e) =>
            {
                if (title is null && screen is null && front.TakesText)
                {
                    typed.Enqueue(e.Character);
                }
            };
            base.Initialize();
        }

        protected override void Update(GameTime gameTime)
        {
            var keyboard = Keyboard.GetState();
            UpdateKeys(keyboard);
            var pressed = keyboard.GetPressedKeys().Where(KeyPresses.IsPressed)
                .Where(key => key is < Keys.F1 or > Keys.F24)
                .ToArray();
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
                if (title.Advance(canvas, elapsed, pressed.Length > 0))
                {
                    title = null;
                    front.Start(canvas);
                }
            }
            else if (screen is null || front.Camping)
            {
                if (front.TakesText)
                {
                    while (typed.TryDequeue(out var character))
                    {
                        front.PressKey(canvas, character, extended: false);
                    }
                }
                else
                {
                    typed.Clear();
                    foreach (var key in pressed)
                    {
                        if (Translate(key) is { } input)
                        {
                            front.PressKey(canvas, input.Key, input.Extended);
                        }
                    }
                }
                front.Advance(canvas, elapsed);
                if (front.Exited)
                {
                    Exit();
                }
                else if (front.Begun && !front.Camping)
                {
                    screen ??= explore();
                    screen.Draw(canvas);
                }
            }
            else
            {
                foreach (var key in pressed)
                {
                    if (Translate(key) is { } input)
                    {
                        screen.PressKey(canvas, input.Key, input.Extended);
                    }
                    if (screen.CampRequested)
                    {
                        screen.CampRequested = false;
                        front.Encamp(canvas, screen);
                        break;
                    }
                }
                screen.Advance(canvas, elapsed);
            }
            base.Update(gameTime);
        }

        // Keys as the original reads them: an arrow is its DOS scan code.
        // Unimplemented: the mouse (decision D1) and the step and bump sounds (phase 6).
        private static (char Key, bool Extended)? Translate(Keys key) => key switch
        {
            Keys.Up => ((char)72, true),
            Keys.Down => ((char)80, true),
            Keys.Left => ((char)75, true),
            Keys.Right => ((char)77, true),
            Keys.Enter => ((char)13, false),
            Keys.Escape => ((char)27, false),
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0)), false),
            >= Keys.A and <= Keys.Z => ((char)('A' + (key - Keys.A)), false),
            _ => null,
        };

        protected override void DrawFrame(SpriteBatch spriteBatch) =>
            layer.DrawRegion(GraphicsDevice, spriteBatch, 0, 0, layer.Canvas.Width, layer.Canvas.Height);

        protected override void UnloadContent()
        {
            layer.Dispose();
            base.UnloadContent();
        }
    }
}
