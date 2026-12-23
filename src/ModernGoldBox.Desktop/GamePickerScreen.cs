using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.MonoGame;

namespace ModernGoldBox.Desktop;

/// <summary>The startup screen. <see cref="Chosen"/> stays null when the player quits.</summary>
public sealed class GamePickerScreen : GoldBoxHost
{
    private const int FirstRow = 9;
    private const int RowSpacing = 3;

    private readonly GameMenu menu;
    private GameEntry? pending;
    private ButtonState previousButton = ButtonState.Pressed;

    public GamePickerScreen(IReadOnlyList<GameEntry> games, byte[]? gameFont)
        : base("Modern Gold Box", "modern-gold-box", gameFont) =>
        menu = new GameMenu(games);

    public GameEntry? Chosen { get; private set; }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        var mouse = WindowPointer.GetState();
        UpdateKeys(keyboard);
        if (pending is not null)
        {
            // Wait for the release, so the game does not take the same press.
            if (keyboard.IsKeyUp(Keys.Enter) && mouse.LeftButton == ButtonState.Released)
            {
                Chosen = pending;
                Exit();
            }
        }
        else if (KeyPresses.IsPressed(Keys.Escape))
        {
            Exit();
        }
        else if (KeyPresses.IsPressed(Keys.Up))
        {
            menu.Move(-1);
        }
        else if (KeyPresses.IsPressed(Keys.Down))
        {
            menu.Move(1);
        }
        else if (KeyPresses.IsPressed(Keys.Enter))
        {
            pending = menu.Selected;
        }
        else if (IsActive &&
            mouse.LeftButton == ButtonState.Pressed &&
            previousButton == ButtonState.Released &&
            menu.Select(RowAt(mouse.Position)))
        {
            pending = menu.Selected;
        }
        previousButton = mouse.LeftButton;
        base.Update(gameTime);
    }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        Screen.Clear();
        Screen.Write(12, 3, 15, 0, "MODERN GOLD BOX");
        for (var index = 0; index < menu.Games.Count; index++)
        {
            var game = menu.Games[index];
            var row = FirstRow + index * RowSpacing;
            var (foreground, background) = index == menu.SelectedIndex
                ? ((byte)0, (byte)15)
                : ((byte)(game.Playable ? 10 : 8), (byte)0);
            Screen.Write(8, row, foreground, background, game.Title.ToUpperInvariant());
            if (!game.Playable)
            {
                Screen.Write(8, row + 1, 8, 0, "NOT YET PLAYABLE");
            }
        }
        Screen.Write(3, 23, 7, 0, "ARROWS  ENTER: PLAY  ESC: QUIT");
        Screen.Draw(spriteBatch);
    }

    /// <summary>The game whose title is under the pointer, or -1.</summary>
    private int RowAt(Point pointer)
    {
        var (x, y, width, height) = FrameBounds();
        if (width <= 0 || height <= 0 ||
            pointer.X < x || pointer.X >= x + width ||
            pointer.Y < y || pointer.Y >= y + height)
        {
            return -1;
        }
        var row = (pointer.Y - y) * MonoGameTextScreen.Height / height /
            MonoGameTextScreen.CharacterHeight;
        var offset = row - FirstRow;
        return offset >= 0 && offset % RowSpacing == 0 ? offset / RowSpacing : -1;
    }
}
