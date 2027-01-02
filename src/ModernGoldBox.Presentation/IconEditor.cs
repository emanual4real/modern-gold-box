using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>A combat icon's parts: what the editor starts from and what it settles on.</summary>
public sealed record IconLook(byte Head, byte Body, byte Size, IReadOnlyList<byte> Colors);

/// <summary>The pictures the icon editor shows, which differ by game.</summary>
public interface IIconEditorArt
{
    byte MaximumHead { get; }
    byte MaximumBody { get; }

    /// <summary>The ready and the action pose, or null when the game data does not hold them.</summary>
    IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors);

    /// <summary>The square drawn behind each pose, or null when the game data does not hold it.</summary>
    IconImage? LoadBacking();
}

/// <summary>
/// chargen.pas:CustomizeIcon (CoK 1296-1491, DKK 1331-1606): the combat icon's editor. The old icon and the new one are drawn as their two
/// poses; the menus pick the head or the weapon (body) to step through, the two colors of each part, or the size, with Keep and Exit to
/// settle or undo each step; at the end "Is this icon ok?" repeats the editor on No. Each key is fed in, so the update loop never blocks.
/// The host draws the window frame, on a canvas whose inside is clear, before <see cref="Begin"/>.
/// </summary>
// DECIDED (user, 2026-12-26): both games share this editor. IC-1: Escape acts as the menu's Exit, as in CoK (DKK chargen.pas:1446 skips
// every extended key, so its Escape does nothing). IC-2: the closing question starts on Yes, as in DKK (CoK menucore.pas:YesNoMenu starts
// on No). IC-3: it is worded as in CoK. See docs/dev/krynn/dkk/compare/chargen.md.
// DECIDED (user, 2026-12-23, VGA-style only): CoK chargen.pas:1381-1383 and DKK 1423-1433 refuse the colors on a CGA display; there is no CGA mode here.
public sealed class IconEditor(CanvasText text, HorizontalMenuView menu, IIconEditorArt art)
{
    public const string PartsMenu = "Parts 1st-color 2nd-color Size Exit";
    public const string PartMenu = "Head Weapon Exit";
    public const string ColorMenu = "Weapon Body Hair Face Shield Arm Leg Exit";
    public const string SizeMenu = "Small Large Keep Exit";
    public const string StepMenu = "Next Prev Keep Exit";
    public const string OldText = "old";
    public const string NewText = "new";
    public const string ReadyAction = "ready   action";
    public const string OkQuery = "Is this icon ok? ";
    private const byte White = 15;
    private const byte EscapeKey = 27;
    // The icons go through the view buffer, which blit.pas:FlushView (120-123) shows one character column in and eight scanlines
    // down, so the sprite cells of chargen.pas:1378-1389 (column 1 and 4, rows 2 and 4 of 24 pixels) land eight pixels further
    // right and down than the text cells beside them.
    private const int ViewOffset = 8;
    private const int OldRow = 48 + ViewOffset;
    private const int NewRow = 96 + ViewOffset;
    private const int FirstPoseColumn = 24 + ViewOffset;
    private const int SecondPoseColumn = 96 + ViewOffset;

    private static readonly byte[] ModeChoices = [0, 4, 2, 7, 3, 3];

    private int state;
    private int lastState;
    private int which;
    private int slot;
    private int partKey;
    private bool asking;
    private byte head;
    private byte body;
    private byte size;
    private byte[] colors = new byte[6];
    private byte savedHead;
    private byte savedBody;
    private byte savedSize;
    private byte[] savedColors = new byte[6];

    public bool IsOpen { get; private set; }

