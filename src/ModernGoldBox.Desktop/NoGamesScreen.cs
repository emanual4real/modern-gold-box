using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.MonoGame;

namespace ModernGoldBox.Desktop;

/// <summary>Shown at startup when no game is installed: where each game's files go.</summary>
public sealed class NoGamesScreen : GoldBoxHost
{
    private const int LineLength = 36;

    private readonly IReadOnlyList<(GameEntry Game, string Configured)> folders;

    public NoGamesScreen(IReadOnlyList<(GameEntry Game, string Configured)> folders)
        : base("Modern Gold Box", "modern-gold-box", gameFont: null) =>
        this.folders = folders;

    protected override void Update(GameTime gameTime)
    {
        UpdateKeys(Keyboard.GetState());
        if (KeyPresses.IsPressed(Keys.Escape) || KeyPresses.IsPressed(Keys.Enter))
        {
            Exit();
        }
        base.Update(gameTime);
    }

    // With no game there is no game font: the built-in one draws capitals and little punctuation.
    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        Screen.Clear();
        Screen.Write(13, 1, 15, 0, "NO GAMES FOUND");
        Screen.Write(2, 4, 10, 0, "COPY YOUR GAME FILES INTO:");
        var row = 6;
        foreach (var (game, folder) in folders)
        {
            Screen.Write(2, row++, 15, 0, game.Title.ToUpperInvariant());
            foreach (var line in folder.Chunk(LineLength))
            {
                Screen.Write(4, row++, 7, 0, new string(line));
            }
            row++;
        }
        Screen.Write(2, 19, 10, 0, "USE LOWER CASE FOLDER NAMES.");
        Screen.Write(2, 20, 10, 0, "PATHS START AT APPSETTINGS.JSON.");
        Screen.Write(2, 23, 7, 0, "ENTER OR ESC: QUIT");
        Screen.Draw(spriteBatch);
    }
}
