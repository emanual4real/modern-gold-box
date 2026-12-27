using ChampionsOfKrynn.Presentation.Frames;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>Runs the shared title sequence on a canvas of its own: the keys, the mouse, the time and the music.</summary>
public sealed class MonoGameTitleSequence : IDisposable
{
    private readonly TitleSequence? sequence;
    private readonly CanvasLayer layer = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly InputEdgeTracker<bool> buttons = new();
    private ITitleMusic? music;

    // PORT DEFECT: without the original font (8X8D1.DAX) there is nothing to draw the screens' words with, and the introduction is
    // skipped. A game run from its real content always has the font.
    public MonoGameTitleSequence(
        IReadOnlyList<DaxPicture>? pictures = null,
        CanvasText? text = null,
        DaxPicture? borderSymbols = null)
    {
        sequence = text is null ? null : ChampionsIntro.Create(pictures, text, new ChampionsFrames(borderSymbols));
        Complete = sequence is null;
    }

    public bool Complete { get; private set; }

    /// <summary>The music to start with the introduction; null leaves the title sequence silent.</summary>
    public void AttachMusic(ITitleMusic? titleMusic)
    {
        music?.Stop();
        music = titleMusic;
        if (!Complete)
        {
            music?.Play();
        }
    }

    public void Initialize()
    {
        // intro.pas:100-104: the music starts when AttachMusic is called,
        // after the audio device is open, and again on every Restart.
        // Unimplemented: intro.pas:98 and 49, setting and clearing
        // soundDisabled around the introduction.
        input.Reset([]);
        buttons.Reset([]);
        Complete = sequence is null;
        sequence?.Start(layer.Canvas);
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse)
    {
        if (Complete)
        {
            return;
        }

        input.Update(keyboard.GetPressedKeys());
        buttons.Update(Held(mouse));
        // intro.pas:DelayOrKey: a key, or a mouse button, ends the wait.
        var pressed = keyboard.GetPressedKeys().Any(input.IsPressed) || buttons.IsPressed(true);
        if (sequence!.Advance(layer.Canvas, gameTime.ElapsedGameTime.TotalMilliseconds, pressed))
        {
            Finish();
        }
    }

    public void Restart(KeyboardState keyboard, MouseState mouse = default)
    {
        input.Reset(keyboard.GetPressedKeys());
        buttons.Reset(Held(mouse));
        Complete = sequence is null;
        sequence?.Start(layer.Canvas);
        if (!Complete)
        {
            music?.Play();
        }
    }

    public void Skip() => Finish();

    /// <summary>The whole screen is the sequence's.</summary>
    public void Draw(GraphicsDevice device, SpriteBatch spriteBatch) =>
        layer.DrawRegion(device, spriteBatch, 0, 0, layer.Canvas.Width, layer.Canvas.Height);

    public void Dispose()
    {
        music?.Stop();
        layer.Dispose();
    }

    private static bool[] Held(MouseState mouse) => mouse.LeftButton == ButtonState.Pressed ? [true] : [];

    /// <summary>FinishIntroduction's DriverCommand and ShutdownSound (intro.pas:44-46).</summary>
    private void Finish()
    {
        Complete = true;
        music?.Stop();
    }
}
