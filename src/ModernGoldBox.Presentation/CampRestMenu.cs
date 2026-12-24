using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The part of the rest time the camp's Rest menu changes: its minutes, hours or days (gametime.pas:CampRestMenu's selected field).</summary>
public enum CampRestField
{
    Minutes,
    Hours,
    Days,
}

/// <summary>What the Rest menu's answer asks of the camp.</summary>
public enum CampRestChoice
{
    /// <summary>The menu changed the time or the field and is open again.</summary>
    Stay,

    /// <summary>Rest: the player starts the rest.</summary>
    Rest,

    /// <summary>Exit or Escape: the rest is given up.</summary>
    Exit,
}

/// <summary>The rest time the Rest menu shows and edits; each game keeps the time and its limits (gametime.pas:ValidateRestTime, DecrementRestTime).</summary>
public interface ICampRestTime
{
    string DaysText { get; }

    string HoursText { get; }

    string MinutesText { get; }

    /// <summary>Adds one day or hour, or five minutes, and keeps the time valid.</summary>
    void Add(CampRestField field);

    /// <summary>Takes one day or hour, or five minutes, off.</summary>
    void Subtract(CampRestField field);
}

/// <summary>
/// gametime.pas:CampRestMenu (CoK 279-332, DKK 259-302) and DisplayRestTime (CoK 255-273, DKK 236-254): the line "Rest Time: dd:hh:mm" on row 17 with
/// the selected field in white, and the menu "Rest Days Hours Mins Add Subtract Exit". Days, Hours and Mins pick the field (Mins at first),
/// Add and Subtract change it, Up and Down mean Add and Subtract, Escape is Exit.
/// </summary>
// DECIDED (user, 2026-12-24, CA-18): any other extended key is ignored, as in CoK (DKK 288-292 leaves the menu on it); Left and Right move
// the highlight inside the menu in both games, as neither source reaches its own cycling code for them.
public sealed class CampRestMenu(HorizontalMenuView menu, CanvasText text, ICampRestTime time)
{
    public const string Words = "Rest Days Hours Mins Add Subtract Exit";
    public const string Label = "Rest Time:";
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;
    private const byte LightGreen = 10;
    private const byte White = 15;
    private CampRestField field = CampRestField.Minutes;

    /// <summary>
    /// Opens the menu for a new rest: the field is minutes, and the word is <paramref name="firstChoice"/> (1 is Rest). The camp menu's Rest
    /// starts on the first word (CoK camp.pas:1177); the Magic menu's Rest leaves its own highlight, its fifth word (CoK camp.pas:728, DKK 681-683).
    /// </summary>
    public void Begin(IndexedCanvas canvas, int firstChoice = 1)
    {
        field = CampRestField.Minutes;
        menu.Menu.SelectedChoice = firstChoice;
        Open(canvas);
    }

    /// <summary>Shows the time and the menu, on the word last highlighted.</summary>
    public void Open(IndexedCanvas canvas)
    {
        DrawTime(canvas, text, time, field);
        menu.Menu.EnableChoices(6);
        menu.Open(canvas, "", Words, true);
    }

    /// <summary>gametime.pas:DisplayRestTime: the label and the three fields, the highlighted one in white, none when null.</summary>
    public static void DrawTime(IndexedCanvas canvas, CanvasText text, ICampRestTime time, CampRestField? highlight)
    {
        byte Colour(CampRestField part) => highlight == part ? White : LightGreen;
        text.DisplayString(canvas, 1, 17, LightGreen, 0, Label);
        text.DisplayString(canvas, 12, 17, Colour(CampRestField.Days), 0, time.DaysText);
        text.DisplayString(canvas, 14, 17, LightGreen, 0, ":");
        text.DisplayString(canvas, 15, 17, Colour(CampRestField.Hours), 0, time.HoursText);
        text.DisplayString(canvas, 17, 17, LightGreen, 0, ":");
        text.DisplayString(canvas, 18, 17, Colour(CampRestField.Minutes), 0, time.MinutesText);
    }

    /// <summary>Acts on the menu's answer and opens the menu again unless the player chose Rest or Exit.</summary>
    public CampRestChoice Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        var choice = answer;
        if (extended)
        {
            choice = answer switch
            {
                Up => 4,
                Down => 5,
                Escape => 6,
                _ => 255,
            };
        }
        switch (choice)
        {
            case 0:
                return CampRestChoice.Rest;
            case 6:
                return CampRestChoice.Exit;
            case 1:
                field = CampRestField.Days;
                break;
            case 2:
                field = CampRestField.Hours;
                break;
            case 3:
                field = CampRestField.Minutes;
                break;
            case 4:
                time.Add(field);
                break;
            case 5:
                time.Subtract(field);
                break;
        }
        Open(canvas);
        return CampRestChoice.Stay;
    }
}
