using ModernGoldBox.Core.Treasure;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>postcbt.pas:PostCombatSummary (237-290) and LootMenu (402-484): what a won fight shows, then the treasure menu.</summary>
public sealed partial class CampMenu
{
    public const string LootWords = TreasureScreen.Words;
    public const string TakeQuery = "take: ";
    public const string MsgPartyFled = "the party has fled.";
    public const string MsgLostFight = "you have lost the fight.";
    public const string MsgWonDuel = "you have won the duel.";
    public const string MsgPartyWon = "the party has won.";
    public const string MsgPartyTreasure = "the party has found treasure";
    public const string MsgNoTreasure = "the party has found no treasure";
    public const string DuelistReceives = "the duelist receives ";
    public const string EachReceives = "each character receives ";
    public const string ExperiencePoints = "experience points.";
    public const string TreasureLeft1 = "there is still treasure left. ";
    public const string TreasureLeft2 = "do you want to go back and claim your treasure?";

    /// <summary>postcbt.pas:PostCombat (545-560): the summary, then the treasure menu when anything was found.</summary>
    public void BeginLoot(IndexedCanvas canvas, PostCombatEvent settled)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        town = TownKind.Loot;
        townReturn = state.Interface;
        state.Interface = InterfaceState.Loot;
        verticalClick.Interface = state.Interface;
        state.TreasureItems.Clear();
        foreach (var item in settled.Treasure ?? [])
        {
            state.TreasureItems.Add(item);
        }
        treasureScreen = null;
        IsOpen = true;
        flowEnd = c =>
        {
            var (coins, items) = Treasure();
            if (coins || items)
            {
                // LootMenu starts with CharHlp.DisplayNoncombatInterface.
                RedrawRequested = true;
                afterRedraw = ReopenTown;
                mode = Mode.Pause;
            }
            else
            {
                EndTown(c);
            }
        };
        StartFlow(canvas, SummaryFlow(canvas, settled));
    }

    private IEnumerable<bool> SummaryFlow(IndexedCanvas canvas, PostCombatEvent settled)
    {
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        var line = settled.Outcome switch
        {
            PostCombatOutcome.Fled => MsgPartyFled,
            PostCombatOutcome.Lost => MsgLostFight,
            PostCombatOutcome.WonDuel => MsgWonDuel,
            PostCombatOutcome.Won => MsgPartyWon,
            _ => MsgPartyTreasure,
        };
        text.DisplayString(canvas, 1, 3, LightGreen, 0, line);
        if (!settled.MirrorDuel)
        {
            text.DisplayString(canvas, 1, 5, LightGreen, 0, (settled.Duel ? DuelistReceives : EachReceives) + settled.ExperienceShare);
            text.DisplayString(canvas, 1, 7, LightGreen, 0, ExperiencePoints);
        }
        var (coins, items) = Treasure();
        text.DisplayString(canvas, 1, 10, LightGreen, 0, coins || items ? MsgPartyTreasure : MsgNoTreasure);
        // eclmenu.pas:762-785: the words of the menu text, one choice; Enter answers it.
        var (words, _, shortcuts) = ScriptMenuText.MenuToOptions(ScriptPlayer.PressToContinue);
        menu.Menu.EnableChoices((byte)Math.Max(0, shortcuts - 1));
        menu.Menu.SelectedChoice = 1;
        mode = Mode.Choice;
        menu.Open(canvas, "", words, allowExitKeys: true);
        yield return true;
    }

    private byte? DetectSpell() =>
        state.Current is { Spells: { } block } current
            ? LootMenuRules.DetectSpell(block.Memorized.Select(spell => (spell.Spell, spell.Pending)), current.Enabled)
            : null;

    private TreasureScreen? treasureScreen;

    private TreasureScreen TreasureMenus => treasureScreen ??= new TreasureScreen(text, InterfaceState.Loot, new TreasureHost(this, state, panel, frames));

    // postcbt.pas:402-480 LootMenu, the shared TreasureScreen.
    private void ReopenLoot(IndexedCanvas canvas)
    {
        mode = Mode.Treasure;
        if (TreasureMenus.Request == TreasureRequest.Closed)
        {
            TreasureMenus.Open(canvas);
        }
        else
        {
            TreasureMenus.Continue(canvas);
        }
        TreasureAnswered(canvas);
    }

    // What the shared screen asks of the camp after a key, a click or time.
    private void TreasureAnswered(IndexedCanvas canvas)
    {
        switch (TreasureMenus.Request)
        {
            case TreasureRequest.View:
                StartView(canvas);
                return;
            case TreasureRequest.Detect:
                if (DetectSpell() is { } spell)
                {
                    StartSpell(canvas, spell, false, c =>
                    {
                        if (RedrawRequested)
                        {
                            afterRedraw = ReopenTown;
                            mode = Mode.Pause;
                            return;
                        }
                        ReopenTown(c);
                    });
                    return;
                }
                ReopenTown(canvas);
                return;
            case TreasureRequest.Redraw:
                RedrawRequested = true;
                afterRedraw = ContinueTreasure;
                mode = Mode.Pause;
                return;
            case TreasureRequest.Closed:
                if (town == TownKind.Loot)
                {
                    EndTown(canvas);
                    return;
                }
                var next = treasureEnd;
                treasureEnd = null;
                next?.Invoke(canvas);
                return;
        }
    }

    // A take opened from a shop, temple or vault, which goes on at treasureEnd.
    private Action<IndexedCanvas>? treasureEnd;

    private void StartTake(IndexedCanvas canvas, bool moneyOnly, Action<IndexedCanvas> then)
    {
        mode = Mode.Treasure;
        treasureEnd = then;
        if (moneyOnly)
        {
            TreasureMenus.OpenTakeMoney(canvas);
        }
        else
        {
            TreasureMenus.OpenTake(canvas);
        }
        TreasureAnswered(canvas);
    }

    private void ContinueTreasure(IndexedCanvas canvas)
    {
        mode = Mode.Treasure;
        TreasureMenus.Continue(canvas);
        TreasureAnswered(canvas);
    }

    /// <summary>The camp's treasure: the money pool and the treasure items of a fight, a shop, a temple or a vault.</summary>
    private sealed class TreasureHost(CampMenu camp, ICampState state, PartyPanel panel, DkkFrames frames) : ITreasureHost
    {
        public TreasureTexts Texts { get; } = new(TakeQuery, CharacterViewScreen.SelectCoinQuery, ShopTempleScreen.ItemsQuery, TreasureLeft1, TreasureLeft2);

        public bool HasCoins => camp.Treasure().Coins;

        public bool HasItems => camp.Treasure().Items;

        public bool Offers(TreasureCommand command) =>
            LootMenuRules.Offers((LootChoice)command, HasCoins, HasItems, camp.DetectSpell() is not null);

        // money.pas:359-424 TakeMoneyMenu: the source prepends each row as it goes from steel to jewelry, so the list reads jewelry,
        // gems, steel.
        public IReadOnlyList<TreasureCoin> Coins
        {
            get
            {
                var pool = camp.Pool();
                var coins = new List<TreasureCoin>();
                for (var type = MoneyRules.Jewelry; type >= MoneyRules.Steel; type--)
                {
                    if (pool.Coins[type] > 0)
                    {
                        var name = MoneyNames[4 + type] + " ";
                        coins.Add(new(
                            type, name + pool.Coins[type], (ushort)pool.Coins[type],
                            (type == MoneyRules.Gems ? HowMany : CharacterViewScreen.HowMuch) + name + TakePromptTail));
                    }
                }
                return coins;
            }
        }

        public IReadOnlyList<string> ItemRows => state.TreasureItems.Select(camp.NameOf).ToArray();

        // money.pas:TakeMoney: an amount that would overload the character is refused whole.
        public string? TakeCoins(int id, ushort amount)
        {
            var character = state.Current!;
            var pool = camp.Pool();
            var taken = MoneyRules.TakeMoney(character, pool, amount, id);
            state.Current = character;
            camp.StorePool(pool);
            return taken ? null : ItemsScreen.Overloaded;
        }

        // postcbt.pas:321-357: the picked item is copied to the current character and leaves the treasure; Overloaded keeps it there.
        public string? TakeItem(int index)
        {
            if (ShopRules.GiveItemCopy(state.Current!, state.TreasureItems[index], state.BaseItems!, state.PartyMoveModifier))
            {
                return ItemsScreen.Overloaded;
            }
            state.TreasureItems.RemoveAt(index);
            return null;
        }

        public void Pool() => camp.PoolParty();

        public void Share() => camp.SharePool();

        public int PartyCount => state.Party.Count;

        public int CurrentIndex => state.CurrentIndex;

        public void SelectAdjacent(byte key) => state.SelectAdjacent(key);

        public void SelectMember(int index) => state.SelectMember(index);

        public PartyPanelBounds RosterArea => panel.Bounds;

        public bool LeaveQuestionChangesCharacter => false;

        public double MessageMilliseconds => state.TextDelay * 100;

        public void DrawWindow(IndexedCanvas canvas) => frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);

        public void DrawRoster(IndexedCanvas canvas) => camp.RedisplayParty(canvas);
    }
}
