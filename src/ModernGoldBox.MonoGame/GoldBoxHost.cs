using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// The window every game runs in: a 320x200 frame with a text grid, scaled
/// to the window, and the display keys F9-F12.
/// </summary>
public abstract class GoldBoxHost : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly PixelDisplayLayout displayLayout = new();
    private readonly DisplayOptions displayOptions = new();
    private readonly string screenshotPrefix;
    private readonly byte[]? gameFont;
    private SpriteBatch? spriteBatch;
    private RenderTarget2D? framebuffer;

    protected GoldBoxHost(string title, string screenshotPrefix, byte[]? gameFont)
    {
        this.screenshotPrefix = screenshotPrefix;
        this.gameFont = gameFont?.ToArray();
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = title;
        graphics.PreferredBackBufferWidth = MonoGameTextScreen.Width * 2;
        graphics.PreferredBackBufferHeight = MonoGameTextScreen.Height * 2;
    }

    public MonoGameTextScreen Screen { get; } = new();

    /// <summary>The keys that went down this update.</summary>
    protected InputEdgeTracker<Keys> KeyPresses { get; } = new();

    protected override void Initialize()
    {
        Window.AllowUserResizing = true;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        framebuffer = new RenderTarget2D(
            GraphicsDevice,
            MonoGameTextScreen.Width,
            MonoGameTextScreen.Height);
        Screen.Initialize(GraphicsDevice, gameFont);
    }

    /// <summary>Reads the keyboard into <see cref="KeyPresses"/> and acts on F9-F12.</summary>
    protected void UpdateKeys(KeyboardState keyboard)
    {
        KeyPresses.Update(keyboard.GetPressedKeys());
        if (KeyPresses.IsPressed(Keys.F10))
        {
            displayOptions.ToggleIntegerScaling();
        }
        if (KeyPresses.IsPressed(Keys.F11))
        {
            displayOptions.ToggleFullscreen();
            graphics.IsFullScreen = displayOptions.Fullscreen;
            graphics.ApplyChanges();
        }
        if (KeyPresses.IsPressed(Keys.F12))
        {
            SaveScreenshot();
        }
        if (KeyPresses.IsPressed(Keys.F9))
        {
            displayOptions.ToggleHighContrast();
            Screen.HighContrast = displayOptions.HighContrast;
        }
    }

    /// <summary>Where the frame is in the window, for drawing and for the mouse.</summary>
    protected (int X, int Y, int Width, int Height) FrameBounds() =>
        displayOptions.IntegerScaling
            ? displayLayout.Fit(
                MonoGameTextScreen.Width,
                MonoGameTextScreen.Height,
                GraphicsDevice.Viewport.Width,
                GraphicsDevice.Viewport.Height)
            : (0, 0, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

    /// <summary>Draws the game's frame, text grid included, at 320x200.</summary>
    protected abstract void DrawFrame(SpriteBatch spriteBatch);

    protected sealed override void Draw(GameTime gameTime)
    {
        if (spriteBatch is null || framebuffer is null)
        {
            return;
        }

        GraphicsDevice.SetRenderTarget(framebuffer);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        DrawFrame(spriteBatch);
        spriteBatch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        var (x, y, width, height) = FrameBounds();
        spriteBatch.Draw(framebuffer, new Rectangle(x, y, width, height), Color.White);
        spriteBatch.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        Screen.Dispose();
        framebuffer?.Dispose();
        spriteBatch?.Dispose();
        base.UnloadContent();
    }

    private void SaveScreenshot()
    {
        if (framebuffer is null)
        {
            return;
        }
        var directory = Path.Combine(Environment.CurrentDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(
            directory,
            $"{screenshotPrefix}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png");
        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            framebuffer.SaveAsPng(stream, framebuffer.Width, framebuffer.Height);
            Console.WriteLine($"Saved screenshot to {path}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save screenshot: {exception.Message}");
        }
    }
}
