using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:ModifyCharacterMenu (894-1198): the party menu's Modify Character, which sets a new character's abilities, hit points and name by hand.</summary>
// Unimplemented: the mouse (chargen.pas:998-1000, modifyMouseRow): clicking a field on the sheet does not move the field.
// Unimplemented: chargen.pas:1019-1030 take Left and Right in the name field as arrows, which the source ignores in that field (its cursor moves
// only through the stale choice of the menu, which an extended key never leaves as Add or Subtract), so the name cursor moves by typing,
// Backspace and Delete only.
public sealed partial class CampMenu
{
    public const string ModifyQuery = "Modify : ";
    public const string ModifyWords = "Add Subtract Keep Exit";
    public const string CantBeModified = " can't be modified.";

    private const byte DeleteKey = 83;
    private const byte KeypadDown = 80;
    private char modifyKey;
    private bool modifyExtended;

    // chargen.pas:1608 digitKeys: '1'..'9' as the arrow scan codes.
    private static readonly byte[] DigitKeys = [79, 80, 81, 75, 32, 77, 71, 72, 73];

    private void DisplayModifyField(IndexedCanvas canvas, int field, bool active, NameEdit edit)
    {
        var c = state.Current!;
        switch (field)
        {
            case <= 5:
                PrintStat(canvas, field, active);
                break;
            case CharacterModification.HitPointsField:
                panel.PrintHitPoints(canvas, c, 31, 3, active, false);
                break;
            default:
                if (active)
                {
                    text.PrintSpaces(canvas, edit.Name.Length + 1, 1, 0, 1);
                    text.DisplayString(canvas, 1, 1, LightMagenta, 0, edit.Name);
                    var at = edit.Cursor - 1;
                    var under = at >= 0 && at < edit.Name.Length ? edit.Name[at] : ' ';
                    text.DisplayString(canvas, edit.Cursor, 1, White, 0, under == ' ' ? "%" : under.ToString());
                }
                else
                {
                    text.DisplayString(canvas, 1, 1, LightGreen, 0, edit.Name);
                }
                break;
        }
    }

    private IEnumerable<bool> ModifyCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is not { } member)
        {
            yield break;
        }
        if (!CharacterModification.IsModifiable(member))
        {
            // PORT DEFECT: chargen.pas:929-934 print the message in yellow and pause; the port uses the bottom line's own colour.
            BeginBottomLine(canvas, member.Identity.Name + CantBeModified);
            yield return true;
            yield break;
        }

        DisplayChar(canvas);
        var saved = CharacterModification.Snapshot(member);
        var edit = new NameEdit(member.Identity.Name, 1);
        var field = CharacterModification.HitPointsField;
        DisplayModifyField(canvas, field, false, edit);
        field = 0;
        DisplayModifyField(canvas, field, true, edit);
        while (true)
        {
            bool extended;
            byte key = 0;
            byte choice = 0;
            if (field == CharacterModification.NameField)
            {
                mode = Mode.ModifyKey;
                yield return true;
                var typed = modifyKey;
                extended = false;
                if (typed is (>= '1' and <= '9') or '\\')
                {
                    typed = typed == '\\' ? '7' : (char)DigitKeys[typed - '1'];
                    extended = true;
                }
                else if (modifyExtended)
                {
                    extended = true;
                }
                if (!extended && typed == (char)Escape)
                {
                    typed = '\0';
                }
                key = (byte)typed;
                if (!extended)
                {
                    edit = typed == '\b' ? edit.Backspace() : edit.Type(typed);
                    state.Current = state.Current! with { Identity = state.Current.Identity with { Name = edit.Name } };
                }
            }
            else
            {
                menu.Menu.EnableChoices(3);
                menu.Menu.SelectedChoice = 1;
                menu.Open(canvas, ModifyQuery, ModifyWords);
                mode = Mode.Choice;
                yield return true;
                extended = choiceExtended;
                if (extended)
                {
                    key = choiceAnswer;
                }
                else
                {
                    choice = choiceAnswer;
                }
            }
            DisplayModifyField(canvas, field, false, edit);
            if (extended)
            {
                switch (key)
                {
                    case DeleteKey when field == CharacterModification.NameField:
                        edit = edit.Delete();
                        state.Current = state.Current! with { Identity = state.Current.Identity with { Name = edit.Name } };
                        break;
                    case Down:
                        field = field + 1 > CharacterModification.HitPointsField ? 0 : field + 1;
                        break;
                    case Up:
                        field = field == 0 ? CharacterModification.HitPointsField : field - 1;
                        break;
                    case Escape:
                        state.Current = CharacterModification.Restore(state.Current!, saved);
                        PrintCombatStats(canvas);
                        yield break;
                }
            }
            else
            {
                if (field != CharacterModification.NameField)
                {
                    switch (choice)
                    {
                        case 0:
                            state.Current = CharacterModification.Add(state.Current!, field);
                            break;
                        case 1:
                            state.Current = CharacterModification.Subtract(state.Current!, field);
                            break;
                        case 3:
                            state.Current = CharacterModification.Restore(state.Current!, saved);
                            PrintCombatStats(canvas);
                            yield break;
                    }
                }
                if (choice == 2 && field != CharacterModification.NameField)
                {
                    break;
                }
            }
            PrintCombatStats(canvas);
            DisplayModifyField(canvas, field, true, edit);
        }
        state.Current = CharacterModification.Finish(state.Current!);
    }
}
