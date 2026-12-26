using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// View Character on the shared canvas, for any screen that runs a <see cref="CharacterViewSession"/> (the party menu and the camp): the
/// sheet (viewchar.pas:DisplayChar), its bottom line, the item list, the coin list of Drop and Trade, the amount prompt and the item
/// questions. The screen says when the view applies and what Enter and Escape do.
/// </summary>
internal sealed class CharacterViewCanvas(
    IndexedCanvas canvas,
    CanvasText? text,
    InterfaceState interfaceState,
    Func<CharacterViewSession?> viewOf,
    Func<bool> viewIsUp,
    Func<bool> confirmationShown,
    Action activate,
    Action cancel)
{
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();
    private CharacterSheetPanel? sheetPanel;
    private ViewCharacterMenu? viewMenu;
    private ItemListMenu? itemMenu;
    private CoinListMenu? coinMenu;
    private SpellListMenu? spellList;
    private bool spellListShown;
    private YesNoPrompt? questionPrompt;
    private PartyTargetPrompt? targetPrompt;
    private bool targetShown;
    private string targetQuery = string.Empty;
    private bool viewMenuShown;
    // True while the view has been in the sheet's own mode since the last frame; the coin menu and the amount prompt write over
    // the bottom line while the sheet stays up, so on the way back the menu must be drawn again.
    private bool sheetModeSeen;
    private bool itemMenuShown;
    private bool coinMenuShown;
    private bool questionShown;
    private string itemMenuSignature = string.Empty;
    private string coinMenuSignature = string.Empty;

    private CharacterViewSession? View => text is not null && viewIsUp() ? viewOf() : null;

    /// <summary>The sheet of View Character is the shared panel's, drawn in the canvas.</summary>
    public bool SheetOn => View is { Mode: CharacterViewMode.Sheet or CharacterViewMode.MoneyTypes or CharacterViewMode.MoneyAmount };

    /// <summary>The item list of View Character is the shared vertical menu's (viewchar.pas:UseItemMenu).</summary>
    public bool ItemsOn => View is { Mode: CharacterViewMode.Items } view && view.ItemRows.Count > 0;

    public bool CoinsOn => View is { Mode: CharacterViewMode.MoneyTypes };

    /// <summary>Spells in Memory is up: its title and list are the canvas's, the frame the text grid's.</summary>
    public bool SpellsOn => View is { Mode: CharacterViewMode.Spells, SpellMenu: not null };

    /// <summary>
    /// True while one of the canvas's menus is up and reads the keys itself; the typed text of the same key must not reach the view as
    /// well. The amount prompt is the exception: it takes typed digits.
    /// </summary>
    public bool TakesKeys =>
        (viewMenuShown || itemMenuShown || coinMenuShown || targetShown || questionShown || spellListShown) &&
        View?.AcceptsTextInput != true;

    /// <summary>The question after an item action (Drop It? / Is It a Deal? / is it Okay to lose it?), once its message has been shown.</summary>
    public bool QuestionOn => View is { Mode: CharacterViewMode.Confirmation, SelectedItem: not null } && confirmationShown();

    /// <summary>Trade with whom, Trade to, or Heal whom: the party roster (the grid's) and the query on the bottom line.</summary>
    public bool TargetOn => View is { Mode: CharacterViewMode.ItemTarget or CharacterViewMode.MoneyTarget or CharacterViewMode.HealTarget };

    public bool TargetShown => targetShown;

    public bool ViewMenuShown => viewMenuShown;

    public bool QuestionShown => questionShown;

    /// <summary>Tracks the mouse button; the screen calls it once a frame.</summary>
    public void TrackPointer(MouseState mouse) => pointer.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);

    /// <summary>Turns off a menu the moment the view leaves its mode.</summary>
    public void Forget()
    {
        if (View?.Mode != CharacterViewMode.Sheet)
        {
            sheetModeSeen = false;
        }
        if (View is null)
        {
            viewMenu?.ResetChoice();
        }
        if (spellListShown && !SpellsOn)
        {
            spellListShown = false;
        }
        if (coinMenuShown && !CoinsOn)
        {
            coinMenuShown = false;
        }
        if (itemMenuShown && !ItemsOn)
        {
            itemMenuShown = false;
        }
        if (viewMenuShown && !SheetOn)
        {
            viewMenuShown = false;
        }
        if (questionShown && !QuestionOn)
        {
            questionShown = false;
        }
        if (targetShown && !TargetOn)
        {
            targetShown = false;
        }
    }

    /// <summary>Keeps the menus in step with the view; true when one of them is up and takes the input.</summary>
    public bool Sync()
    {
        Forget();
        var view = View;
        if (view is null)
        {
            return false;
        }
        if (SpellsOn)
        {
            spellList ??= new SpellListMenu(text!);
            if (!spellListShown || !spellList.IsOpen)
            {
                spellList.Open(
                    canvas,
                    view.Character.Identity.Name,
                    CreatureNameColor.For(view.Character),
                    view.Title,
                    view.SpellMenu!.Members.Select(member => new VerticalMenuRow(member.Text, member.IsLabel)).ToArray());
            }
            spellListShown = true;
            return true;
        }
        if (CoinsOn)
        {
            coinMenu ??= new CoinListMenu(text!);
            var signature = string.Join('|', view.MoneyRows);
            if (!coinMenuShown || !coinMenu.IsOpen || signature != coinMenuSignature)
            {
                coinMenuSignature = signature;
                coinMenu.Open(canvas, view.MoneyRows, view.Selection);
            }
            coinMenuShown = true;
            return true;
        }
        if (ItemsOn)
        {
            itemMenu ??= new ItemListMenu(text!);
            var words = ItemWords(view);
            var signature = string.Join('|', view.ItemRows) + "\u0001" + string.Join('|', words);
            if (!itemMenuShown || !itemMenu.IsOpen || signature != itemMenuSignature)
            {
                var top = itemMenuShown ? itemMenu.PageTop : 0;
                itemMenuSignature = signature;
                itemMenu.Open(canvas, view.ItemRows, words, top, view.ItemSelection);
            }
            itemMenuShown = true;
            return true;
        }
        if (view is { Mode: CharacterViewMode.Sheet })
        {
            viewMenu ??= new ViewCharacterMenu(text!);
            var offer = view.SheetOffer;
            if (!viewMenuShown || !viewMenu.IsOpen || viewMenu.Offer != offer || !sheetModeSeen)
            {
                viewMenu.Open(canvas, offer);
            }
            sheetModeSeen = true;
            viewMenuShown = true;
            return true;
        }
        if (TargetOn)
        {
            var query = view.Mode switch
            {
                CharacterViewMode.ItemTarget => "Trade with Whom?",
                CharacterViewMode.HealTarget => "Heal whom?",
                _ => "trade to?",
            };
            targetPrompt ??= new PartyTargetPrompt(text!);
            if (!targetShown || !targetPrompt.IsOpen || targetQuery != query)
            {
                targetQuery = query;
                targetPrompt.Open(canvas, query);
            }
            targetShown = true;
            return true;
        }
        if (QuestionOn)
        {
            var question = view.ConfirmationPrompt;
            questionPrompt ??= new YesNoPrompt(text!);
            if (!questionShown || !questionPrompt.IsOpen || questionPrompt.Query != question)
            {
                questionPrompt.Open(canvas, question, Math.Clamp(view.Selection, 0, 1));
            }
            questionShown = true;
            return true;
        }
        return false;
    }

    private static IReadOnlyList<string> ItemWords(CharacterViewSession view) =>
        view.ItemActionOptions.Where(word => word != "Exit").ToArray();

    /// <summary>One frame of input for the menu that <see cref="Sync"/> found.</summary>
    public void Update(Func<Keys, bool> pressed, MouseState mouse, int viewportX, int viewportY, int viewportWidth, int viewportHeight)
    {
        var view = View;
        if (view is null)
        {
            return;
        }
        var clicked = pointer.IsPressed(true) && viewportWidth > 0 &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out _, out _);
        int column = 0;
        int row = 0;
        if (clicked)
        {
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out column, out row);
        }
        var key = clicked ? null : SharedMenuKeys.Of(pressed);
        if (spellListShown && SpellsOn)
        {
            var left = clicked ? spellList!.PressClick(canvas, column, row)
                : key is { } k && spellList!.PressKey(canvas, k.Character, k.Extended);
            if (left)
            {
                cancel();
            }
            return;
        }
        if (coinMenuShown && CoinsOn)
        {
            var result = clicked ? coinMenu!.PressClick(canvas, column, row)
                : key is { } k ? coinMenu!.PressKey(canvas, k.Character, k.Extended) : null;
            if (result is null)
            {
                return;
            }
            if (result.Row is not { } picked)
            {
                cancel();
                return;
            }
            view.MoveSelection(picked - view.Selection);
            if (view.MoneyActionSelection != 0)
            {
                view.MoveMoneyActionSelection(-view.MoneyActionSelection);
            }
            activate();
            return;
        }
        if (itemMenuShown && ItemsOn)
        {
            var result = clicked ? itemMenu!.PressClick(canvas, column, row)
                : key is { } k ? itemMenu!.PressKey(canvas, k.Character, k.Extended) : null;
            if (result is null)
            {
                return;
            }
            if (result.Row is not { } picked)
            {
                cancel();
                return;
            }
            view.MoveSelection(picked - view.Selection);
            view.MoveItemActionSelection(result.Key - view.ItemActionSelection);
            activate();
            return;
        }
        if (viewMenuShown && view.Mode == CharacterViewMode.Sheet)
        {
            ViewCharacterWord? word = clicked ? viewMenu!.PressClick(canvas, column, row)
                : key is { } k ? viewMenu!.PressKey(canvas, k.Character, k.Extended) : null;
            if (word is not { } chosen)
            {
                return;
            }
            var index = view.Options.ToList().IndexOf(chosen.ToString());
            if (index >= 0)
            {
                view.MoveSelection(index - view.Selection);
                activate();
            }
            return;
        }
        if (targetShown && TargetOn)
        {
            var answer = clicked ? targetPrompt!.PressClick(canvas, column, row)
                : key is { } k ? targetPrompt!.PressKey(canvas, k.Character, k.Extended) : PartyTargetAnswer.None;
            switch (answer)
            {
                case PartyTargetAnswer.Select:
                    if (view.MoneyActionSelection != 0)
                    {
                        view.MoveMoneyActionSelection(-view.MoneyActionSelection);
                    }
                    activate();
                    break;
                case PartyTargetAnswer.Cancel:
                    cancel();
                    break;
                case PartyTargetAnswer.Next:
                    view.MoveSelection(1);
                    break;
                case PartyTargetAnswer.Previous:
                    view.MoveSelection(-1);
                    break;
            }
            return;
        }
        if (questionShown && QuestionOn)
        {
            bool? answer = clicked ? questionPrompt!.PressClick(canvas, column, row)
                : key is { } k ? questionPrompt!.PressKey(canvas, k.Character, k.Extended) : null;
            if (answer is { } yes)
            {
                // Activate reads Selection: 0 is Yes, 1 is No.
                view.MoveSelection((yes ? 0 : 1) - view.Selection);
                activate();
            }
        }
    }

    /// <summary>The parts of the frame (pixels) the view draws in the canvas; <paramref name="toastShowing"/> holds back the bottom line.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> Regions(bool toastShowing)
    {
        var cell = CanvasText.CellSize;
        if (spellListShown && SpellsOn)
        {
            var body = (cell, cell, 38 * cell, 22 * cell, true);
            return toastShowing ? [body] : [body, (0, 24 * cell, canvas.Width, cell, false)];
        }
        if (itemMenuShown && itemMenu is { IsOpen: true } && ItemsOn)
        {
            var itemRegions = new List<(int X, int Y, int Width, int Height, bool Transparent)>
            {
                (ItemListMenu.Left * cell, ItemListMenu.Top * cell, (ItemListMenu.Right - ItemListMenu.Left + 1) * cell,
                    (ItemListMenu.Bottom - ItemListMenu.Top + 1) * cell, false),
            };
            if (!toastShowing)
            {
                itemRegions.Add((0, 24 * cell, canvas.Width, cell, false));
            }
            return itemRegions;
        }
        if (SheetOn)
        {
            // The sheet's texts over the frame the text grid draws (the canvas pixels of color 0 show it).
            var sheetRegion = (cell, cell, 38 * cell, 22 * cell, true);
            var bottomLine = (0, 24 * cell, canvas.Width, cell, false);
            if (viewMenuShown && viewMenu is { IsOpen: true } && !toastShowing)
            {
                return [sheetRegion, bottomLine];
            }
            // The coin menu's bottom line, and the amount's question and digits (money.pas:InputNumberMax).
            var coins = View is { Mode: CharacterViewMode.MoneyTypes or CharacterViewMode.MoneyAmount };
            return coins && !toastShowing ? [sheetRegion, bottomLine] : [sheetRegion];
        }
        if (targetShown && targetPrompt is { IsOpen: true })
        {
            return toastShowing ? [] : [(0, 24 * cell, canvas.Width, cell, false)];
        }
        if (questionShown && questionPrompt is { IsOpen: true })
        {
            return toastShowing ? [] : [(0, 24 * cell, canvas.Width, cell, false)];
        }
        return [];
    }

    /// <summary>Draws the sheet and the amount prompt into the canvas; false when the sheet is not up.</summary>
    public bool DrawSheet()
    {
        if (!SheetOn || View is not { } view)
        {
            return false;
        }
        sheetPanel ??= new CharacterSheetPanel(text!, new PartyRosterPanel(text!));
        // While the money menus draw in the money box, the box is theirs: it is neither cleared nor drawn again.
        var sheetMode = view.Mode == CharacterViewMode.Sheet;
        if (sheetMode)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        }
        var contents = CharacterSheetContentsBuilder.Build(view.Character, view.Sheet);
        sheetPanel.Draw(canvas, contents, interfaceState, drawMoney: sheetMode);
        if (view.Mode == CharacterViewMode.MoneyAmount)
        {
            // money.pas:InputNumberMax (CoK 216-262): the question in light green and the digits in white, on the bottom line.
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            var prompt = view.MoneyAmountPrompt;
            text!.DisplayString(canvas, 0, 24, 10, 0, prompt);
            text.DisplayString(canvas, prompt.Length, 24, 15, 0, view.TextInput);
        }
        return true;
    }
}
