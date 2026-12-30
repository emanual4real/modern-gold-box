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
    private Texture2D? pointerTexture;
    private RenderTarget2D? framebuffer;
    private int drawnFrames;
    private int pressedDraws;
    private readonly bool mouseDebug = Environment.GetEnvironmentVariable("GOLDBOX_MOUSE_DEBUG") == "1";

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

    /// <summary>
    /// Where F12 saves screenshots: <c>screenshots.directory</c> in appsettings.json, set by the application
    /// before a window opens. Null means a <c>screenshots</c> folder in the working directory.
    /// </summary>
    public static string? ScreenshotDirectory { get; set; }

    public MonoGameTextScreen Screen { get; } = new();

    /// <summary>The game's font as the host was given it, for drawing text into a canvas (<see cref="CanvasText"/>); null when the game has none.</summary>
    protected byte[]? GameFont => gameFont;

    /// <summary>The keys that went down this update.</summary>
    protected InputEdgeTracker<Keys> KeyPresses { get; } = new(MenuKeys.Repeats);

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
    // The window's backbuffer, not GraphicsDevice.Viewport: while DrawFrame runs, the 320x200 frame is the render target, so the viewport
    // is the frame's own size and anything placed by the pointer there (the mouse arrow) landed in the wrong spot.
    protected (int X, int Y, int Width, int Height) FrameBounds()
    {
        var width = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        return displayOptions.IntegerScaling
            ? displayLayout.Fit(MonoGameTextScreen.Width, MonoGameTextScreen.Height, width, height)
            : (0, 0, width, height);
    }

    private ButtonState debugPreviousLeft;

    protected override void Update(GameTime gameTime)
    {
        if (mouseDebug)
        {
            // GOLDBOX_MOUSE_DEBUG=1: each left press prints what Update sees, after the game's own Update has run.
            var mouse = WindowPointer.GetState();
            if (mouse.LeftButton == ButtonState.Pressed && debugPreviousLeft == ButtonState.Released)
            {
                var viewport = GraphicsDevice.Viewport;
                var backBuffer = GraphicsDevice.PresentationParameters;
                var client = Window.ClientBounds;
                var (x, y, width, height) = FrameBounds();
                Console.WriteLine(
                    $"[mouse] update: mouse {mouse.X},{mouse.Y} frame {x},{y} {width}x{height} viewport {viewport.X},{viewport.Y} {viewport.Width}x{viewport.Height} " +
                    $"backbuffer {backBuffer.BackBufferWidth}x{backBuffer.BackBufferHeight} window {client.X},{client.Y} {client.Width}x{client.Height} | {DebugInfo}");
            }
            debugPreviousLeft = mouse.LeftButton;
        }
        base.Update(gameTime);
    }

    /// <summary>Extra text for the mouse debug title (GOLDBOX_MOUSE_DEBUG=1).</summary>
    protected virtual string DebugInfo => string.Empty;

    /// <summary>
    /// The game's own arrow (<see cref="ArrowCursor"/>) over the frame, in place of the system pointer; call it from
    /// <see cref="DrawFrame"/> after what it lies on. With <paramref name="on"/> false (Initialize Mouse/Joystick turned the mouse off) no
    /// pointer shows over the game (Mouse.HideMouse).
    /// </summary>
    protected void DrawPointer(SpriteBatch batch, bool on)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var (frameX, frameY, frameWidth, frameHeight) = FrameBounds();
        var mouse = WindowPointer.GetState();
        var inside = frameWidth > 0 && frameHeight > 0
            && mouse.X >= frameX && mouse.X < frameX + frameWidth && mouse.Y >= frameY && mouse.Y < frameY + frameHeight;
        IsMouseVisible = !inside;
        if (!inside || !on)
        {
            return;
        }
        var cursor = ArrowCursor.Mask;
        pointerTexture ??= PointerTexture(cursor);
        batch.Draw(
            pointerTexture,
            new Vector2(
                ((mouse.X - frameX) * MonoGameTextScreen.Width / frameWidth) - cursor.HotX,
                ((mouse.Y - frameY) * MonoGameTextScreen.Height / frameHeight) - cursor.HotY),
            Color.White);
    }

    // The arrow inverts no pixel, so it looks the same over anything and can be one image.
    private Texture2D PointerTexture(MouseCursorMask cursor)
    {
        var size = MouseCursorMask.Size;
        var colors = new Color[size * size];
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                colors[(row * size) + column] = cursor.Covers(column, row)
                    ? EgaPalette.Color(cursor.Apply(column, row, 0, 15))
                    : Color.Transparent;
            }
        }
        var texture = new Texture2D(GraphicsDevice, size, size);
        texture.SetData(colors);
        return texture;
    }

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
        if (mouseDebug)
        {
            // GOLDBOX_MOUSE_DEBUG=1: the window title shows what the window reports for the mouse, to find out why a click does nothing.
            var mouse = WindowPointer.GetState();
            var viewport = GraphicsDevice.Viewport;
            var client = Window.ClientBounds;
            var cell = new ScreenPointerMapper().TryMap(mouse.X, mouse.Y, x, y, width, height, out var column, out var row) ? $"{column},{row}" : "outside";
            Window.Title = $"mouse {mouse.X},{mouse.Y} L={mouse.LeftButton} R={mouse.RightButton} cell {cell} active={IsActive} viewport {viewport.Width}x{viewport.Height} window {client.Width}x{client.Height} frame {x},{y} {width}x{height} drawn={++drawnFrames} pressedDraws={(mouse.LeftButton == ButtonState.Pressed ? ++pressedDraws : pressedDraws)} | {DebugInfo}";
        }
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        Screen.Dispose();
        pointerTexture?.Dispose();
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
        var directory = ScreenshotDirectory ?? Path.Combine(Environment.CurrentDirectory, "screenshots");
        var path = Path.Combine(
            directory,
            $"{screenshotPrefix}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png");
        try
        {
            Directory.CreateDirectory(directory);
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
