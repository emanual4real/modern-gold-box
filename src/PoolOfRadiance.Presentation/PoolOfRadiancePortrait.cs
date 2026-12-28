using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>The head and body window at the top right of the sheet (OVL28.PAS:220-234, ShowHeadBodyWindow).</summary>
// Unimplemented: OVL19.PAS:172-173 shows it only in tile set 3, the one the port has; other areas are to come.
public static class PoolOfRadiancePortrait
{
    // The pictures of tile set 3: the head five rows high, the body six below it.
    private const string HeadArchive = "HEAD3.DAX", BodyArchive = "BODY3.DAX";
    private const int Left = 28, Top = 1, Right = 38, Bottom = 11, BodyRow = 6;

    public static void Draw(IndexedCanvas canvas, PoolOfRadianceGraphics graphics, PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(character);
        if (character.Head == 0 || character.Body == 0)
        {
            return;
        }
        PoolOfRadianceFrame.Window(canvas, graphics, Left, Top, Right, Bottom);
        Put(HeadArchive, PortraitRules.HeadBlock(character.Head), Top);
        Put(BodyArchive, PortraitRules.BodyBlock(character.Body), BodyRow);

        void Put(string archive, byte block, int row)
        {
            var picture = graphics.Picture(archive, block);
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, Left * 8, row * 8);
        }
    }
}
