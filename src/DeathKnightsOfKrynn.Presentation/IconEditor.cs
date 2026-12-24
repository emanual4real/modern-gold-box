using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the icon editor settled on.</summary>
public sealed record IconEditorResult(byte Head, byte Body, byte Size, IReadOnlyList<byte> Colors);

/// <summary>
/// chargen.pas:CustomizeIcon (1331-1470): the combat icon's editor. The old icon and the new one are drawn as their two poses; the menus
/// pick the head or the weapon (body) to step through, the two colors of each part, or the size, with Keep and Exit to settle or undo each
/// step; at the end "is this icon ok?" repeats the editor on No. Each key is fed in, so the update loop never blocks.
/// </summary>
// PORT DEFECT: chargen.pas:1371-1373 draw the old and new icons over a tile of the combat map (slot 28) in the colors of the combat palette;
// this draws slot 28 (COMSPR entry 15, gameinit.pas:225-226) but in the port's own palette, not the combat palette's.
// PORT DEFECT: chargen.pas:1423-1433 refuse the colors and the second color on a CGA display; there is no CGA mode here.
public sealed class IconEditor(CanvasText text, HorizontalMenuView menu, DkkGraphics graphics, DkkFrames frames)
{
    public const string PartsMenu = "Parts 1st-color 2nd-color Size Exit";
    public const string PartMenu = "Head Weapon Exit";
    public const string ColorMenu = "Weapon Body Hair Face Shield Arm Leg Exit";
    public const string SizeMenu = "Small Large Keep Exit";
    public const string StepMenu = "Next Prev Keep Exit";
    public const string OldText = "old";
    public const string NewText = "new";
    public const string ReadyAction = "ready   action";
    public const string OkQuery = "is this icon ok? ";
    public const byte MaximumHead = 13;
    public const byte MaximumBody = 31;
    private const byte White = 15;
    private const byte HighlightEntry = 15;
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
    private IReadOnlyList<int> moons = [0, 0, 0];

    public bool IsOpen { get; private set; }

    /// <summary>chargen.pas:1371-1374: the window frame, then the first round of the editor.</summary>
    public void Begin(IndexedCanvas canvas, Appearance appearance, IReadOnlyList<int> moonPhases)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(appearance);
        moons = moonPhases;
        head = appearance.IconHead;
        body = appearance.IconBody;
        size = appearance.IconSize is 2 ? (byte)2 : (byte)1;
        colors = appearance.IconColors.Take(6).Concat(Enumerable.Repeat((byte)0, 6)).Take(6).ToArray();
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, moons);
        IsOpen = true;
        Round(canvas);
    }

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
        // chargen.pas:1383-1385 ShowIconFrames: the highlight square (animation slot 28) behind each pose.
        if (TryLoadHighlight() is { } highlight)
        {
            canvas.Draw(highlight.Pixels, highlight.Width, highlight.Height, FirstPoseColumn, top, IconImage.Transparent);
            canvas.Draw(highlight.Pixels, highlight.Width, highlight.Height, SecondPoseColumn, top, IconImage.Transparent);
        }
        IconImage[] icon;
        try
        {
            icon = graphics.LoadCharIcon(head, body, size, colors);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidDataException or IndexOutOfRangeException)
        {
            // Unimplemented: an icon the archives do not hold is left undrawn.
            return;
        }
        canvas.Draw(icon[0].Pixels, icon[0].Width, icon[0].Height, FirstPoseColumn, top, IconImage.Transparent);
        canvas.Draw(icon[1].Pixels, icon[1].Width, icon[1].Height, SecondPoseColumn, top, IconImage.Transparent);
    }

    private IconImage? TryLoadHighlight()
    {
        try
        {
            return graphics.LoadCombatOverlay(HighlightEntry);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidDataException or IndexOutOfRangeException)
        {
            // Unimplemented: a COMSPR archive that is missing leaves the icons without their highlight.
            return null;
        }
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

    public IconEditorResult? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (!IsOpen || menu.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }
        return Answered(canvas, answer);
    }

    public IconEditorResult? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (!IsOpen || menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return null;
        }
        return Answered(canvas, click.Value);
    }

    private IconEditorResult? Answered(IndexedCanvas canvas, byte answer)
    {
        if (asking)
        {
            if (answer == 0)
            {
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                IsOpen = false;
                return new IconEditorResult(head, body, size, colors);
            }
            Round(canvas);
            return null;
        }
        if (menu.Menu.ExtendedKey)
        {
            // chargen.pas:1405-1407: an extended key does nothing; the menu is shown again.
            SetMenu(canvas, state);
            return null;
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
            var maximum = partKey == 0 ? MaximumHead : MaximumBody;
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
    private IconEditorResult? Finish(IndexedCanvas canvas)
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
