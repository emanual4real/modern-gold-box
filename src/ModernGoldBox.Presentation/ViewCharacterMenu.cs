using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The words of the View Character menu, in the order of their ordinals (gdconsts.pas:viewMenu, DKK 1207).</summary>
public enum ViewCharacterWord
{
    Items,
    Spells,
    Trade,
    Deposit,
    Drop,
    Heal,
    Cure,
    Exit,
}

/// <summary>What decides which words the View Character menu offers (viewchar.pas:ViewCharMenu, CoK 321-386; DKK 315-392).</summary>
/// <param name="HasItems">The character carries items.</param>
/// <param name="HasSpells">The character has spells memorized.</param>
/// <param name="HasMoney">The character has coins the game lets it drop.</param>
/// <param name="MayTrade">A player character (or one out of play or animated), not in combat.</param>
/// <param name="InVault">Deposit takes Drop's place (DKK's bank; a game without a vault never sets it).</param>
/// <param name="CanHeal">A Paladin may lay on hands.</param>
/// <param name="CanCure">A Paladin may cure disease.</param>
public readonly record struct ViewCharacterOffer(
    bool HasItems, bool HasSpells, bool HasMoney, bool MayTrade, bool InVault, bool CanHeal, bool CanCure);

/// <summary>
/// The bottom line of the character sheet: "Items Spells Trade Deposit Drop Heal Cure Exit", offering the words that apply, on the shared
/// <see cref="HorizontalMenuView"/>. It opens on the word last used, as DKK's does (<c>savedChoice</c>); Escape is Exit.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menu for both games (compare/viewchar.md VC-2 shared Deposit, VC-3 remembers the last word). CoK's
// source builds the words as a string and opens on the first each time (viewchar.pas:321-386).
public sealed class ViewCharacterMenu
{
    public const string Words = "Items Spells Trade Deposit Drop Heal Cure Exit";

    private readonly HorizontalMenuView view;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private ViewCharacterOffer offer;
    private int lastChoice = 1;

    public ViewCharacterMenu(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        view = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The next opening starts on the first word (a new View of a character).</summary>
    // DECIDED (user, 2026-12-24, both games): entering View starts on the first word; the word last used is kept only while the same View
    // goes on (back from Items, Spells or Drop), as DKK's savedChoice does (VC-3).
    public void ResetChoice() => lastChoice = 1;

    /// <summary>The offer the menu is open with, to tell when the character changes what applies.</summary>
    public ViewCharacterOffer Offer => offer;

    /// <summary>The words offered for a character, in menu order.</summary>
    public static IReadOnlyList<ViewCharacterWord> WordsFor(ViewCharacterOffer offer)
    {
        var words = new List<ViewCharacterWord>();
        if (offer.HasItems)
        {
            words.Add(ViewCharacterWord.Items);
        }
        if (offer.HasSpells)
        {
            words.Add(ViewCharacterWord.Spells);
        }
        if (offer is { MayTrade: true, HasMoney: true })
        {
            words.Add(ViewCharacterWord.Trade);
        }
        if (offer.HasMoney)
        {
            words.Add(offer.InVault ? ViewCharacterWord.Deposit : ViewCharacterWord.Drop);
        }
        if (offer.CanHeal)
        {
            words.Add(ViewCharacterWord.Heal);
        }
        if (offer.CanCure)
        {
            words.Add(ViewCharacterWord.Cure);
        }
        words.Add(ViewCharacterWord.Exit);
        return words;
    }

    /// <summary>Opens the menu on the word last used, or the first when that word is not offered now.</summary>
    public void Open(IndexedCanvas canvas, ViewCharacterOffer newOffer)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        offer = newOffer;
        var table = view.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        byte count = 0;
        foreach (var word in WordsFor(newOffer))
        {
            table.AppendChoice((byte)word, ref count);
        }
        table.SelectedChoice = lastChoice <= count ? lastChoice : 1;
        view.Open(canvas, string.Empty, Words, allowExitKeys: true);
    }

    /// <summary>The word a key chose, or null (the menu stays open, or opens again after a key it does not use).</summary>
    public ViewCharacterWord? PressKey(IndexedCanvas canvas, char key, bool extended) =>
        Answer(canvas, view.PressKey(canvas, key, extended), view.Menu.ExtendedKey);

    public ViewCharacterWord? PressClick(IndexedCanvas canvas, int column, int row)
    {
        var click = view.PressClick(canvas, column, row, context);
        return click is { } value ? Answer(canvas, value.Value, value.Extended) : null;
    }

    private ViewCharacterWord? Answer(IndexedCanvas canvas, byte? value, bool extended)
    {
        if (value is not { } answer)
        {
            return null;
        }
        lastChoice = Math.Max(1, view.Menu.SelectedChoice);
        if (extended)
        {
            if (answer == 27)
            {
                return ViewCharacterWord.Exit;
            }
            Open(canvas, offer);
            return null;
        }
        return answer <= (byte)ViewCharacterWord.Exit ? (ViewCharacterWord)answer : null;
    }
}
