using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// viewchar.pas:UseItemMenu (417-567) in the camp, with ToggleReadyItem (610-678), CheckItemAvail (398-415), ItemTradeMenu (682-703),
/// HalveItem (705-727), JoinItem (729-760) and the Drop choice. The item list is the vertical menu; each choice is a flow that waits on
/// messages and questions, then the list comes back.
/// </summary>
// The Deposit, Sell and Id words belong to the vault, the shop and the temple (state.Interface, CampTownItems.cs); no town screen hosts this menu yet.
public sealed partial class CampMenu
{
    public const string ItemsWords = "Ready Use Trade Deposit Drop Halve Join Sell Id Exit";
    public const string ItemsLabel = "Items";
    public const string ReadyItemLabel = "Ready Item";
    public const string MustBeReadied = "Must be readied";
    public const string MustBeUnreadied = "Must be unreadied";
    public const string ScribeMessage = " was going to scribe from that scroll";
    public const string TradeQuery = "Trade with Whom?";
    public const string DropYour = "Your ";
    public const string GoneForever = "will be gone forever";
    public const string Overloaded = "Overloaded";
    public const string CannotHalve = "Can't halve that";
    private const byte Yellow = 14;
    private const int NonPlayerNpc = 2;

    private int itemsIndex;
    private int itemsTop;
    private int itemsChoice = 1;
    private bool itemsRedraw;
    private bool listRedraw;
    private bool itemAvailable;
    private int chosenMember;
    private string targetQuery = TargetPrompt;

    /// <summary>viewchar.pas:417-440: the list starts at the first item with the frame to draw.</summary>
    private void StartItems(IndexedCanvas canvas)
    {
        itemsIndex = 0;
        itemsTop = 0;
        itemsChoice = 1;
        itemsRedraw = true;
        OpenItems(canvas);
    }

    // The loop of UseItemMenu from the top: it ends when the character has no items.
    private void OpenItems(IndexedCanvas canvas)
    {
        var character = state.Current!;
        if (character.Items.Count == 0)
        {
            LeaveItems(canvas);
            return;
        }
        mode = Mode.Items;
        var table = menu.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        byte count = 0;
        table.AppendChoice(0, ref count);
        var interfaceState = state.Interface;
        var mayUse = interfaceState is InterfaceState.Camping or InterfaceState.Overland or InterfaceState.View3D;
        if (state.Interface == InterfaceState.InCombat ? CombatMayUseItems : character.Enabled && !state.AntiMagic && mayUse)
        {
            table.AppendChoice(1, ref count);
        }
        var tradable = character.Identity.Npc < NonPlayerNpc || !character.Enabled || character.Status == CreatureStatus.Animated;
        if (tradable && interfaceState != InterfaceState.InCombat)
        {
            table.AppendChoice(2, ref count);
        }
        // viewchar.pas:459-462: Deposit in the vault, Drop elsewhere.
        table.AppendChoice(interfaceState == InterfaceState.InVault ? (byte)3 : (byte)4, ref count);
        if (character.Items.Count < 16)
        {
            table.AppendChoice(5, ref count);
        }
        table.AppendChoice(6, ref count);
        // viewchar.pas:464-469: Sell and Id are the shop's and the temple's.
        if (tradable && interfaceState == InterfaceState.ShopTemple)
        {
            table.AppendChoice(7, ref count);
        }
        if (interfaceState == InterfaceState.ShopTemple)
        {
            table.AppendChoice(8, ref count);
        }
        // viewchar.pas:470: Exit is always offered.
        table.AppendChoice(9, ref count);
        if (itemsRedraw)
        {
            frames.DrawTitleInset(canvas, state.MoonPhases);
            panel.DisplayCreatureName(canvas, character, 1, 1, true, state.Interface);
            text.DisplayString(canvas, character.Identity.Name.Length + 4, 1, LightGreen, 0, ItemsLabel);
            text.DisplayString(canvas, 1, 3, White, 0, ReadyItemLabel);
        }
        var detect = DetectMagic();
        var rows = character.Items.Select(item => new VerticalMenuRow(ItemNames.Build(item, true, detect), false)).ToArray();
        itemsIndex = Math.Min(itemsIndex, rows.Length - 1);
        table.SelectedChoice = itemsChoice;
        vertical.Open(canvas, "", ItemsWords, rows, 1, 5, 38, 22, true, 8, itemsTop, itemsIndex, itemsRedraw || listRedraw);
        itemsRedraw = false;
        listRedraw = false;
    }

