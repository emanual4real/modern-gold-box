using ChampionsOfKrynn.Presentation.Camp;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>Drives a camp session's shared screens with keys, as the desktop host does.</summary>
internal static class CampScreenKeys
{
    public static IndexedCanvas Attach(this CampScreenSession session)
    {
        var canvas = new IndexedCanvas(320, 200);
        session.AttachScreens(new CanvasText([.. Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * CanvasText.CellSize)]), canvas);
        return canvas;
    }

    /// <summary>Presses each key in turn: a menu word's initial, Enter or Escape.</summary>
    public static void Keys(this CampScreenSession session, string keys)
    {
        foreach (var key in keys)
        {
            session.PressKey(key, false);
        }
    }

    public static void Up(this CampScreenSession session) => session.PressKey((char)72, true);

    public static void Down(this CampScreenSession session) => session.PressKey((char)80, true);

    public static void Right(this CampScreenSession session) => session.PressKey((char)77, true);
}