    /// <summary>chargen.pas (DKK 1371-1374): the first round of the editor.</summary>
    public void Begin(IndexedCanvas canvas, IconLook look)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(look);
        head = look.Head;
        body = look.Body;
        size = look.Size is 2 ? (byte)2 : (byte)1;
        colors = look.Colors.Take(6).Concat(Enumerable.Repeat((byte)0, 6)).Take(6).ToArray();
        IsOpen = true;
        Round(canvas);
    }

    public void Close() => IsOpen = false;

    // chargen.pas:1375-1403: the values are kept as the saved ones, the old icon is drawn, and the editor starts at its first menu.
    private void Round(IndexedCanvas canvas)
    {
        asking = false;
        savedColors = [.. colors];
        savedHead = head;
        savedBody = body;
        savedSize = size;
        DrawIcon(canvas, OldRow);
        text.DisplayString(canvas, 8, 6, White, 0, OldText);
        text.DisplayString(canvas, 3, 10, White, 0, ReadyAction);
        text.DisplayString(canvas, 8, 12, White, 0, NewText);
        text.DisplayString(canvas, 3, 16, White, 0, ReadyAction);
        SetMenu(canvas, 1);
    }

    // chargen.pas:1357-1363 ShowIconFrames and 1410-1412: both poses, over black.
    private void DrawIcon(IndexedCanvas canvas, int top)
    {
        canvas.Fill(FirstPoseColumn, top, SecondPoseColumn + 24 - FirstPoseColumn, 24, 0);
        // chargen.pas (DKK 1383-1385) ShowIconFrames: the backing square behind each pose.
        if (art.LoadBacking() is { } backing)
        {
            canvas.Draw(backing.Pixels, backing.Width, backing.Height, FirstPoseColumn, top, IconImage.Transparent);
            canvas.Draw(backing.Pixels, backing.Width, backing.Height, SecondPoseColumn, top, IconImage.Transparent);
        }
        if (art.LoadIcon(head, body, size, colors) is not { } icon)
        {
            // Unimplemented: an icon the game data does not hold is left undrawn.
            return;
        }
        canvas.Draw(icon[0].Pixels, icon[0].Width, icon[0].Height, FirstPoseColumn, top, IconImage.Transparent);
        canvas.Draw(icon[1].Pixels, icon[1].Width, icon[1].Height, SecondPoseColumn, top, IconImage.Transparent);
    }

    // chargen.pas:1344-1369 SetIconMenu, then MenuHorizontal over the menu of the state.
    private void SetMenu(IndexedCanvas canvas, int newState)
    {
        state = newState;
        DrawIcon(canvas, NewRow);
        var choices = menu.Menu;
        choices.EnableChoices(ModeChoices[newState]);
        string words;
        switch (newState)
        {
            case 1:
                words = PartsMenu;
                break;
            case 2:
                words = PartMenu;
                break;
            case 3:
                words = ColorMenu;
                // Slots from 3 (the first color) or 2 (the second) are offered the ordinal after theirs: the first color has no Face, the
                // second no Hair.
                for (var index = which != 0 ? 2 : 3; index <= 6; index++)
                {
                    choices.Ordinals[index] = (byte)(index + 1);
                }
                choices.Ordinals[7] = 255;
                break;
            case 4:
                words = SizeMenu;
                for (var index = size == 2 ? 1 : 0; index <= 2; index++)
                {
                    choices.Ordinals[index] = (byte)(index + 1);
                }
                choices.Ordinals[3] = 255;
                break;
            default:
                words = StepMenu;
                break;
        }
        menu.Open(canvas, "", words);
    }

    public IconLook? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (!IsOpen || menu.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }
        return Answered(canvas, answer);
    }

    public IconLook? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (!IsOpen || menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return null;
        }
        if (click.Extended)
        {
            // A click beside the words is not Escape: the menu is shown again.
            if (asking)
            {
                menu.OpenYesNo(canvas, OkQuery, 0);
            }
            else
            {
                SetMenu(canvas, state);
            }
            return null;
        }
        return Answered(canvas, click.Value);
    }

    private IconLook? Answered(IndexedCanvas canvas, byte answer)
    {
        if (asking)
        {
            if (answer == 0)
            {
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                IsOpen = false;
                return new IconLook(head, body, size, colors);
            }
            Round(canvas);
            return null;
        }
        if (menu.Menu.ExtendedKey)
        {
            if (answer != EscapeKey)
            {
                // chargen.pas (CoK 1389): an extended key does nothing; the menu is shown again.
                SetMenu(canvas, state);
                return null;
            }
            // chargen.pas (CoK 1391-1470): Escape is the key the menu's Exit arm takes.
            answer = state switch { 1 => 4, 2 => 2, 3 => 7, _ => 3 };
        }
        switch (state)
        {
            case 1:
                lastState = 1;
                switch (answer)
                {
                    case 0:
                        SetMenu(canvas, 2);
                        break;
                    case 1:
                        which = 0;
                        SetMenu(canvas, 3);
                        break;
                    case 2:
                        which = 1;
                        SetMenu(canvas, 3);
                        break;
                    case 3:
                        SetMenu(canvas, 4);
                        break;
                    default:
                        return Finish(canvas);
                }
                break;
            case 2:
                lastState = 2;
                if (answer == 2)
                {
                    SetMenu(canvas, 1);
                }
                else
                {
                    partKey = answer;
                    SetMenu(canvas, 5);
                }
                break;
            case 3:
                lastState = 3;
                var next = 5;
                switch (answer)
                {
                    case 0:
                        slot = 6;
                        break;
                    case 1:
                        slot = 1;
                        break;
                    case 2:
                    case 3:
                        slot = 4;
                        break;
                    case 4:
                        slot = 5;
                        break;
                    case 5:
                        slot = 2;
                        break;
                    case 6:
                        slot = 3;
                        break;
                    default:
                        slot = 1;
                        next = 1;
                        break;
                }
                SetMenu(canvas, next);
                break;
            case 4:
                switch (answer)
                {
                    case 0:
                        size = 1;
                        break;
                    case 1:
                        size = 2;
                        break;
                    case 2:
                        savedSize = size;
                        break;
                    default:
                        size = savedSize;
                        break;
                }
                SetMenu(canvas, answer >= 2 ? 1 : 4);
                break;
            default:
                Step(canvas, answer);
                break;
        }
        return null;
    }

    // chargen.pas:1473-1530: Next and Prev step the part or the color, Keep settles it, Exit puts the saved one back.
    private void Step(IndexedCanvas canvas, byte answer)
    {
        if (lastState == 2)
        {
            ref var value = ref partKey == 0 ? ref head : ref body;
            var maximum = partKey == 0 ? art.MaximumHead : art.MaximumBody;
            switch (answer)
            {
                case 0:
                    value = value < maximum ? (byte)(value + 1) : (byte)0;
                    break;
                case 1:
                    value = value > 0 ? (byte)(value - 1) : maximum;
                    break;
                case 2:
                    if (partKey == 0)
                    {
                        savedHead = head;
                    }
                    else
                    {
                        savedBody = body;
                    }
                    break;
                default:
                    if (partKey == 0)
                    {
                        head = savedHead;
                    }
                    else
                    {
                        body = savedBody;
                    }
                    break;
            }
            SetMenu(canvas, answer >= 2 ? lastState : 5);
            return;
        }
        var low = colors[slot - 1] & 0x0F;
        var high = (colors[slot - 1] & 0xF0) >> 4;
        switch (answer)
        {
            case 0:
                if (which != 0)
                {
                    high = (high + 1) % 16;
                }
                else
                {
                    low = (low + 1) % 16;
                }
                colors[slot - 1] = (byte)(high << 4 | low);
                break;
            case 1:
                if (which != 0)
                {
                    high = (high - 1) & 0x0F;
                }
                else
                {
                    low = (low - 1) & 0x0F;
                }
                colors[slot - 1] = (byte)(high << 4 | low);
                break;
            case 2:
                savedColors = [.. colors];
                break;
            default:
                colors = [.. savedColors];
                break;
        }
        SetMenu(canvas, answer >= 2 ? lastState : 5);
    }

    // chargen.pas:1451-1460: what was kept stands, and "is this icon ok?" asks.
    private IconLook? Finish(IndexedCanvas canvas)
    {
        head = savedHead;
        body = savedBody;
        size = savedSize;
        colors = [.. savedColors];
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        asking = true;
        menu.OpenYesNo(canvas, OkQuery, 0);
        return null;
    }
}
