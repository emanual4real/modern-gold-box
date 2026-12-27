using System.Runtime.CompilerServices;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// Drives a character view's shared screens with keys, as the desktop host does, and reads the canvas back: its font's glyph n holds the
/// bits of n, so each cell gives the (upper case) character drawn in it.
/// </summary>
internal static class CharacterViewKeys
{
    public const char Enter = '\r';
    public const char Escape = (char)27;

    private static readonly ConditionalWeakTable<CharacterViewSession, IndexedCanvas> Canvases = [];

    public static IndexedCanvas Canvas(this CharacterViewSession view)
    {
        if (!Canvases.TryGetValue(view, out var canvas))
        {
            var font = new byte[CanvasText.GlyphCount * CanvasText.CellSize];
            for (var glyph = 0; glyph < 64; glyph++)
            {
                font[glyph * CanvasText.CellSize] = (byte)glyph;
            }
            canvas = new IndexedCanvas(320, 200);
            Canvases.Add(view, canvas);
            view.Open(new CanvasText(font), canvas);
        }
        return canvas;
    }

    /// <summary>Presses each key in turn, without waiting for messages; the result of the last.</summary>
    public static CharacterViewResult Press(this CharacterViewSession view, string keys)
    {
        view.Canvas();
        var result = CharacterViewResult.Continue;
        foreach (var key in keys)
        {
            result = view.PressKey(key);
        }
        return result;
    }

    public static CharacterViewResult Down(this CharacterViewSession view) => view.Extended(80);

    public static CharacterViewResult Up(this CharacterViewSession view) => view.Extended(72);

    /// <summary>Lets the messages run out.</summary>
    public static void Wait(this CharacterViewSession view)
    {
        view.Canvas();
        for (var message = 0; message < 4; message++)
        {
            view.Advance(60_000);
        }
    }

    /// <summary>A row of the canvas, in upper case.</summary>
    public static string Row(this CharacterViewSession view, int row)
    {
        var canvas = view.Canvas();
        var characters = new char[CanvasText.Columns];
        for (var column = 0; column < characters.Length; column++)
        {
            var background = canvas.Pixels[(row * 8 + 1) * canvas.Width + column * 8];
            var glyph = 0;
            for (var pixel = 0; pixel < 8; pixel++)
            {
                if (canvas.Pixels[row * 8 * canvas.Width + column * 8 + pixel] != background)
                {
                    glyph |= 0x80 >> pixel;
                }
            }
            characters[column] = glyph == 0 && canvas.Pixels[row * 8 * canvas.Width + column * 8] == 0 ? ' '
                : (char)(glyph < 32 ? glyph + 64 : glyph);
        }
        return new string(characters).Replace('@', ' ').TrimEnd();
    }

    /// <summary>The key to the camp's view, then what the camp does with the result.</summary>
    public static void View(this CampScreenSession session, string keys)
    {
        foreach (var key in keys)
        {
            session.CharacterView!.Press(key.ToString());
            session.ViewAnswered();
        }
    }

    private static CharacterViewResult Extended(this CharacterViewSession view, int code)
    {
        view.Canvas();
        return view.PressKey((char)code, true);
    }
}
