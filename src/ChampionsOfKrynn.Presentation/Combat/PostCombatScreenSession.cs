using Krynn.Core.Treasure;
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
/// menu, which is the shared <see cref="TreasureScreen"/>; this is its host.
/// </summary>
public sealed class PostCombatScreenSession : ITreasureHost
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

    public IReadOnlyList<string> CurrentOptions =>
        Mode is PostCombatScreenMode.NpcShare or PostCombatScreenMode.Summary ? [ContinuePrompt] : [];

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

    /// <summary>Left and Right.</summary>
    public void MoveSelection(int step)
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
                AcknowledgeDestroyed();
                break;
            case PostCombatScreenMode.View:
                CharacterView?.MoveHorizontal(step);
                break;
        }
    }

    /// <summary>Up and Down.</summary>
    public void MoveVertical(int step)
    {
        Message = null;
        switch (Mode)
        {
            case PostCombatScreenMode.PartyDestroyed:
                AcknowledgeDestroyed();
                break;
            case PostCombatScreenMode.View:
                CharacterView?.MoveSelection(step);
                break;
        }
    }

    /// <summary>Enter.</summary>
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
                    Mode = PostCombatScreenMode.Treasure;
                }
                else
                {
                    ReturnRequested = true;
                }
                break;
            case PostCombatScreenMode.View:
                if (CharacterView is { } view)
                {
                    HandleViewResult(view.Activate());
                }
                break;
        }
    }

    /// <summary>Escape.</summary>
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
        if (Mode == PostCombatScreenMode.View &&
            CharacterView is { } view)
        {
            HandleViewResult(view.Type(value));
        }
    }

    public void Backspace()
    {
        if (Mode == PostCombatScreenMode.View)
        {
            CharacterView?.Backspace();
        }
    }

    /// <summary>postcbt.pas:LootMenu, line 490: the current character's sheet, from the loot menu.</summary>
    public void ViewMember()
    {
        if (Mode == PostCombatScreenMode.Treasure && CurrentCharacter is { } current)
        {
            // ViewCharMenu in the LOOT state: dropped money joins the treasure (money.pas:391).
            CharacterView = new(
                party,
                current,
                itemCatalog,
                moneyDropped: LootSession.AddDroppedMoney,
                random: random);
            Mode = PostCombatScreenMode.View;
        }
    }

    /// <summary>Detect Magic from the loot menu; its messages hold the input while they show.</summary>
    public void DetectMagic()
    {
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
    }

    /// <summary>The loot menu was left.</summary>
    public void CloseTreasure() => ReturnRequested = true;

    // gdconsts.pas and postcbt.pas:LootMenu (499-502), LootTakeMenu (416) and money.pas:TakeMoneyMenu (498).
    TreasureTexts ITreasureHost.Texts { get; } = new(
        "Take: ",
        "Select type of coin ",
        "Items: ",
        "There is still treasure left.  ",
        "Do you want to go back and claim your treasure?");

    /// <summary>postcbt.pas:LootMenu, lines 467-486: <see cref="LootMenuRules"/>.</summary>
    bool ITreasureHost.Offers(TreasureCommand command) =>
        LootMenuRules.Offers((LootChoice)command, HasMoney, HasItems, LootSession.CanDetectMagic);

    bool ITreasureHost.HasCoins => HasMoney;

    // money.pas:TakeMoneyMenu, lines 481-496: each coin is put at the front, so Jewelry comes first.
    IReadOnlyList<TreasureCoin> ITreasureHost.Coins
    {
        get
        {
            var coins = new List<TreasureCoin>();
            for (var index = (int)CoinType.Jewelry; index >= (int)CoinType.Silver; index--)
            {
                var coin = (CoinType)index;
                var amount = LootSession.Money[coin];
                if (amount > 0)
                {
                    coins.Add(new(
                        index,
                        $"{MoneyNames[index]} {amount}",
                        // TMoneyW(treasureMoney)[mType].lo: the low word of the amount.
                        unchecked((ushort)amount),
                        coin == CoinType.Gems
                            ? $"How Many {TakeTypeName(coin)}will you take? "
                            : $"How much {TakeTypeName(coin)}will you take? "));
                }
            }
            return coins;
        }
    }

    // postcbt.pas:LootTakeItemSelection, lines 349-353.
    // PORT DEFECT: Item does not keep the record's inUse byte (types.pas:22). MenuVertical (menucore.pas:500, 568-591) draws a
    // treasure item whose inUse is set as a label and skips it; here every treasure item can be picked.
    IReadOnlyList<string> ITreasureHost.ItemRows =>
        LootSession.Items
            .Select(item => ItemDisplayNameService.Format(item, LootSession.DetectsMagic))
            .ToArray();

    // money.pas:TakeMoneyMenu, lines 505-518, and TakeMoney.
    string? ITreasureHost.TakeCoins(int id, ushort amount) =>
        !LootSession.TakeMoney((CoinType)id, amount).Succeeded && CurrentCharacter is not null ? "Overloaded" : null;

    string? ITreasureHost.TakeItem(int index) => LootSession.TakeItem(index) ? null : LootSession.Status;

    void ITreasureHost.Pool() => LootSession.PoolPartyMoney();

    void ITreasureHost.Share()
    {
        if (HasMoney)
        {
            LootSession.SharePartyMoney();
        }
    }

    int ITreasureHost.PartyCount => party.Members.Count;

    int ITreasureHost.CurrentIndex =>
        party.Members.ToList().FindIndex(member => ReferenceEquals(member, party.Current));

    void ITreasureHost.SelectAdjacent(byte key)
    {
        if (key == 72)
        {
            party.SelectPrevious();
        }
        else
        {
            party.SelectNext();
        }
    }

    void ITreasureHost.SelectMember(int index) => party.TrySelectIndex(index);

    PartyPanelBounds ITreasureHost.RosterArea =>
        new(RosterLeft, RosterRight, RosterTop, RosterTop + party.Members.Count - 1);

    // eclmenu.pas:MenuHorizontalCharacterSelect, lines 947-951.
    bool ITreasureHost.LeaveQuestionChangesCharacter => true;

    double ITreasureHost.MessageMilliseconds => messageSeconds * 1000;

    // The window frame is on the text grid; the canvas over it only has to lose what was drawn before.
    void ITreasureHost.DrawWindow(IndexedCanvas canvas) => CanvasText.ClearRect(canvas, 0, 0, 39, 24);

    // The roster is on the text grid, which is drawn again each frame.
    void ITreasureHost.DrawRoster(IndexedCanvas canvas)
    {
    }

    /// <summary>The roster's columns and first row beside the loot picture (charhlp.pas:DisplayParty).</summary>
    public const int RosterLeft = 17;

    public const int RosterRight = 38;

    public const int RosterTop = 4;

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
        Mode = PostCombatScreenMode.Treasure;
    }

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
