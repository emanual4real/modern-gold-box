using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>The head and body window at the top right of the sheet (OVL28.PAS:220-234, ShowHeadBodyWindow).</summary>
// Unimplemented: OVL19.PAS:172-173 shows it only in tile set 3, the one the port has; other areas are to come.
public static class PoolOfRadiancePortrait
{
    private const int TileSet = 3, Left = 28, Top = 1, Right = 38, Bottom = 11;

    public static void Draw(IndexedCanvas canvas, PoolOfRadianceGraphics graphics, PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(character);
        if (character.Head == 0 || character.Body == 0)
        {
            return;
        }
        PoolOfRadianceFrame.Window(canvas, graphics, Left, Top, Right, Bottom);
        graphics.DrawHeadAndBody(
            canvas, TileSet, PortraitRules.HeadBlock(character.Head), PortraitRules.BodyBlock(character.Body), Left, Top);
    }
}
