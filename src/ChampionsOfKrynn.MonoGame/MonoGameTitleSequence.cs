using ChampionsOfKrynn.Formats.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameTitleSequence
{
    private static readonly double[] Durations = [5, 10, 10, 10];
    private readonly IReadOnlyList<DaxPicture>? pictures;
    private readonly List<Texture2D> textures = [];
    private readonly InputEdgeTracker<Keys> input = new();
    private double remaining = Durations[0];
    private int scene;
    private ITitleMusic? music;

    public MonoGameTitleSequence(
        IReadOnlyList<DaxPicture>? pictures = null)
    {
        this.pictures = pictures;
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
    public bool CreditsVisible =>
        !Complete && scene >= 3;

    public void Initialize(GraphicsDevice device)
    {
        Dispose();
        remaining = Durations[0];
        scene = 0;
        input.Reset([]);
        Complete = false;
        // intro.pas:100-104: the music starts when AttachMusic is called,
        // after the audio device is open, and again on every Restart.
        // Unimplemented: intro.pas:98 and 49, setting and clearing
        // soundDisabled around the introduction.
        if (pictures is not { Count: 4 })
        {
            return;
        }

        textures.Add(RenderScene(
            device,
            (pictures[0], 0, 0)));
        textures.Add(RenderScene(
            device,
            (pictures[1], 0, 0),
            (pictures[2], 5, 1)));
        textures.Add(RenderScene(
            device,
            (pictures[1], 0, 0),
            (pictures[2], 5, 1),
            (pictures[3], 0, 1)));
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard)
    {
        if (Complete)
        {
            return;
        }

        input.Update(keyboard.GetPressedKeys());
        if (keyboard.GetPressedKeys().Any(
                input.IsPressed))
        {
            Finish();
            return;
        }

        remaining -= gameTime.ElapsedGameTime.TotalSeconds;
        if (remaining <= 0)
        {
            scene++;
            if (textures.Count == 0 && scene > 0)
            {
                scene = 3;
            }
            if (scene >= Durations.Length)
            {
                Finish();
            }
            else
            {
                remaining += Durations[scene];
            }
        }

    }

    public void Restart(KeyboardState keyboard)
    {
        remaining = Durations[0];
        scene = 0;
        input.Reset(keyboard.GetPressedKeys());
        Complete = false;
        music?.Play();
    }

    public void Skip() => Finish();

    /// <summary>FinishIntroduction's DriverCommand and ShutdownSound (intro.pas:44-46).</summary>
    private void Finish()
    {
        Complete = true;
        music?.Stop();
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        screen.Clear();
        if (scene < textures.Count)
        {
            spriteBatch.Draw(
                textures[scene],
                Vector2.Zero,
                Color.White);
            return;
        }

        if (scene < 3)
        {
            screen.Write(2, 8, 14, 0, "CHAMPIONS OF KRYNN");
            screen.Write(
                2,
                10,
                10,
                0,
                "ORIGINAL TITLE ART NOT AVAILABLE");
            screen.Write(2, 14, 13, 0, "PRESS A KEY TO CONTINUE");
            return;
        }

        DrawCredits(screen);
    }

    public void Dispose()
    {
        music?.Stop();
        foreach (var texture in textures)
        {
            texture.Dispose();
        }
        textures.Clear();
    }

    private static Texture2D RenderScene(
        GraphicsDevice device,
        params (DaxPicture Picture, int Column, int Row)[] layers)
    {
        var pixels = new Color[
            MonoGameTextScreen.Width * MonoGameTextScreen.Height];
        Array.Fill(pixels, Color.Black);
        foreach (var (picture, column, row) in layers)
        {
            if (picture.Frames.Count == 0)
            {
                throw new InvalidDataException(
                    "A title picture must contain at least one frame.");
            }
            var frame = picture.Frames[0];
            var left = column * MonoGameTextScreen.CharacterWidth;
            var top = row * MonoGameTextScreen.CharacterHeight;
            for (var y = 0; y < picture.Height; y++)
            {
                for (var x = 0; x < picture.PixelWidth; x++)
                {
                    var destinationX = left + x;
                    var destinationY = top + y;
                    if (destinationX < 0 ||
                        destinationX >= MonoGameTextScreen.Width ||
                        destinationY < 0 ||
                        destinationY >= MonoGameTextScreen.Height)
                    {
                        continue;
                    }
                    var colorIndex = frame[y * picture.PixelWidth + x];
                    pixels[
                        destinationY * MonoGameTextScreen.Width +
                        destinationX] = EgaPalette.Color(colorIndex);
                }
            }
        }

        var texture = new Texture2D(
            device,
            MonoGameTextScreen.Width,
            MonoGameTextScreen.Height);
        texture.SetData(pixels);
        return texture;
    }

    private static void DrawCredits(MonoGameTextScreen screen)
    {
        screen.Write(5, 1, 5, 0, "BASED ON AN ORIGINAL STORY BY:");
        screen.Write(15, 2, 14, 0, "JIM WARD");
        screen.Write(4, 3, 14, 0, "VICTOR PENMAN,");
        screen.Write(19, 3, 5, 0, "AND");
        screen.Write(24, 3, 14, 0, "DAVE SHELLEY");
        screen.Write(2, 5, 5, 0, "GAME CREATED BY:");
        screen.Write(18, 5, 12, 0, "SSI SPECIAL PROJECTS");
        screen.Write(2, 7, 12, 0, "PROJECT DIRECTOR:");
        screen.Write(20, 7, 12, 0, "PROGRAMMING");
        screen.Write(2, 8, 14, 0, "VICTOR PENMAN");
        screen.Write(20, 8, 14, 0, "RUSS BROWN");
        screen.Write(20, 9, 14, 0, "SCOT BAYLESS");
        screen.Write(2, 10, 12, 0, "GRAPHIC ARTS:");
        screen.Write(2, 11, 14, 0, "TOM WAHL");
        screen.Write(20, 11, 12, 0, "ENCOUNTER DESIGN");
        screen.Write(2, 12, 14, 0, "FRED BUTTS");
        screen.Write(20, 12, 14, 0, "DAVE SHELLEY");
        screen.Write(2, 13, 14, 0, "MARK JOHNSON");
        screen.Write(20, 13, 14, 0, "MICHAEL MANCUSO");
        screen.Write(2, 14, 14, 0, "CYRUS LUM");
        screen.Write(20, 14, 14, 0, "KEN HUMPHRIES");
        screen.Write(2, 15, 14, 0, "SUSAN MANLEY");
        screen.Write(2, 17, 12, 0, "PLAYTEST:");
        screen.Write(12, 17, 14, 0, "RICK WHITE,DON MC CLURE,");
        screen.Write(2, 18, 14, 0, "MIKE BENCH,CLIFF MANN, RICK WILSON,");
        screen.Write(2, 19, 14, 0, "ERIK FLOM,JAMES YOUNG,GRAEME BAYLESS");
        screen.Write(2, 21, 5, 0, "MUSICAL SCORE:");
        screen.Write(20, 21, 5, 0, "MUSICAL DRIVER:");
        screen.Write(2, 22, 14, 0, "JOHN HALBLEIB");
        screen.Write(20, 22, 14, 0, "ELECTRONIC ARTS");
    }
}
