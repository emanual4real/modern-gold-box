using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Draws the character icon-appearance screen (the "old" and "new" head and
/// body sprites in their ready and action frames), shared by the main menu
/// and camp screens. Composed sprite textures are cached until disposed.
/// </summary>
internal sealed class MonoGameCharacterAppearanceRenderer : IDisposable
{
    private const int CursorEntry = 25;
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly Dictionary<string, Texture2D> textures = [];

    public MonoGameCharacterAppearanceRenderer(
        MonoGameCombatSpriteResources? spriteResources)
    {
        this.spriteResources = spriteResources;
    }

    public void Clear()
    {
        foreach (var texture in textures.Values)
        {
            texture.Dispose();
        }
        textures.Clear();
    }

    public void Dispose() => Clear();

    /// <summary>
    /// Writes the old/new labels and draws the four sprites. The caller
    /// draws the option row.
    /// </summary>
    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterAppearanceSession appearance)
    {
        screen.Write(8, 6, 15, 0, "old");
        screen.Write(3, 10, 15, 0, "ready   action");
        screen.Write(8, 12, 15, 0, "new");
        screen.Write(3, 16, 15, 0, "ready   action");
        var current = appearance.Character.Appearance;
        for (var frame = 0; frame < 2; frame++)
        {
            var x = frame == 0 ? 24 : 96;
            DrawSprite(
                spriteBatch,
                x,
                48,
                appearance.OriginalHead,
                appearance.OriginalBody,
                appearance.OriginalColors,
                appearance.OriginalSize,
                frame);
            DrawSprite(
                spriteBatch,
                x,
                96,
                current.IconHead,
                current.IconBody,
                current.IconColors,
                current.IconSize,
                frame);
        }
    }

    private void DrawSprite(
        SpriteBatch spriteBatch,
        int x,
        int y,
        byte head,
        byte body,
        IReadOnlyList<byte> colors,
        byte size,
        int frame)
    {
        DrawCursor(spriteBatch, x, y);
        if (spriteResources?.HeadLoader is null ||
            spriteResources.BodyLoader is null)
        {
            return;
        }
        var actionOffset = frame == 0 ? 0 : 128;
        var sizeOffset = size == 2 ? 64 : 0;
        var entryOffset = checked(actionOffset + sizeOffset);
        var key =
            $"{head}:{body}:{size}:{string.Join(',', colors)}:{frame}";
        if (!textures.TryGetValue(key, out var texture))
        {
            try
            {
                var bodyPicture = spriteResources.BodyLoader(
                    checked((byte)(body + entryOffset)));
                var composed = CombatSpriteCompositor.ComposeWithOpacity(
                    bodyPicture,
                    spriteResources.HeadLoader(
                        checked((byte)(head + entryOffset))),
                    colors,
                    0);
                var pixels = new Color[composed.Pixels.Length];
                for (var index = 0;
                     index < composed.Pixels.Length;
                     index++)
                {
                    pixels[index] = composed.Opacity[index]
                        ? EgaPalette.Color(composed.Pixels[index])
                        : Color.Transparent;
                }
                texture = new(
                    spriteBatch.GraphicsDevice,
                    bodyPicture.PixelWidth,
                    bodyPicture.Height);
                texture.SetData(pixels);
                textures[key] = texture;
            }
            catch (Exception exception) when (IsMissingSprite(exception))
            {
                return;
            }
        }
        Blit(spriteBatch, texture, x, y);
    }

    private void DrawCursor(SpriteBatch spriteBatch, int x, int y)
    {
        if (spriteResources?.GenericLoader is null)
        {
            return;
        }
        var key = $"cursor:{CursorEntry}";
        if (!textures.TryGetValue(key, out var texture))
        {
            try
            {
                var cursor = spriteResources.GenericLoader(CursorEntry);
                var pixels = cursor.Frames[0]
                    .Select(color => color == 0
                        ? Color.Transparent
                        : EgaPalette.Color(color))
                    .ToArray();
                texture = new(
                    spriteBatch.GraphicsDevice,
                    cursor.PixelWidth,
                    cursor.Height);
                texture.SetData(pixels);
                textures[key] = texture;
            }
            catch (Exception exception) when (IsMissingSprite(exception))
            {
                return;
            }
        }
        Blit(spriteBatch, texture, x, y);
    }

    private static bool IsMissingSprite(Exception exception) =>
        exception is KeyNotFoundException or
            InvalidDataException or
            EndOfStreamException or
            FormatException or
            OverflowException;

    private static void Blit(
        SpriteBatch spriteBatch,
        Texture2D texture,
        int x,
        int y) =>
        spriteBatch.Draw(
            texture,
            new Rectangle(x, y, texture.Width, texture.Height),
            Color.White);
}
