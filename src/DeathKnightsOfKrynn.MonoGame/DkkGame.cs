using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Saves;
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
    private DkkSession session;
    private readonly IndexedCanvas canvas = new(DkkViewRenderer.ScreenWidth, DkkViewRenderer.ScreenHeight);
    private readonly DkkViewRenderer renderer = new();
    private readonly Color[] colors = new Color[DkkViewRenderer.ScreenWidth * DkkViewRenderer.ScreenHeight];
    private Texture2D? texture;
    private readonly CanvasText? text;
    private readonly ExplorationMenus? menus;
    private readonly Queue<char> typed = new();

    private readonly string contentDirectory;

    public DkkGame(string contentDirectory, DkkOptions options, DkkSession session)
        : base("Death Knights of Krynn", "death-knights-of-krynn", LoadFont(contentDirectory))
    {
        this.contentDirectory = contentDirectory;
        this.options = options;
        this.session = session;
        if (LoadFont(contentDirectory) is { } font)
        {
            text = new CanvasText(font);
            menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
        }
        Window.TextInput += (_, e) =>
        {
            // Typed characters only; Enter, Backspace and Escape come from the key presses.
            if (e.Character >= ' ' && e.Character < 127)
            {
                typed.Enqueue(e.Character);
            }
        };
    }

    // The screen keeps what is drawn, as the original's does: the scene is drawn again when the party moves or the game loads, and
    // menus and messages are drawn over it.
    private bool redraw = true;

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        if (KeyPresses.IsPressed(Keys.F5))
        {
            Save();
        }
        else if (KeyPresses.IsPressed(Keys.F7))
        {
            Load();
        }
        if (redraw)
        {
            DrawScene();
        }
        if (menus is not null && text is not null)
        {
            foreach (var (key, extended) in ReadMenuKeys())
            {
                if (key == '\u001b' && !extended && !menus.ExtendedMode)
                {
                    // Escape in the main menu leaves the game; the original's Escape there does nothing.
                    Exit();
                    break;
                }
                var command = menus.PressKey(canvas, key, extended, text);
                if (command is { } move)
                {
                    Apply(move);
                    DrawScene();
                }
            }
        }
        base.Update(gameTime);
    }

    // The keys of this update as ReadGameKey gives them: a typed character, or an extended code after #0 for the arrows.
    private IEnumerable<(char Key, bool Extended)> ReadMenuKeys()
    {
        if (KeyPresses.IsPressed(Keys.Up))
        {
            yield return ((char)72, true);
        }
        if (KeyPresses.IsPressed(Keys.Down))
        {
            yield return ((char)80, true);
        }
        if (KeyPresses.IsPressed(Keys.Left))
        {
            yield return ((char)75, true);
        }
        if (KeyPresses.IsPressed(Keys.Right))
        {
            yield return ((char)77, true);
        }
        if (KeyPresses.IsPressed(Keys.Enter))
        {
            yield return ('\r', false);
        }
        if (KeyPresses.IsPressed(Keys.Escape))
        {
            yield return ('\u001b', false);
        }
        while (typed.Count > 0)
        {
            yield return (typed.Dequeue(), false);
        }
    }

    private void Apply(ExplorationCommand command)
    {
        switch (command)
        {
            case ExplorationCommand.MoveForward:
                session.Step();
                break;
            case ExplorationCommand.TurnLeft:
                session.Movement.TurnLeft();
                break;
            case ExplorationCommand.TurnRight:
                session.Movement.TurnRight();
                break;
            case ExplorationCommand.TurnAround:
                session.Movement.TurnAround();
                break;
        }
    }

    // Draws the exploration view over the whole frame and opens the menu again under it.
    private void DrawScene()
    {
        redraw = false;
        canvas.Clear();
        if (session.Scene is { } scene)
        {
            renderer.Draw(canvas, session.Graphics, scene);
        }
        if (menus is not null)
        {
            menus.Open(canvas);
        }
    }

    /// <summary>F5: writes the game to the save directory.</summary>
    private void Save()
    {
        try
        {
            Directory.CreateDirectory(options.SaveDirectory);
            var path = Path.Combine(options.SaveDirectory, DeathKnightsOfKrynnApp.QuickSaveName);
            File.WriteAllBytes(path, new DkkGameSaveCodec().Write(session.ToSave()));
            Console.WriteLine($"Saved the game to {path}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the game: {exception.Message}");
        }
    }

    /// <summary>F7: continues from the last F5 save.</summary>
    private void Load()
    {
        var path = Path.Combine(options.SaveDirectory, DeathKnightsOfKrynnApp.QuickSaveName);
        try
        {
            session = DeathKnightsOfKrynnApp.Start(contentDirectory, options with { LoadPath = path });
            redraw = true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"Could not load the game: {exception.Message}");
        }
    }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        texture ??= new Texture2D(GraphicsDevice, canvas.Width, canvas.Height);
        for (var index = 0; index < colors.Length; index++)
        {
            colors[index] = EgaPalette.Color(canvas.Pixels[index]);
        }
        texture.SetData(colors);
        spriteBatch.Draw(texture, Vector2.Zero, Color.White);
    }

    protected override void UnloadContent()
    {
        texture?.Dispose();
        base.UnloadContent();
    }

    private static byte[]? LoadFont(string contentDirectory)
    {
        var path = Path.Combine(contentDirectory, "8X8D1.DAX");
        return File.Exists(path) ? new GameFontCodec().Read(File.ReadAllBytes(path)) : null;
    }
}