    // The vault opens the list itself (vault.pas:77-79), and the interface is drawn again when it ends; elsewhere the sheet is.
    private bool itemsFromTown;

    // In a fight, the list opened on its own closes to the combat screen.
    private void CloseForFight()
    {
        itemsOnly = false;
        viewOnly = false;
        IsOpen = false;
        ViewClosed?.Invoke();
    }

    private void LeaveItems(IndexedCanvas canvas)
    {
        if (itemsOnly)
        {
            CloseForFight();
            return;
        }
        if (!itemsFromTown)
        {
            OpenView(canvas);
            return;
        }
        itemsFromTown = false;
        RedrawRequested = true;
        afterRedraw = Reopen;
        mode = Mode.Pause;
    }

    private void ItemsPicked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        itemsChoice = menu.Menu.SelectedChoice;
        itemsIndex = vertical.Index;
        itemsTop = vertical.Top;
        var character = state.Current!;
        if (result.Key == Escape || result.Key == 9 || result.Row is not { } row || row >= character.Items.Count)
        {
            // viewchar.pas:~500: Escape is Exit; the sheet is drawn again.
            LeaveItems(canvas);
            return;
        }
        var chosen = character.Items[row];
        if (result.Key == 1 && state.Interface == InterfaceState.InCombat && chosen.Equipped && Usable(chosen))
        {
            CombatPickedItem = row;
            CloseForFight();
            return;
        }
        var countBefore = character.Items.Count;
        flowEnd = c =>
        {
            RecalcCurrent();
            // viewchar.pas:563-565: when the number of items changed (Halve, Join, Drop, Trade), the list is drawn again.
            listRedraw = state.Current is { } current && current.Items.Count != countBefore;
            OpenItems(c);
        };
        StartFlow(canvas, ItemFlow(canvas, result.Key, character.Items[row]));
    }

    // viewchar.pas:~495: a scroll, or an item with an effect of its own.
    private static bool Usable(Item item) => ItemRules.ItemReadable(item) || (item.Effect > 0 && item.Special < 0x80);

    // CharHlp.RecalcStats(character), which ends each turn of the loop (viewchar.pas:562).
    private void RecalcCurrent()
    {
        if (state.Current is { } character && state.BaseItems is { } table)
        {
            CharacterStats.Recalculate(character, table, state.PartyMoveModifier);
        }
    }

    private IEnumerable<bool> ItemFlow(IndexedCanvas canvas, byte key, Item item)
    {
        itemsRedraw = false;
        switch (key)
        {
            case 0:
                foreach (var step in ReadyFlow(canvas, item))
                {
                    yield return step;
                }
                break;
            case 1:
                if (!item.Equipped)
                {
                    BeginBottomLine(canvas, MustBeReadied);
                    yield return true;
                }
                else if (Usable(item))
                {
                    foreach (var step in UseFlow(canvas, item))
                    {
                        yield return step;
                    }
                    itemsRedraw = true;
                }
                break;
            case 2:
                foreach (var step in AvailFlow(canvas, item))
                {
                    yield return step;
                }
                if (itemAvailable)
                {
                    foreach (var step in TradeFlow(canvas, item))
                    {
                        yield return step;
                    }
                }
                itemsRedraw = true;
                break;
            case 3:
                foreach (var step in AvailFlow(canvas, item))
                {
                    yield return step;
                }
                if (itemAvailable)
                {
                    foreach (var step in DepositFlow(canvas, item))
                    {
                        yield return step;
                    }
                }
                break;
            case 7:
                foreach (var step in AvailFlow(canvas, item))
                {
                    yield return step;
                }
                if (itemAvailable)
                {
                    foreach (var step in SellFlow(canvas, item))
                    {
                        yield return step;
                    }
                }
                break;
            case 8:
                foreach (var step in IdentifyFlow(canvas, item))
                {
                    yield return step;
                }
                break;
            case 4:
                foreach (var step in AvailFlow(canvas, item))
                {
                    yield return step;
                }
                if (itemAvailable)
                {
                    foreach (var step in DropFlow(canvas, item))
                    {
                        yield return step;
                    }
                }
                break;
            case 5:
                {
                    if (!ItemRules.HalveItem(state.Current!, item))
                    {
                        BeginBottomLine(canvas, CannotHalve);
                        yield return true;
                    }
                    break;
                }
            case 6:
                ItemRules.JoinItem(state.Current!, item);
                break;
        }
    }

    // viewchar.pas:762-830 UseItem outside a fight: a scroll's spell is picked and cast (by a mage or cleric, or three times in four by a
    // thief above level 9), or the item's own effect is; what was used up is spent when the spell was cast.
    // Unimplemented: the effects' own messages (SpellCaster's note). The in-combat half is the fight's (CombatControl).
    private IEnumerable<bool> UseFlow(IndexedCanvas canvas, Item item)
    {
        var character = state.Current!;
        var itemIndex = character.Items.ToList().FindIndex(other => ReferenceEquals(other, item));
        var readable = ItemRules.ItemReadable(item);
        byte spell = 0;
        castingFromItem = false;
        if (readable)
        {
            currentScrollIndex = itemIndex;
            spellIndex = -1;
            if (BeginSpellMenu(canvas, SpellRules.ListMode.CurrentScroll, 1))
            {
                yield return true;
            }
            spell = pickedSpell;
            currentScrollIndex = null;
        }
        else
        {
            spell = ItemUseRules.EffectSpell(item);
            if (spell != 0)
            {
                // charhlp.pas:PrintCreatureMessage(current, 'uses an item', 10, False), then the item at (1,22) and a pause.
                CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                panel.DisplayCreatureName(canvas, character, 1, 18, false, state.Interface);
                var window = new MessageWindow(text);
                window.Print(canvas, 1, 19, 38, 22, LightGreen, 0, true, "uses an item");
                text.DisplayString(canvas, 1, 22, LightGreen, 0, ItemNames.Build(item, false, DetectMagic()));
                pause.TextDelay = state.TextDelay;
                pause.PauseOnly();
                clearAfterPause = true;
                mode = Mode.Pause;
                yield return true;
            }
        }
        if (spell == 0)
        {
            yield break;
        }
        castingFromItem = true;
        var mayCast = true;
        if (readable)
        {
            BeginWork(canvas);
            mayCast = ItemUseRules.MayCast(character, item, () => work!.Engine.Roll(1, 100));
        }
        castDone = false;
        if (mayCast)
        {
            foreach (var step in CastOne(canvas, spell))
            {
                yield return step;
            }
        }
        else
        {
            BeginMessage(canvas, "oops!");
            yield return true;
        }
        castingFromItem = false;
        if (castDone && state.Current is { } after)
        {
            ItemUseRules.Spend(after, itemIndex, spell);
        }
    }

    // viewchar.pas:610-678 ToggleReadyItem on the camp's creature, with the effect engine behind ToggleItemEffect.
    private IEnumerable<bool> ReadyFlow(IndexedCanvas canvas, Item item)
    {
        BeginWork(canvas);
        var caster = work!;
        var creature = caster.Creatures[Math.Max(state.CurrentIndex, 0)];
        var messages = new List<string>();
        var host = new ReadyHost(caster.Engine, messages, state.Interface == InterfaceState.InCombat);
        var equipment = new CreatureEquipment(creature, state.BaseItems!, state.PartyMoveModifier, host);
        equipment.ToggleReadyItem(creature.Character.Items.First(other => ReferenceEquals(other, item)));
        caster.Commit();
        foreach (var message in messages)
        {
            BeginBottomLine(canvas, message);
            yield return true;
        }
    }

    // The attacks left are worked out again by the fight once the menu closes (combat.pas 300 and 332).
    private sealed class ReadyHost(EffectEngine engine, List<string> messages, bool inCombat) : ICreatureEquipmentHost
    {
        public int CountAdjacentTargets(RoundCreature creature) => 0;

        public void ToggleItemEffect(RoundCreature creature, Item item, bool equipping) => engine.ToggleItemEffect(creature, item, equipping);

        public void PrintBottomLine(string message) => messages.Add(message);

        public bool InCombat => inCombat;

        public void RecalcAttacksLeft(RoundCreature creature)
        {
        }

        public void PrintCreatureInfo(RoundCreature creature)
        {
        }
    }

    // viewchar.pas:398-415 CheckItemAvail; the answer is left in itemAvailable.
    private IEnumerable<bool> AvailFlow(IndexedCanvas canvas, Item item)
    {
        itemAvailable = false;
        if (item.Equipped)
        {
            BeginBottomLine(canvas, MustBeUnreadied);
            yield return true;
        }
        else if (!ItemRules.ItemReadable(item) || !(item.Charges > 0x7F || item.Effect > 0x7F || item.Special > 0x7F))
        {
            itemAvailable = true;
        }
        else
        {
            var character = state.Current!;
            panel.DisplayCreatureName(canvas, character, 1, 21, false, state.Interface);
            var window = new MessageWindow(text) { Column = character.Identity.Name.Length + 2, Row = 21 };
            window.Print(canvas, 1, 21, 38, 22, Yellow, 0, false, ScribeMessage);
            menu.OpenYesNo(canvas, LoseQuery, 1);
            mode = Mode.Question;
            yield return true;
            itemAvailable = questionYes;
        }
        DkkFrames.ClearBox(canvas, 1, 21, 38, 22);
    }

    // viewchar.pas:682-703 ItemTradeMenu: the interface is drawn, a member is chosen, and the item goes to them if they can carry it.
    private IEnumerable<bool> TradeFlow(IndexedCanvas canvas, Item item)
    {
        RedrawRequested = true;
        afterRedraw = c => Resume(c);
        mode = Mode.Pause;
        yield return true;
        targetQuery = TradeQuery;
        foreach (var step in ChooseMemberFlow(canvas, tradeIndex))
        {
            yield return step;
        }
        if (chosenMember < 0)
        {
            yield break;
        }
        // viewchar.pas:685-692: the cursor starts on the member last traded to (GDVars.tradeCharacter, set to the viewed member on entering
        // the sheet, viewchar.pas:333), and a chosen member is remembered for the next trade, here and for money.
        tradeIndex = chosenMember;
        var target = state.Party[chosenMember];
        if (ItemRules.CannotCarryItem(target, false, item, state.BaseItems!, state.PartyMoveModifier))
        {
            BeginBottomLine(canvas, Overloaded);
            yield return true;
            yield break;
        }
        var giver = state.Current!;
        var index = state.CurrentIndex;
        CharacterRules.AddItemCopy(target, item);
        var received = target;
        if (chosenMember == index)
        {
            // Trading to oneself copies the item and then removes the original.
            received.Items = [.. received.Items.Where(other => !ReferenceEquals(other, item))];
            CharacterStats.Recalculate(received, state.BaseItems!, state.PartyMoveModifier);
            yield break;
        }
        giver.Items = [.. giver.Items.Where(other => !ReferenceEquals(other, item))];
        CharacterStats.Recalculate(received, state.BaseItems!, state.PartyMoveModifier);
    }

    // charhlp.pas:1657-1720 SelectChar for a prompt: Select chooses the member at the cursor, Escape none.
    private IEnumerable<bool> ChooseMemberFlow(IndexedCanvas canvas, int start)
    {
        targetCursor = start;
        do
        {
            panel.DisplayParty(canvas, state.Party, targetCursor, state.Interface, false);
            menu.Menu.EnableChoices(1);
            menu.Menu.SelectedChoice = 1;
            menu.Open(canvas, targetQuery + " ", SelectWord, true);
            mode = Mode.Target;
            yield return true;
        }
        while (targetOutcome == TargetOutcome.Moved);
        chosenMember = targetOutcome == TargetOutcome.Selected ? targetCursor : -1;
    }

    // viewchar.pas:~535-550 the Drop choice: the item, its warning, and the question; Yes removes it.
    private IEnumerable<bool> DropFlow(IndexedCanvas canvas, Item item)
    {
        var window = new MessageWindow(text);
        window.Print(canvas, 1, 21, 38, 22, Yellow, 0, true, DropYour + ItemNames.Build(item, false, false) + GoneForever);
        menu.OpenYesNo(canvas, LoseQuery, 1);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            var character = state.Current!;
            character.Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))];
        }
        DkkFrames.ClearBox(canvas, 1, 21, 38, 22);
    }
}
