using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The camp's side of the shared <see cref="ItemsScreen"/> (viewchar.pas:UseItemMenu 417-567): DKK's items, the ready rules, UseItem and
/// the shop's and temple's money.
/// </summary>
public sealed partial class CampMenu
{
    private const int NonPlayerNpc = 2;

    private ItemsScreen? itemsScreen;
    private ItemsScreen Items => itemsScreen ??= new ItemsScreen(text, panel, new ItemsHost(this));
    private int chosenMember;
    private string targetQuery = CastScreen.TargetQuery;

    private void StartItems(IndexedCanvas canvas)
    {
        mode = Mode.Items;
        Items.Open(canvas);
        ItemsAnswered(canvas);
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
            ViewContinue(canvas);
            return;
        }
        itemsFromTown = false;
        RedrawRequested = true;
        afterRedraw = Reopen;
        mode = Mode.Pause;
    }

    private void ItemsContinue(IndexedCanvas canvas)
    {
        mode = Mode.Items;
        Items.Continue(canvas);
        ItemsAnswered(canvas);
    }

    // After a key, a click, time or a request done: what the item screen asks for.
    private void ItemsAnswered(IndexedCanvas canvas)
    {
        switch (Items.Request)
        {
            case ItemsRequest.Redraw:
                RedrawRequested = true;
                afterRedraw = ItemsContinue;
                mode = Mode.Pause;
                break;
            case ItemsRequest.Use when state.Interface == InterfaceState.InCombat:
                CombatPickedItem = Items.UseItem;
                Items.Close();
                CloseForFight();
                break;
            case ItemsRequest.Use:
                flowEnd = ItemsContinue;
                StartFlow(canvas, UseFlow(canvas, state.Current!.Items[Items.UseItem]));
                break;
            case ItemsRequest.Closed:
                LeaveItems(canvas);
                break;
        }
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

    // viewchar.pas:762-830 UseItem outside a fight: a scroll's spell is picked and cast, or the item's own effect is; what was used up is
    // spent when the spell was cast.
    // Unimplemented: the effects' own messages (SpellCaster's note). The in-combat half is the fight's (CombatControl).
    private IEnumerable<bool> UseFlow(IndexedCanvas canvas, Item item)
    {
        var character = state.Current!;
        var itemIndex = character.Items.ToList().FindIndex(other => ReferenceEquals(other, item));
        // A cast that waits for nothing closes the screen while this flow is still running, which must then go on without waiting.
        var waiting = false;
        void Answered(IndexedCanvas c)
        {
            mode = Mode.Items;
            if (waiting)
            {
                Resume(c);
            }
        }
        byte spell;
        castDone = false;
        if (ItemRules.ItemReadable(item))
        {
            scrollSpell = 0;
            StartScroll(canvas, itemIndex, Answered);
            waiting = Cast.IsOpen;
            if (waiting)
            {
                yield return true;
            }
            spell = scrollSpell;
        }
        else
        {
            spell = ItemUseRules.EffectSpell(item);
            if (spell == 0)
            {
                yield break;
            }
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
            StartSpell(canvas, spell, true, Answered);
            waiting = Cast.IsOpen;
            if (waiting)
            {
                yield return true;
            }
        }
        if (castDone && state.Current is { } after)
        {
            ItemUseRules.Spend(after, itemIndex, spell);
        }
    }

    // charhlp.pas:1657-1720 SelectChar for a prompt: Select chooses the member at the cursor, Escape none.
    private IEnumerable<bool> ChooseMemberFlow(IndexedCanvas canvas, int start)
    {
        targetCursor = start;
        foreach (var step in ChooseTargetFlow(canvas, targetQuery))
        {
            yield return step;
        }
        chosenMember = targetOutcome == PartyTargetAnswer.Select ? targetCursor : -1;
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

    private sealed class ItemsHost(CampMenu owner) : IItemsHost
    {
        private ICampState State => owner.St;
        private DeathKnightsCharacter Current => State.Current!;
        private Item At(int item) => Current.Items[item];

        public IReadOnlyList<IPartyMember> Party => State.Party;
        public int CurrentIndex => State.CurrentIndex;
        public InterfaceState Interface => State.Interface;
        public byte TextDelay => State.TextDelay;

        public ItemsOffer Offer
        {
            get
            {
                var character = Current;
                var mayUse = Interface == InterfaceState.InCombat
                    ? owner.CombatMayUseItems
                    : character.Enabled && !State.AntiMagic &&
                        Interface is InterfaceState.Camping or InterfaceState.Overland or InterfaceState.View3D;
                var mayTrade = Interface != InterfaceState.InCombat &&
                    (character.Identity.Npc < NonPlayerNpc || !character.Enabled || character.Status == CreatureStatus.Animated);
                return new ItemsOffer(mayUse, mayTrade);
            }
        }

        public IReadOnlyList<string> Rows
        {
            get
            {
                var detect = owner.DetectMagic();
                return State.Current is { } character ? character.Items.Select(item => ItemNames.Build(item, true, detect)).ToArray() : [];
            }
        }

        public string Name(int item) => owner.NameOf(At(item));
        public IStackableItem Item(int item) => At(item);
        public bool IsReadable(int item) => ItemRules.ItemReadable(At(item));
        public bool IsUsable(int item) => Usable(At(item));
        public void DrawListFrame(IndexedCanvas canvas) => owner.Frm.DrawTitleInset(canvas, State.MoonPhases);

        // viewchar.pas:610-678 ToggleReadyItem on the camp's creature, with the effect engine behind ToggleItemEffect.
        public IReadOnlyList<string> Ready(int item)
        {
            var chosen = At(item);
            owner.BeginWork();
            var caster = owner.work!;
            var creature = caster.Creatures[Math.Max(CurrentIndex, 0)];
            var messages = new List<string>();
            var host = new ReadyHost(caster.Engine, messages, Interface == InterfaceState.InCombat);
            var equipment = new CreatureEquipment(creature, State.BaseItems!, State.PartyMoveModifier, host);
            equipment.ToggleReadyItem(creature.Character.Items.First(other => ReferenceEquals(other, chosen)));
            caster.Commit();
            return messages;
        }

        public bool Halve(int item) => ItemRules.HalveItem(Current, At(item));
        public void Join(int item) => ItemRules.JoinItem(Current, At(item));

        // viewchar.pas:333 GDVars.tradeCharacter, set to the viewed member on entering the sheet; a chosen member is remembered for the
        // next trade, here and for money.
        public int TradeTarget { get => owner.tradeIndex; set => owner.tradeIndex = value; }

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            owner.Pnl.DisplayParty(canvas, State.Party, member, Interface, false);

        public bool Give(int item, int member)
        {
            var chosen = At(item);
            var target = State.Party[member];
            if (ItemRules.CannotCarryItem(target, false, chosen, State.BaseItems!, State.PartyMoveModifier))
            {
                return false;
            }
            var giver = Current;
            CharacterRules.AddItemCopy(target, chosen);
            if (member == CurrentIndex)
            {
                // Trading to oneself copies the item and then removes the original.
                Remove(target, chosen);
            }
            else
            {
                Remove(giver, chosen);
            }
            CharacterStats.Recalculate(target, State.BaseItems!, State.PartyMoveModifier);
            return true;
        }

        private static void Remove(DeathKnightsCharacter character, Item item) =>
            character.Items = [.. character.Items.Where(other => !ReferenceEquals(other, item))];

        public void Drop(int item) => Remove(Current, At(item));

        // viewchar.pas:480-505: the item is left in the vault.
        public void Deposit(int item)
        {
            var chosen = At(item);
            State.TreasureItems.Add(chosen.With(_w => { _w.Equipped = chosen.Equipped; }));
            Remove(Current, chosen);
        }

        public int SalePrice(int item) => ItemServiceRules.SalePrice(At(item).Value, At(item).Quantity);

        // viewchar.pas:832-867.
        public bool Sell(int item)
        {
            var price = ItemServiceRules.SalePrice(At(item).Value, At(item).Quantity);
            var character = Current;
            Remove(character, At(item));
            var pool = new MoneyPool();
            (pool.Coins[0], pool.Coins[1], pool.Coins[2]) = State.PooledMoney;
            var overflowed = MoneyRules.GiveSteel(character, pool, price);
            State.PooledMoney = ((int)pool.Coins[0], (int)pool.Coins[1], (int)pool.Coins[2]);
            State.Current = character;
            return overflowed;
        }

        // viewchar.pas:869-905: 100 steel from the character, or from the character and the pool.
        public bool PayIdentify()
        {
            var character = Current;
            var held = (int)character.Money.Steel;
            if (!ShopPaymentRules.TryPay(
                    ItemServiceRules.IdentificationFee, held, State.PooledMoney.Steel, out var left, out var pooled))
            {
                return false;
            }
            MoneyRules.SetCoins(character, MoneyRules.Steel, (ushort)left);
            State.PooledMoney = ((int)pooled, State.PooledMoney.Gems, State.PooledMoney.Jewelry);
            return true;
        }

        public bool HasHiddenName(int item) => ItemServiceRules.HasHiddenName(At(item).UnidentifiedMask);

        public void Identify(int item)
        {
            var chosen = At(item);
            var known = chosen.With(_w => { _w.UnidentifiedMask = ItemServiceRules.Identified(chosen.UnidentifiedMask); });
            Current.Items = [.. Current.Items.Select(other => ReferenceEquals(other, chosen) ? known : other)];
        }

        public void Recalculate() => owner.RecalcCurrent();
    }

    private string NameOf(Item item) => ItemNames.Build(item, false, DetectMagic());
}
