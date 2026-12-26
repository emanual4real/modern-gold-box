using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Settles a battle and runs its screens, as postcbt.pas:PostCombat
/// (lines 641-703): the NPCs' share notices, the summary, then the loot
/// menu with the money.pas Take, Pool and Share menus it calls.
/// </summary>
public sealed class PostCombatScreenSession
{
    public const string ContinuePrompt =
        "press <enter>/<return> to continue";

    // gdconsts.pas:moneyNames, indexed by CoinType.
    private static readonly string[] MoneyNames =
    [
        "Silver",
        "Copper",
        "Bronze",
        "Platinum",
        "Steel",
        "Gems",
        "Jewelry",
    ];

    private readonly Party party;
    private readonly BaseItemCatalog? itemCatalog;
    private readonly IRandom? random;
    private readonly double messageSeconds;
    private readonly PresentationPause messagePause = new();
    private readonly List<CoinType> coinChoices = [];
    private BoundedNumberInput? amount;
    private CoinType takeCoin;
    private PostCombatScreenMode takeReturnMode =
        PostCombatScreenMode.Menu;
    private string? message;
    private readonly Queue<string> pendingMessages = new();
    private readonly Queue<(
        bool Cast,
        string Character,
        string Detail,
        string Spell,
        string? Item)> pendingCastMessages = new();
    private (
        bool Cast,
        string Character,
        string Detail,
        string Spell,
        string? Item)? castMessage;
    // LootTakeItemSelection's MenuVertical (postcbt.pas:355-356) and its
    // command row. GDVars.firstVisibleIndex and idx are kept between
    // takes (lines 371-374); the cursor pointer is not needed, since
    // MenuVertical reads only idx.
    private LabeledVerticalMenu? itemMenu;
    private HorizontalMenuSession? itemCommands;

