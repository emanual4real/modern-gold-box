using ModernGoldBox.Core.Scripting;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What one key or click did to a script menu.</summary>
/// <param name="Choice">The number of the chosen word, which ends the menu; null while the menu stays up.</param>
/// <param name="MemberKey">72 (Up) or 80 (Down) when the current party member is to change; otherwise 0.</param>
/// <param name="Member">The place, from 0, of the party member a click on the party list makes current; null otherwise.</param>
public readonly record struct ScriptMenuAnswer(int? Choice, byte MemberKey = 0, int? Member = null);

/// <summary>
/// The loop of a script's horizontal menu (eclmenu.pas:MenuHorizontalCharacterSelect, CoK 938-966, DKK 762-785) and of its party member
/// prompt (charhlp.pas:SelectChar, CoK 1683-1735, DKK 1657-1717), one key or click at a time.
/// </summary>
// DECIDED (user, 2026-12-27), for both games (docs/dev/krynn/dkk/compare/menucore.md, SM-1 to SM-4):
// Up and Down always change the current member; DKK eclmenu.pas:775-781 does so only off the overland with wildOn 1.
// Other extended keys do nothing; CoK viewchar.pas:1104-1105 takes them to the party's first member.
// A one-word menu is drawn like any other; CoK eclvm.pas:EclHMenu draws it in white.
// Escape does nothing in the party member prompt; DKK charhlp.pas:1674 ends the prompt on it.
public sealed class ScriptMenuSelect(HorizontalMenuView view)
{
    private const byte Up = 72;
    private const byte Down = 80;
    private const byte Escape = 27;

    /// <summary>The menu of the party member prompt (gdconsts.pas:selectMenuText); its one word answers 0.</summary>
    public const string SelectWord = "~Select";

    private string query = string.Empty;
    private string words = string.Empty;
    private string options = string.Empty;
    private int count;
    private bool enterOk;
    private bool byHotkey;

    public HorizontalMenu Menu => view.Menu;

    /// <summary>The words shown after the query.</summary>
    public string Text => view.Menu.WorkMenu;

    public string Query => query;

    /// <summary>The highlighted word, from 0.</summary>
    public int Selection => view.Menu.SelectedChoice - 1;

    /// <summary>Draws the menu of the '~' words and waits for an answer.</summary>
    /// <param name="enterAllowed">Whether Escape answers 0 (the continue prompt's enterOk).</param>
    /// <param name="selection">The highlighted word, from 0.</param>
    /// <param name="answerByHotkey">
    /// CoK shows every word and answers the hotkey's place among the '~' words, 255 for none (eclmenu.pas:959-965); DKK offers as many
    /// words as there are '~' words and answers the word's number (772, 783-784). They differ only when a digit becomes a capital.
    /// </param>
    /// <param name="maximumShown">The most characters the menu string holds after preparing.</param>
    public void Open(
        IndexedCanvas canvas,
        string label,
        string menuText,
        bool enterAllowed,
        int selection = 0,
        bool answerByHotkey = false,
        int maximumShown = int.MaxValue)
    {
        (words, options, count) = ScriptMenuWords.Prepare(menuText);
        if (words.Length > maximumShown)
        {
            words = words[..maximumShown];
        }
        query = label;
        enterOk = enterAllowed;
        byHotkey = answerByHotkey;
        view.Menu.EnableChoices(byHotkey ? (byte)19 : (byte)Math.Max(0, count - 1));
        view.Menu.SelectedChoice = selection + 1;
        view.Open(canvas, query, words, allowExitKeys: true);
    }

    /// <summary>Draws the menu again with <paramref name="selection"/> highlighted, ready for the next key.</summary>
    public void Reopen(IndexedCanvas canvas, int selection)
    {
        view.Menu.SelectedChoice = selection + 1;
        view.Open(canvas, query, words, allowExitKeys: true);
    }

    /// <summary>Draws the menu's row on another canvas, with another font, without changing what waits.</summary>
    public void Draw(IndexedCanvas canvas, CanvasText text, int selection)
    {
        view.Menu.SelectedChoice = selection + 1;
        new HorizontalMenuView(text, view.Menu).Open(canvas, query, words, allowExitKeys: true);
    }

    public ScriptMenuAnswer PressKey(IndexedCanvas canvas, char key, bool extended) =>
        view.PressKey(canvas, key, extended) is { } answer ? Answer(canvas, answer, view.Menu.ExtendedKey) : default;

    /// <summary>
    /// A click. On the party list, where <paramref name="context"/> gives its place, another member becomes current
    /// (menucore.pas:HandlePartyClick, DKK 242-263, with charhlp.pas:SelectChar 1699-1705) and the current one accepts the word.
    /// </summary>
    public ScriptMenuAnswer PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (view.PressClick(canvas, column, row, context) is not { } answer)
        {
            return default;
        }
        if (answer.PartyIndex is { } member)
        {
            view.Open(canvas, query, words, allowExitKeys: true);
            return new(null, Member: member);
        }
        return Answer(canvas, answer.Value, answer.Extended);
    }

    // The menu is open again unless a word was chosen.
    private ScriptMenuAnswer Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (!extended)
        {
            if (byHotkey && answer < view.Menu.Keys.Length)
            {
                var index = options.IndexOf(view.Menu.Keys[answer]);
                return new(index < 0 ? 255 : index);
            }
            if (answer < count)
            {
                return new(answer);
            }
        }
        if (answer == Escape && enterOk)
        {
            return new(0);
        }
        view.Open(canvas, query, words, allowExitKeys: true);
        return extended && answer is Up or Down ? new(null, answer) : default;
    }
}
