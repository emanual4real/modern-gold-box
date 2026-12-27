using ChampionsOfKrynn.Presentation.Frames;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// intro.pas:Introduction (89-135): what CoK gives the shared <see cref="TitleSequence"/>. TITLE picture 1 is held 5 seconds, then
/// picture 2 with picture 3 over it, then picture 4 over those, 10 seconds each.
/// </summary>
public static class ChampionsIntro
{
    private const byte Black = 0;
    private const byte LightGreen = 10;
    private const byte Magenta = 5;
    private const byte LightRed = 12;
    private const byte LightMagenta = 13;
    private const byte Yellow = 14;

    // intro.pas:56-86.
    private static readonly (int Column, int Row, byte Color, string Text)[] CreditLines =
    [
        (5, 1, Magenta, "based on an original story by:"),
        (15, 2, Yellow, "Jim Ward"),
        (4, 3, Yellow, "Victor Penman,"),
        (19, 3, Magenta, "and"),
        (24, 3, Yellow, "Dave Shelley"),
        (2, 5, Magenta, "game created by:"),
        (18, 5, LightRed, "SSI Special Projects"),
        (2, 7, LightRed, "Project Director:"),
        (20, 7, LightRed, "Programming"),
        (2, 8, Yellow, "Victor Penman"),
        (20, 8, Yellow, "Russ Brown"),
        (20, 9, Yellow, "Scot Bayless"),
        (2, 10, LightRed, "Graphic Arts:"),
        (2, 11, Yellow, "Tom Wahl"),
        (20, 11, LightRed, "Encounter Design"),
        (2, 12, Yellow, "Fred Butts"),
        (20, 12, Yellow, "Dave Shelley"),
        (2, 13, Yellow, "Mark Johnson"),
        (20, 13, Yellow, "Michael Mancuso"),
        (2, 14, Yellow, "Cyrus Lum"),
        (20, 14, Yellow, "Ken Humphries"),
        (2, 15, Yellow, "Susan Manley"),
        (2, 17, LightRed, "playtest:"),
        (12, 17, Yellow, "Rick White,Don Mc Clure,"),
        (2, 18, Yellow, "Mike Bench,Cliff Mann, Rick Wilson,"),
        (2, 19, Yellow, "Erik Flom,James Young,Graeme Bayless"),
        (2, 21, Magenta, "Musical Score:"),
        (20, 21, Magenta, "Musical Driver:"),
        (2, 22, Yellow, "John Halbleib"),
        (20, 22, Yellow, "Electronic Arts"),
    ];

    /// <param name="pictures">TITLE.DAX entries 1 to 4, or null when the game has none.</param>
    public static TitleSequence Create(IReadOnlyList<DaxPicture>? pictures, CanvasText text, ChampionsFrames frames)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(frames);
        return new(Screens(pictures, text), canvas =>
        {
            frames.DrawCreditsFrame(canvas);
            foreach (var (column, row, color, line) in CreditLines)
            {
                text.DisplayString(canvas, column, row, color, Black, line);
            }
        });
    }

    private static TitleScreen[] Screens(IReadOnlyList<DaxPicture>? pictures, CanvasText text)
    {
        if (pictures is not { Count: 4 })
        {
            // A port addition: the game started without TITLE.DAX says so.
            return
            [
                new(5, canvas =>
                {
                    text.DisplayString(canvas, 2, 8, Yellow, Black, "CHAMPIONS OF KRYNN");
                    text.DisplayString(canvas, 2, 10, LightGreen, Black, "ORIGINAL TITLE ART NOT AVAILABLE");
                    text.DisplayString(canvas, 2, 14, LightMagenta, Black, "PRESS A KEY TO CONTINUE");
                }),
            ];
        }

        // intro.pas:108-126: each picture is drawn over what is there; ShowPic takes the column and the row.
        return
        [
            new(5, canvas => Show(canvas, pictures[0], 0, 0)),
            new(10, canvas =>
            {
                Show(canvas, pictures[1], 0, 0);
                Show(canvas, pictures[2], 5, 1);
            }),
            new(10, canvas => Show(canvas, pictures[3], 0, 1)),
        ];
    }

    private static void Show(IndexedCanvas canvas, DaxPicture picture, int column, int row) =>
        canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, column * CanvasText.CellSize, row * CanvasText.CellSize);
}