    public PostCombatScreenSession(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        bool duel = false,
        bool reviveZone = false,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null,
        byte gameDelay = 0,
        IRandom? random = null,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        this.itemCatalog = itemCatalog;
        this.random = random;
        WithheldExperience = withholdExperience;
        Duel = duel;
        ReviveZone = reviveZone;
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(combatants);
        Combat = combat;
        // postcbt.pas:PostCombatCreatureCleanup, lines 536-537: any
        // non-party or hostile creature marks monsters as killed.
        MonstersFought = combatants.Any(combatant =>
            !combatant.IsPartyMember ||
            combatant.Side == CombatSide.Enemy);
        Resolution = PostCombatResolver.Resolve(
            party,
            duel,
            reviveZone,
            combatants);
        var loot = PostCombatLootCollector.CollectFor(
            Resolution,
            combatants,
            suppressLootItems);
        if (pendingTreasure is not null &&
            !Resolution.PartyDestroyed &&
            !Resolution.PartyFled)
        {
            loot = PostCombatLoot.Merge(
                loot,
                pendingTreasure);
        }
        // cbtacts.pas:930-946 thrown copies stay in the treasure list unless
        // the party fled or was destroyed (postcbt.pas:660-683).
        if (!Resolution.PartyDestroyed &&
            !Resolution.PartyFled)
        {
            loot = PostCombatLoot.AppendThrown(
                loot,
                combat.Outcome.ThrownTreasure);
        }
        // postcbt.pas:629: BankPoolClone leaves GDVars.curChar on the last
        // bank owner, which a duel's share reads (lines 57-58).
        var bankCurrent = combat.Outcome.LastBankOwner is { } bankOwner
            ? combatants.First(combatant =>
                combatant.Character.Identity.Id == bankOwner).Character
            : null;
        ExperienceShare =
            PostCombatExperienceCalculator.CalculateCombatShare(
                party,
                Resolution,
                combatants,
                duel,
                loot.Money,
                loot.ExperienceItems,
                bankCurrent) ?? 0;
        ExperienceAwards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                Resolution,
                combatants,
                duel,
                loot.Money,
                loot.ExperienceItems,
                withholdExperience,
                bankCurrent);
        (SourceCombatResult, MonstersDefeated, BankFlagRaised) =
            PostCombatResolver.CompleteCreatureCleanup(
                party, combatants, Resolution, duel, reviveZone);
        // postcbt.pas:PostCombat, lines 657-661: every member is
        // recalculated after the creature cleanup, whatever the outcome.
        // PORT DEFECT: postcbt.pas:659 runs RecalcStats unconditionally;
        // the port skips it without an item catalog.
        if (itemCatalog is not null)
        {
            var recalculation =
                new EquipmentRecalculationService(itemCatalog);
            foreach (var member in party.Members)
            {
                recalculation.Recalculate(member);
            }
        }
        // postcbt.pas:PostCombat, lines 662-674: a flight frees only the
        // treasure items, so NpcTreasureShare still divides treasureMoney,
        // the ECL treasure pending before the fight. PostCombatSummary
        // (lines 290-300) then clears what is left when monsters were
        // fought.
        var npcShare = NpcTreasureShareService.Share(
            party,
            Resolution.PartyFled
                ? pendingTreasure?.Money ?? Money.Empty
                : loot.Money);
        loot = loot with
        {
            Money = Resolution.PartyFled && MonstersFought
                ? Money.Empty
                : npcShare.RemainingMoney,
        };
        NpcShareRecipients = npcShare.Recipients;
        NpcShareMessages = NpcShareRecipients
            .Select(member =>
                $"{member.Identity.Name} takes and hides " +
                $"{(member.Identity.Gender == 0 ? "his" : "her")} share.")
            .ToArray();
        LootSession = new(
            party,
            loot,
            itemCatalog,
            random,
            moon);
        // Intentional deviation, as in the shop: a bottom-line message
        // stays at least ShopScreenSession.MinimumMessageSeconds.
        messageSeconds = Math.Max(
            ShopScreenSession.MinimumMessageSeconds,
            gameDelay / 10.0);
        // postcbt.pas:PostCombat, lines 662-692: a destroyed party (never
        // in a duel, DetermineCombatResults line 177) skips the NPC share,
        // the summary and the loot menu for the game-over message.
        // SOURCE DEFECT: postcbt.pas:684-692 does not free
        // GDVars.treasureItems on this path (lines 677-683 do on the
        // other), so ECL treasure pending before the fight stays
        // allocated in the global list. PORT DEFECT: the port drops it
        // with this session.
        Mode = Resolution.PartyDestroyed
            ? PostCombatScreenMode.PartyDestroyed
            : NpcShareMessages.Count > 0
                ? PostCombatScreenMode.NpcShare
                : PostCombatScreenMode.Summary;
        // postcbt.pas:632 -> shop.pas:106: each weapon BankPoolClone could
        // not give back prints "OverLoaded" on the bottom line with the
        // game-speed pause.
        // PORT DEFECT (postcbt.pas:649): the source prints these before
        // the results are worked out and over the combat screen; the port
        // shows them over the first post-combat screen, taking no input
        // until they have passed.
        foreach (var _ in combat.Outcome.BankReturns
                     .Where(bankReturn => bankReturn.Failed))
        {
            pendingMessages.Enqueue(OverLoadedMessage);
        }
        if (pendingMessages.Count > 0)
        {
            Message = pendingMessages.Dequeue();
        }
    }

    public const string OverLoadedMessage = "OverLoaded";

    /// <summary>
    /// postcbt.pas:689-690: shown in the message window from 2,5 to 37,22.
    /// </summary>
    public const string PartyDestroyedMessage =
        "The monsters rejoice for the party has been destroyed";

    /// <summary>
    /// postcbt.pas:691 -> textrend.pas:DisplayAndPause (lines 465-472):
    /// light magenta on the bottom row; any key goes on.
    /// </summary>
    public const string AnyKeyPrompt = "Press any key to continue";

    public CombatEncounterResult Combat { get; }
    public PostCombatResolution Resolution { get; }
    public ushort SourceCombatResult { get; }
    public ushort MonstersDefeated { get; }
    public bool BankFlagRaised { get; }
    public bool WithheldExperience { get; }
    public bool Duel { get; }
    public bool ReviveZone { get; }

    /// <summary>GDVars.monstersKilled: the battle had creatures to fight.</summary>
    public bool MonstersFought { get; }

    /// <summary>GDVars.expShare: the share before class adjustment.</summary>
    public int ExperienceShare { get; }
    public PostCombatLootSession LootSession { get; }
    public PostCombatLoot Loot => LootSession.RemainingLoot();
    public IReadOnlyList<Character> NpcShareRecipients { get; }
    public IReadOnlyList<string> NpcShareMessages { get; }
    public IReadOnlyDictionary<CharacterId, int>
        ExperienceAwards { get; }

    public Party Party => party;
    public Character? CurrentCharacter => party.Current;
    public bool ReturnRequested { get; private set; }
    public PostCombatScreenMode Mode { get; private set; }
    public int MenuSelection { get; private set; }
    public int TakeKindSelection { get; private set; }
    public int CoinSelection { get; private set; }
    public int CoinActionSelection { get; private set; }
    /// <summary>The highlighted treasure item (MenuVertical's idx).</summary>
    public int ItemSelection => itemMenu?.Selection ?? 0;

    /// <summary>The item page's first row (firstVisibleIndex).</summary>
    public int ItemFirstVisible => itemMenu?.FirstVisible ?? 0;

    public int ItemActionSelection => itemCommands?.Selection ?? 0;
    public int LeaveSelection { get; private set; }
    public CharacterViewSession? CharacterView { get; private set; }

    public bool HasMoney => LootSession.Money != Money.Empty;
    public bool HasItems => LootSession.Items.Count > 0;

    public const string TreasureFoundText = "the party has found treasure";

    public const string NoTreasureText = "the party has found no treasure";

    /// <summary>
    /// The summary text by row, column 1, light green
    /// (postcbt.pas:PostCombatSummary, lines 289-325).
    /// </summary>
    public IReadOnlyList<(int Row, string Text)> SummaryLines
    {
        get
        {
            var lines = new List<(int Row, string Text)>();
            var experience = ExperienceShare;
            var won =
                Resolution.Outcome == CombatOutcome.PlayerVictory;
            if (MonstersFought || Duel)
            {
                if (Resolution.PartyFled)
                {
                    lines.Add((3, "The party has fled."));
                    experience = 0;
                }
                else if ((Duel && !won) || (!won && ReviveZone))
                {
                    lines.Add((3, "You have lost the fight."));
                    experience = 0;
                }
                else if (Duel)
                {
                    lines.Add((3, "You have won the duel."));
                }
                else
                {
                    lines.Add((3, "The party has won."));
                }
            }
            else if (WithheldExperience)
            {
                lines.Add((5, "The party makes a withdrawl.  A small"));
                lines.Add((7, "fee has been assessed by the bank."));
            }
            else
            {
                lines.Add((3, "The party has found Treasure!"));
            }
            if (!WithheldExperience)
            {
                lines.Add((
                    5,
                    Duel
                        ? $"The duelist receives {experience}"
                        : $"Each character receives {experience}"));
                lines.Add((7, "experience points."));
            }
            // DECIDED (user, 2026-12-24, PC-4): DKK's line saying whether anything was found (DKK postcbt.pas:282-285,
            // gdconsts.pas:667-669); CoK (postcbt.pas:276-327) has none.
            lines.Add((10, HasMoney || HasItems ? TreasureFoundText : NoTreasureText));
            return lines;
        }
    }

    /// <summary>
    /// postcbt.pas:LootMenu, lines 467-486: Take while treasure is left,
    /// Share while money is left, Detect for a current character in play
    /// with a detect spell memorized while items are left.
    /// </summary>
    public IReadOnlyList<string> MenuOptions
    {
        get
        {
            var tail = LootSession.CanDetectMagic
                ? new[] { "Detect", "Exit" }
                : new[] { "Exit" };
            if (HasMoney)
            {
                return ["View", "Take", "Pool", "Share", .. tail];
            }
            return HasItems
                ? ["View", "Take", "Pool", .. tail]
                : ["View", "Pool", "Exit"];
        }
    }

    public IReadOnlyList<string> TakeKindOptions { get; } =
        ["Money", "Items", "Exit"];

    /// <summary>
    /// The coin types left (money.pas:TakeMoneyMenu, lines 481-496): each
    /// is put at the front, so Jewelry comes first.
    /// </summary>
    public IReadOnlyList<string> CoinRows =>
        coinChoices
            .Select(coin =>
                $"{MoneyNames[(int)coin]} {LootSession.Money[coin]}")
            .ToArray();

    public IReadOnlyList<string> CoinOptions { get; } = ["Select", "Exit"];

    /// <summary>postcbt.pas:LootTakeItemSelection, lines 349-353.</summary>
    public IReadOnlyList<string> ItemRows =>
        LootSession.Items
            .Select(item => ItemDisplayNameService.Format(
                item,
                LootSession.DetectsMagic))
            .ToArray();

    /// <summary>
    /// menucore.pas:MenuVertical, lines 674-684: Take, then Next and Prev
    /// when another page exists, then Exit.
    /// </summary>
    public IReadOnlyList<string> ItemOptions =>
        itemCommands?.Options
            .Select(option => option.Text.TrimEnd())
            .ToArray() ?? ["Take", "Exit"];

    /// <summary>postcbt.pas:355: the window runs from row 1 to row 22.</summary>
    public const int ItemWindowRows = 22;

    public IReadOnlyList<string> LeaveOptions { get; } = ["Yes", "No"];

    /// <summary>postcbt.pas:LootMenu, lines 499-502.</summary>
    public string LeaveNotice => "There is still treasure left.  ";

    public string LeaveQuestion =>
        "Do you want to go back and claim your treasure?";

    public string AmountPrompt => takeCoin == CoinType.Gems
        ? $"How Many {TakeTypeName(takeCoin)}will you take? "
        : $"How much {TakeTypeName(takeCoin)}will you take? ";

    public string AmountText => amount?.Text ?? string.Empty;

    /// <summary>The query written before the bottom-row menu.</summary>
    public string CurrentQuery => Mode switch
    {
        PostCombatScreenMode.TakeKind => "Take: ",
        PostCombatScreenMode.TakeCoin => "Select type of coin ",
        PostCombatScreenMode.TakeItem => "Items: ",
        _ => string.Empty,
    };

    public IReadOnlyList<string> CurrentOptions => Mode switch
    {
        PostCombatScreenMode.NpcShare or
        PostCombatScreenMode.Summary => [ContinuePrompt],
        PostCombatScreenMode.PartyDestroyed => [],
        PostCombatScreenMode.Menu => MenuOptions,
        PostCombatScreenMode.TakeKind => TakeKindOptions,
        PostCombatScreenMode.TakeCoin => CoinOptions,
        PostCombatScreenMode.TakeItem => ItemOptions,
        PostCombatScreenMode.ConfirmLeave => LeaveOptions,
        _ => [],
    };

    public int CurrentOptionSelection => Mode switch
    {
        PostCombatScreenMode.Menu => MenuSelection,
        PostCombatScreenMode.TakeKind => TakeKindSelection,
        PostCombatScreenMode.TakeCoin => CoinActionSelection,
        PostCombatScreenMode.TakeItem => ItemActionSelection,
        PostCombatScreenMode.ConfirmLeave => LeaveSelection,
        _ => 0,
    };

    /// <summary>
    /// The bottom-line message (charhlp.pas:PrintBottomLine), shown for the
    /// game-speed pause; no input is taken while it shows.
    /// </summary>
    public string? Message
    {
        get => message;
        private set
        {
            message = value;
            if (value is null)
            {
                messagePause.Cancel();
            }
            else
            {
                messagePause.Start(messageSeconds);
            }
        }
    }

    /// <summary>
    /// A noncombat spell message in the message window (rows 18-22), as
    /// magic.pas:PrintCastSpellMsg (lines 2611-2618) and the spell's
    /// creature messages draw it, shown for the message pause.
    /// </summary>
    public (
        bool Cast,
        string Character,
        string Detail,
        string Spell,
        string? Item)? CastMessage
    {
        get => castMessage;
        private set
        {
            castMessage = value;
            if (value is null)
            {
                messagePause.Cancel();
            }
            else
            {
                messagePause.Start(messageSeconds);
            }
        }
    }

    public bool ShowingMessage =>
        message is not null || castMessage is not null;

    public void AdvanceMessage(double elapsedSeconds)
    {
        if (message is not null)
        {
            if (messagePause.Advance(elapsedSeconds))
            {
                Message = pendingMessages.Count > 0
                    ? pendingMessages.Dequeue()
                    : null;
            }
        }
        else if (castMessage is not null &&
            messagePause.Advance(elapsedSeconds))
        {
            // CharHlp.ClearMessageWindow after each pause.
            CastMessage = pendingCastMessages.Count > 0
                ? pendingCastMessages.Dequeue()
                : null;
        }
    }

    /// <summary>
    /// Any key ends the destroyed-party message (textrend.pas:471,
    /// GameIo.ReadGameKey).
    /// </summary>
    public void PressAnyKey()
    {
        if (Mode == PostCombatScreenMode.PartyDestroyed && !ShowingMessage)
        {
            AcknowledgeDestroyed();
        }
    }

    private void AcknowledgeDestroyed() => ReturnRequested = true;

    /// <summary>Left and Right: the bottom-row highlight.</summary>
    public void MoveSelection(int step)
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
                AcknowledgeDestroyed();
                break;
            case PostCombatScreenMode.Menu:
                MenuSelection = SelectionCursor.Move(
                    MenuSelection, step, MenuOptions.Count);
                break;
            case PostCombatScreenMode.TakeKind:
                TakeKindSelection = SelectionCursor.Move(
                    TakeKindSelection, step, TakeKindOptions.Count);
                break;
            case PostCombatScreenMode.TakeCoin:
                CoinActionSelection = SelectionCursor.Move(
                    CoinActionSelection, step, CoinOptions.Count);
                break;
            case PostCombatScreenMode.TakeItem:
                itemCommands?.Move(step);
                break;
            case PostCombatScreenMode.ConfirmLeave:
                LeaveSelection = SelectionCursor.Move(
                    LeaveSelection, step, LeaveOptions.Count);
                break;
            case PostCombatScreenMode.View:
                CharacterView?.MoveHorizontal(step);
                break;
        }
    }

    /// <summary>
    /// Up and Down: the list highlight, or in the loot and take menus the
    /// previous or next character (viewchar.pas:SelectPrevNextChar).
    /// </summary>
    public void MoveVertical(int step)
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
                AcknowledgeDestroyed();
                break;
            // eclmenu.pas:MenuHorizontalCharacterSelect, lines 947-951: the
            // leave question's arrows change the current character too.
            case PostCombatScreenMode.Menu:
            case PostCombatScreenMode.TakeKind:
            case PostCombatScreenMode.ConfirmLeave:
                if (step < 0)
                {
                    party.SelectPrevious();
                }
                else if (step > 0)
                {
                    party.SelectNext();
                }
                ClampMenuSelection();
                break;
            case PostCombatScreenMode.TakeCoin when coinChoices.Count > 0:
                CoinSelection = SelectionCursor.Move(
                    CoinSelection, step, coinChoices.Count);
                break;
            case PostCombatScreenMode.TakeItem when itemMenu is not null:
                // MenuVertical MoveLine (menucore.pas:614-634): one line,
                // wrapping within the page.
                if (step != 0)
                {
                    itemMenu.MoveLine(down: step > 0);
                }
                break;
            case PostCombatScreenMode.View:
                CharacterView?.MoveSelection(step);
                break;
        }
    }

    /// <summary>A click on a member of the roster: that member is the current character.</summary>
    public void SelectMember(int index)
    {
        if (Mode is PostCombatScreenMode.Menu or PostCombatScreenMode.TakeKind or PostCombatScreenMode.ConfirmLeave &&
            party.TrySelectIndex(index))
        {
            ClampMenuSelection();
        }
    }

    /// <summary>Takes the treasure item at <paramref name="index"/> of the list (postcbt.pas:LootTakeItemMenu, 375-397).</summary>
    public void TakeItemAt(int index)
    {
        if (Mode != PostCombatScreenMode.TakeItem || (uint)index >= (uint)LootSession.Items.Count)
        {
            return;
        }
        Message = null;
        OpenItemMenu(index, ItemFirstVisible);
        TakeSelectedItem();
    }

    /// <summary>Enter: chooses the highlighted option.</summary>
    public void Activate()
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
                AcknowledgeDestroyed();
                break;
            case PostCombatScreenMode.NpcShare:
                Mode = PostCombatScreenMode.Summary;
                break;
            case PostCombatScreenMode.Summary:
                // DECIDED (user, 2026-12-24, PC-3): the loot menu follows only when money or items are left (DKK
                // postcbt.pas:551); CoK (postcbt.pas:676) always shows it.
                if (HasMoney || HasItems)
                {
                    MenuSelection = 0;
                    Mode = PostCombatScreenMode.Menu;
                }
                else
                {
                    ReturnRequested = true;
                }
                break;
            case PostCombatScreenMode.Menu:
                Choose(MenuOptions[MenuSelection][0]);
                break;
            case PostCombatScreenMode.TakeKind:
                ChooseTakeKind(TakeKindOptions[TakeKindSelection][0]);
                break;
            case PostCombatScreenMode.TakeCoin:
                if (CoinActionSelection == 0)
                {
                    ChooseCoin();
                }
                else
                {
                    EndTake();
                }
                break;
            case PostCombatScreenMode.TakeAmount:
                SubmitAmount(canceled: false);
                break;
            case PostCombatScreenMode.TakeItem:
                RunItemCommand(ItemOptions[ItemActionSelection][0]);
                break;
            case PostCombatScreenMode.ConfirmLeave:
                AnswerLeave(LeaveSelection);
                break;
            case PostCombatScreenMode.View:
                if (CharacterView is { } view)
                {
                    HandleViewResult(view.Activate());
                }
                break;
        }
    }

    /// <summary>A letter key: the option whose first letter it is.</summary>
    public bool ActivateHotkey(char key)
    {
        if (Mode == PostCombatScreenMode.PartyDestroyed)
        {
            AcknowledgeDestroyed();
            return true;
        }
        if (Mode is
            PostCombatScreenMode.NpcShare or
            PostCombatScreenMode.Summary or
            PostCombatScreenMode.TakeAmount or
            PostCombatScreenMode.View)
        {
            return false;
        }
        var upper = char.ToUpperInvariant(key);
        var options = CurrentOptions;
        var index = -1;
        for (var candidate = 0; candidate < options.Count; candidate++)
        {
            if (options[candidate][0] == upper)
            {
                index = candidate;
                break;
            }
        }
        if (index < 0)
        {
            return false;
        }
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.Menu:
                MenuSelection = index;
                Choose(upper);
                break;
            case PostCombatScreenMode.TakeKind:
                TakeKindSelection = index;
                ChooseTakeKind(upper);
                break;
            case PostCombatScreenMode.TakeCoin:
                CoinActionSelection = index;
                if (upper == 'S')
                {
                    ChooseCoin();
                }
                else
                {
                    EndTake();
                }
                break;
            case PostCombatScreenMode.TakeItem:
                itemCommands?.Select(index);
                RunItemCommand(upper);
                break;
            case PostCombatScreenMode.ConfirmLeave:
                LeaveSelection = index;
                AnswerLeave(index);
                break;
        }
        return true;
    }

    /// <summary>
    /// Escape. MenuHorizontal returns #0, which the loot and take menus
    /// treat as Exit (postcbt.pas, lines 423 and 495); the lists close; the
    /// amount prompt takes 0; the leave question waits for Yes or No.
    /// </summary>
    public void Cancel()
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
            case PostCombatScreenMode.NpcShare:
            case PostCombatScreenMode.Summary:
                Activate();
                break;
            case PostCombatScreenMode.Menu:
                Choose('E');
                break;
            case PostCombatScreenMode.TakeKind:
                Mode = PostCombatScreenMode.Menu;
                ClampMenuSelection();
                break;
            case PostCombatScreenMode.TakeCoin:
            case PostCombatScreenMode.TakeItem:
                EndTake();
                break;
            case PostCombatScreenMode.TakeAmount:
                SubmitAmount(canceled: true);
                break;
            case PostCombatScreenMode.View:
                if (CharacterView is { } view && view.Cancel())
                {
                    EndView();
                }
                break;
        }
    }

    public void Type(char value)
    {
        if (Mode == PostCombatScreenMode.TakeAmount)
        {
            amount?.Type(value);
        }
        else if (Mode == PostCombatScreenMode.View &&
                 CharacterView is { } view)
        {
            HandleViewResult(view.Type(value));
        }
    }

    public void Backspace()
    {
        if (Mode == PostCombatScreenMode.TakeAmount)
        {
            amount?.Backspace();
        }
        else if (Mode == PostCombatScreenMode.View)
        {
            CharacterView?.Backspace();
        }
    }

    /// <summary>postcbt.pas:LootMenu, lines 489-509.</summary>
    private void Choose(char key)
    {
        switch (key)
        {
            case 'V':
                if (CurrentCharacter is { } current)
                {
                    // postcbt.pas:490 ViewCharMenu in the LOOT state:
                    // dropped money joins the treasure (money.pas:391).
                    CharacterView = new(
                        party,
                        current,
                        itemCatalog,
                        moneyDropped: LootSession.AddDroppedMoney,
                        random: random);
                    Mode = PostCombatScreenMode.View;
                }
                break;
            case 'T':
                BeginTakeFromMenu();
                break;
            case 'P':
                LootSession.PoolPartyMoney();
                ClampMenuSelection();
                break;
            case 'S':
                if (HasMoney)
                {
                    LootSession.SharePartyMoney();
                    ClampMenuSelection();
                }
                break;
            case 'D':
                LootSession.DetectMagic();
                // magic.pas:2611-2618 PrintCastSpellMsg (a miscast) and
                // the spell's AddEffectWithMessage text are drawn in the
                // message window (rows 18-22) with pauseOnly, one after
                // another.
                foreach (var cast in NoncombatCastMessages.Format(
                             LootSession.CastEvents
                                 .Where(cast => cast.Text is { Length: > 0 })
                                 .ToArray(),
                             party.Members))
                {
                    pendingCastMessages.Enqueue(cast);
                }
                if (pendingCastMessages.Count > 0)
                {
                    CastMessage = pendingCastMessages.Dequeue();
                }
                ClampMenuSelection();
                break;
            case 'E':
                if (HasMoney || HasItems)
                {
                    LeaveSelection = 0;
                    Mode = PostCombatScreenMode.ConfirmLeave;
                }
                else
                {
                    ReturnRequested = true;
                }
                break;
        }
    }

    /// <summary>postcbt.pas:LootTakeMenu, lines 406-438.</summary>
    private void BeginTakeFromMenu()
    {
        if (HasMoney && HasItems)
        {
            TakeKindSelection = 0;
            Mode = PostCombatScreenMode.TakeKind;
        }
        else if (HasMoney)
        {
            BeginTakeMoney(PostCombatScreenMode.Menu);
        }
        else if (HasItems)
        {
            BeginTakeItems(PostCombatScreenMode.Menu);
        }
    }

    private void ChooseTakeKind(char key)
    {
        switch (key)
        {
            case 'M':
                BeginTakeMoney(PostCombatScreenMode.TakeKind);
                break;
            case 'I':
                BeginTakeItems(PostCombatScreenMode.TakeKind);
                break;
            default:
                Mode = PostCombatScreenMode.Menu;
                ClampMenuSelection();
                break;
        }
    }

    private void BeginTakeMoney(PostCombatScreenMode returnMode)
    {
        takeReturnMode = returnMode;
        CoinSelection = 0;
        CoinActionSelection = 0;
        ListCoins();
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 477-497.</summary>
    private void ListCoins()
    {
        coinChoices.Clear();
        for (var index = (int)CoinType.Jewelry;
             index >= (int)CoinType.Silver;
             index--)
        {
            var coin = (CoinType)index;
            if (LootSession.Money[coin] > 0)
            {
                coinChoices.Add(coin);
            }
        }
        if (coinChoices.Count == 0)
        {
            EndTake();
            return;
        }
        CoinSelection = Math.Min(CoinSelection, coinChoices.Count - 1);
        Mode = PostCombatScreenMode.TakeCoin;
    }

    private void ChooseCoin()
    {
        if ((uint)CoinSelection >= (uint)coinChoices.Count)
        {
            return;
        }
        takeCoin = coinChoices[CoinSelection];
        // TMoneyW(treasureMoney)[mType].lo: the low word of the amount.
        amount = new(unchecked((ushort)LootSession.Money[takeCoin]));
        Mode = PostCombatScreenMode.TakeAmount;
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 505-518, and TakeMoney.</summary>
    private void SubmitAmount(bool canceled)
    {
        var requested = amount?.Confirm(canceled) ?? 0;
        amount = null;
        var result = LootSession.TakeMoney(takeCoin, requested);
        if (!result.Succeeded && CurrentCharacter is not null)
        {
            Message = "Overloaded";
        }
        if (HasMoney)
        {
            ListCoins();
        }
        else
        {
            EndTake();
        }
    }

    /// <summary>
    /// postcbt.pas:LootTakeItemMenu, lines 371-374: idx starts at 0 and
    /// the cursor on the first item. MenuVertical pulls the page top back
    /// to idx (menucore.pas:661-664), so the first page shows.
    /// </summary>
    private void BeginTakeItems(PostCombatScreenMode returnMode)
    {
        takeReturnMode = returnMode;
        itemMenu = null;
        OpenItemMenu(selection: 0, firstVisible: 0);
        Mode = PostCombatScreenMode.TakeItem;
    }

    /// <summary>
    /// postcbt.pas:LootTakeItemSelection (lines 347-357): one
    /// MenuVertical call over the treasure items, in the window 1,1 to
    /// 38,22 with Take and Exit. MenuVertical sets horizontalChoice 1
    /// (menucore.pas:650), so the command row starts on Take.
    /// </summary>
    private void OpenItemMenu(int selection, int firstVisible)
    {
        // PORT DEFECT: Item does not keep the record's inUse byte
        // (types.pas:22). MenuVertical (menucore.pas:500, 568-591) draws a
        // treasure item whose inUse is set as a label and skips it; here
        // every treasure item is a selectable member.
        var members = ItemRows
            .Select(row => new LabeledVerticalMenuMember(row, IsLabel: false))
            .ToArray();
        // idx is kept after the taken item is freed and may be past the
        // end; MenuVertical's Inc(idx)/MoveLine(False) (lines 668-669)
        // brings it back to count - 1, the same as clamping here.
        itemMenu = new LabeledVerticalMenu(
            members,
            ItemWindowRows,
            commands: "Take",
            selection: Math.Min(selection, members.Length - 1),
            firstVisible: firstVisible);
        itemCommands = new HorizontalMenuSession(itemMenu.CommandText);
    }

    /// <summary>
    /// menucore.pas:MenuVertical, lines 699-716, and LootTakeItemMenu
    /// (lines 376-397): N and P turn the page and the menu runs again; T
    /// (or Enter on Take) takes the highlighted item; E or Escape ends.
    /// </summary>
    private void RunItemCommand(char key)
    {
        switch (key)
        {
            case 'N':
                TurnItemPage(down: true);
                break;
            case 'P':
                TurnItemPage(down: false);
                break;
            case 'T':
                TakeSelectedItem();
                break;
            default:
                EndTake();
                break;
        }
    }

    /// <summary>
    /// Page Down and Page Up (menucore.pas:701-702): a page turn when Next
    /// or Prev is offered.
    /// </summary>
    public void TurnItemPage(bool down)
    {
        if (Mode != PostCombatScreenMode.TakeItem ||
            itemMenu is not { } menu ||
            !(down ? menu.HasNextPage : menu.HasPreviousPage))
        {
            return;
        }
        Message = null;
        menu.MovePage(down);
        // The loop runs MenuHorizontal again over the rebuilt command
        // row; the highlight stays unless its option is gone.
        var choice = itemCommands!.Selection;
        itemCommands = new HorizontalMenuSession(menu.CommandText);
        if (choice < itemCommands.Options.Count)
        {
            itemCommands.Select(choice);
        }
    }

    /// <summary>postcbt.pas:LootTakeItemMenu, lines 375-397.</summary>
    private void TakeSelectedItem()
    {
        var selection = ItemSelection;
        var firstVisible = ItemFirstVisible;
        if (!LootSession.TakeItem(selection))
        {
            Message = LootSession.Status;
        }
        if (!HasItems)
        {
            itemMenu = null;
            itemCommands = null;
            EndTake();
            return;
        }
        // The loop calls LootTakeItemSelection again, taken or not
        // (line 377), keeping idx and the page top.
        OpenItemMenu(selection, firstVisible);
    }

    /// <summary>
    /// Leaves a take list. From Money/Items the menu runs again only while
    /// both are left (postcbt.pas:LootTakeMenu, lines 428-430).
    /// </summary>
    private void EndTake()
    {
        if (takeReturnMode == PostCombatScreenMode.TakeKind &&
            HasMoney && HasItems)
        {
            Mode = PostCombatScreenMode.TakeKind;
            return;
        }
        Mode = PostCombatScreenMode.Menu;
        ClampMenuSelection();
    }

    /// <summary>postcbt.pas:LootMenu, lines 503-508: No (1) leaves.</summary>
    private void AnswerLeave(int index)
    {
        if (index == 1)
        {
            ReturnRequested = true;
            return;
        }
        Mode = PostCombatScreenMode.Menu;
    }

    /// <summary>
    /// Runs what a View input asked for, whether Enter or a hotkey chose
    /// it. The post-combat view is opened without Use (viewchar.pas:485-489
    /// offers it only camping, exploring or in combat).
    /// </summary>
    private void HandleViewResult(CharacterViewResult result)
    {
        switch (result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                EndView();
                return;
            case CharacterViewResultKind.UseItem:
                throw new InvalidOperationException(
                    "The post-combat view does not offer Use.");
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.Kind,
                    "Unknown character view result.");
        }
    }

    private void EndView()
    {
        CharacterView = null;
        Mode = PostCombatScreenMode.Menu;
        ClampMenuSelection();
    }

    private void ClampMenuSelection() =>
        MenuSelection = Math.Min(MenuSelection, MenuOptions.Count - 1);

    // money.pas:ParseMoneyType, lines 418-455.
    private static string TakeTypeName(CoinType coin) =>
        coin switch
        {
            CoinType.Gems => "Gems ",
            CoinType.Platinum => "platinum ",
            CoinType.Bronze => "bronze ",
            CoinType.Silver => "silver ",
            CoinType.Steel => "steel ",
            CoinType.Copper => "Copper ",
            CoinType.Jewelry => "Jewelry ",
            _ => string.Empty,
        };
}
