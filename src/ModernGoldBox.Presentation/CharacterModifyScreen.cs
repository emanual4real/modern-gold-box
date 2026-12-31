using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The character one game is modifying.</summary>
public interface ICharacterModifyHost
{
    /// <summary>Only a character still as it was created can be modified.</summary>
    bool CanModify { get; }

    string Name { get; }

    void SetName(string name);

    void DrawSheet(IndexedCanvas canvas);

    /// <summary>One of the six abilities (fields 0 to 5), marked as the field being changed or not.</summary>
    void PrintStat(IndexedCanvas canvas, int stat, bool active);

    void PrintHitPoints(IndexedCanvas canvas, bool active);

    /// <summary>The combat numbers, worked out again.</summary>
    void PrintCombatStats(IndexedCanvas canvas);

    /// <summary>Raises or lowers an ability (0 to 5) or the hit points (<see cref="CharacterModifyScreen.HitPointsField"/>).</summary>
    void Adjust(int field, bool increase);

    /// <summary>Puts back what the character had when the screen opened.</summary>
    void Restore();

    /// <summary>Keeps the changes; the screen asks only with a name a character can have.</summary>
    void Keep();

    double MessageMilliseconds { get; }

    /// <summary>A click on the name, the hit points or an ability moves to it (CoK and DKK; PoR has no mouse here).</summary>
    bool ClicksFields => true;
}

