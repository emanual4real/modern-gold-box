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
    private readonly DkkSession session;
    private readonly IndexedCanvas canvas = new(DkkViewRenderer.ScreenWidth, DkkViewRenderer.ScreenHeight);
    private readonly DkkViewRenderer renderer = new();
    private readonly Color[] colors = new Color[DkkViewRenderer.ScreenWidth * DkkViewRenderer.ScreenHeight];
    private Texture2D? texture;

    public DkkGame(string contentDirectory, DkkSession session)
        : base("Death Knights of Krynn", "death-knights-of-krynn", LoadFont(contentDirectory))
    {
        this.session = session;
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        if (KeyPresses.IsPressed(Keys.Escape))
        {
            Exit();
        }
        else if (KeyPresses.IsPressed(Keys.Up))
        {
            session.Movement.StepForward();
        }
        else if (KeyPresses.IsPressed(Keys.Left))
        {
            session.Movement.TurnLeft();
        }
        else if (KeyPresses.IsPressed(Keys.Right))
        {
            session.Movement.TurnRight();
        }
        else if (KeyPresses.IsPressed(Keys.Down))
        {
            session.Movement.TurnAround();
        }
        base.Update(gameTime);
    }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        texture ??= new Texture2D(GraphicsDevice, canvas.Width, canvas.Height);
        canvas.Clear();
        if (session.Scene is { } scene)
        {
            renderer.Draw(canvas, session.Graphics, scene);
        }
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