/// <summary>chargen.pas:ModifyCharacterMenu (CoK 887-1152, DKK 895-1198) for the member already picked.</summary>
// DECIDED (user, 2026-12-27): in the name field Escape abandons the changes and Enter moves on, as in CoK; DKK chargen.pas:944-1060
// repeats the last menu choice for both.
// DECIDED (user, 2026-12-27): Left and Right move the name cursor. Both sources ignore them there; CoK's port already moved it.
public sealed class CharacterModifyScreen(CanvasText text, InterfaceState interfaceState, ICharacterModifyHost host)
    : FlowScreen(text, interfaceState)
{
    public const string ModifyQuery = "Modify : ";
    public const string ModifyWords = "Add Subtract Keep Exit";
    public const string CantBeModified = " can't be modified.";

    /// <summary>The fields after the six abilities: the name, then the hit points (chargen.pas:911).</summary>
    public const int NameField = 6;

    public const int HitPointsField = 7;

    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte White = 15;
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Left = 75;
    private const byte Right = 77;
    private const byte Down = 80;
    private const byte Delete = 83;

    // chargen.pas digitKeys: '1'..'9' as the keypad's scan codes.
    private static readonly byte[] DigitKeys = [79, 80, 81, 75, 32, 77, 71, 72, 73];

    private NameEdit edit = new("", 1);

    protected override MenuClickContext ClickContext()
    {
        var context = base.ClickContext();
        context.ModifyActive = host.ClicksFields;
        return context;
    }

    // gameio.pas:TranslateMouse: in the name field a click is read as Enter.
    protected override char? ClickKey => host.ClicksFields ? '\r' : null;

    protected override IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        if (!host.CanModify)
        {
            // PORT DEFECT: CoK chargen.pas:930 and DKK chargen.pas:929-934 print the message in yellow; it shows in the bottom line's
            // own colour.
            foreach (var step in BottomLine(canvas, host.Name + CantBeModified, host.MessageMilliseconds))
            {
                yield return step;
            }
            yield break;
        }

        host.DrawSheet(canvas);
        edit = new NameEdit(host.Name, 1);
        DrawField(canvas, HitPointsField, active: false);
        var field = 0;
        // GDVars.modifyMouseRow: the field last clicked, until an arrow moves the field.
        int? clickedField = null;
        DrawField(canvas, field, active: true);
        while (true)
        {
            var moveTo = field;
            var leave = false;
            if (field == NameField)
            {
                yield return WaitForKey();
                var (key, extended) = Key;
                if (!extended && key is (>= '1' and <= '9') or '\\')
                {
                    key = (char)DigitKeys[key == '\\' ? 6 : key - '1'];
                    extended = true;
                }
                DrawField(canvas, field, active: false);
                if (extended)
                {
                    switch ((byte)key)
                    {
                        case Delete:
                            Rename(edit.Delete());
                            break;
                        case Left:
                            edit = edit with { Cursor = edit.Cursor <= 1 ? edit.Name.Length : edit.Cursor - 1 };
                            break;
                        case Right:
                            edit = edit with { Cursor = edit.Cursor >= edit.Name.Length ? 1 : edit.Cursor + 1 };
                            break;
                        case Down:
                            clickedField = null;
                            moveTo = Next(field);
                            break;
                        case Up:
                            clickedField = null;
                            moveTo = Previous(field);
                            break;
                        case Escape:
                            leave = true;
                            break;
                    }
                }
                else if (key == (char)Escape)
                {
                    leave = true;
                }
                else if (key == '\r')
                {
                    moveTo = Next(field);
                }
                else
                {
                    Rename(key == '\b' ? edit.Backspace() : edit.Type(key));
                }
            }
            else
            {
                Menu.Menu.EnableChoices(3);
                Menu.Menu.SelectedChoice = 1;
                Menu.Open(canvas, ModifyQuery, ModifyWords);
                yield return WaitForRow();
                DrawField(canvas, field, active: false);
                if (ClickedModify)
                {
                    // CoK chargen.pas:986-987, DKK 1042-1043.
                    // SOURCE DEFECT: menucore.pas:365-384 (DKK) leaves modifyMouseRow as it was for a click beside the fields on their rows,
                    // so that click goes back to the field last clicked; kept.
                    clickedField = ClickedModifyRow ?? clickedField;
                    moveTo = clickedField ?? field;
                }
                else if (Extended)
                {
                    if (Answer is Down or Up)
                    {
                        clickedField = null;
                    }
                    moveTo = Answer switch { Down => Next(field), Up => Previous(field), _ => field };
                    leave = Answer == Escape;
                }
                else if (Answer is 0 or 1)
                {
                    host.Adjust(field, increase: Answer == 0);
                }
                else if (Answer == 2)
                {
                    // DECIDED (user, 2026-12-28): a name with no letter, digit, '-' or '_' is not kept, and the screen stays.
                    // DKK chargen.pas:895-1198 keeps any name.
                    if (CharacterFileStem.Create(edit.Name).Length > 0)
                    {
                        host.Keep();
                        yield break;
                    }
                }
                else
                {
                    leave = Answer == 3;
                }
            }

            if (leave)
            {
                host.Restore();
                host.PrintCombatStats(canvas);
                yield break;
            }
            field = moveTo;
            host.PrintCombatStats(canvas);
            DrawField(canvas, field, active: true);
        }
    }

    private static int Next(int field) => field >= HitPointsField ? 0 : field + 1;

    private static int Previous(int field) => field <= 0 ? HitPointsField : field - 1;

    private void Rename(NameEdit changed)
    {
        edit = changed;
        host.SetName(edit.Name);
    }

    private void DrawField(IndexedCanvas canvas, int field, bool active)
    {
        switch (field)
        {
            case < NameField:
                host.PrintStat(canvas, field, active);
                break;
            case HitPointsField:
                host.PrintHitPoints(canvas, active);
                break;
            default:
                if (!active)
                {
                    Text.DisplayString(canvas, 1, 1, LightGreen, 0, edit.Name);
                    break;
                }
                Text.PrintSpaces(canvas, edit.Name.Length + 1, 1, 0, 1);
                Text.DisplayString(canvas, 1, 1, LightMagenta, 0, edit.Name);
                var at = edit.Cursor - 1;
                var under = at >= 0 && at < edit.Name.Length ? edit.Name[at] : ' ';
                Text.DisplayString(canvas, edit.Cursor, 1, White, 0, under == ' ' ? "%" : under.ToString());
                break;
        }
    }
}
