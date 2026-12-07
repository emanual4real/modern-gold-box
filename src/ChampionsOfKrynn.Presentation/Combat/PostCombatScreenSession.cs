using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class PostCombatScreenSession
{
    private readonly Party party;

    public PostCombatScreenSession(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        bool duel = false,
        bool reviveZone = false,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        WithheldExperience = withholdExperience;
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(combatants);
        Combat = combat;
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
            loot = MergeTreasure(
                loot,
                pendingTreasure);
        }
        ExperienceAwards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                Resolution,
                combatants,
                duel,
                loot.Money,
                loot.Items,
                withholdExperience);
        (SourceCombatResult, MonstersDefeated, BankFlagRaised) =
            PostCombatResolver.CompleteCreatureCleanup(
                party, combatants, Resolution, duel, reviveZone);
        var npcShare = NpcTreasureShareService.Share(
            party,
            loot.Money);
        loot = loot with
        {
            Money = npcShare.RemainingMoney,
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
            itemCatalog);
    }

    public CombatEncounterResult Combat { get; }

    public PostCombatResolution Resolution { get; }
    public ushort SourceCombatResult { get; }
    public ushort MonstersDefeated { get; }
    public bool BankFlagRaised { get; }
    public bool WithheldExperience { get; }
    public PostCombatLootSession LootSession { get; }
    public PostCombatLoot Loot => LootSession.RemainingLoot();
    public IReadOnlyList<Character> NpcShareRecipients { get; }
    public IReadOnlyList<string> NpcShareMessages { get; }

    public IReadOnlyDictionary<CharacterId, int>
        ExperienceAwards { get; }

    public bool ReturnRequested { get; private set; }
    public PostCombatScreenMode Mode { get; private set; } =
        PostCombatScreenMode.Summary;
    public bool AbandonSelected { get; private set; }
    public string MoneyAmount { get; private set; } =
        string.Empty;

    public IReadOnlyList<string> MemberLines =>
        party.Members
            .Select(member =>
                $"{member.Identity.Name} HP " +
                $"{member.CurrentHitPoints}/" +
                $"{member.MaximumHitPoints} {member.Status}")
            .ToArray();

    public void Activate()
    {
        if (Mode == PostCombatScreenMode.Summary)
        {
            if (!LootSession.HasTreasure)
            {
                ReturnRequested = true;
                return;
            }
            Mode = PostCombatScreenMode.LootMenu;
            return;
        }

        if (Mode == PostCombatScreenMode.LootMenu)
        {
            RequestExit();
            return;
        }

        if (AbandonSelected)
        {
            ReturnRequested = true;
        }
        else
        {
            Mode = PostCombatScreenMode.LootMenu;
        }
    }

    public void RequestExit()
    {
        if (Mode != PostCombatScreenMode.LootMenu)
        {
            return;
        }
        if (LootSession.HasTreasure)
        {
            AbandonSelected = false;
            Mode = PostCombatScreenMode.ConfirmAbandon;
        }
        else
        {
            ReturnRequested = true;
        }
    }

    public void SelectAbandon(bool value) =>
        AbandonSelected = value;

    public void BeginMoneyTake()
    {
        if (Mode == PostCombatScreenMode.LootMenu &&
            LootSession.Money != Money.Empty)
        {
            MoneyAmount = string.Empty;
            Mode = PostCombatScreenMode.TakeMoney;
        }
    }

    public void TypeMoneyDigit(char digit)
    {
        if (Mode == PostCombatScreenMode.TakeMoney &&
            digit is >= '0' and <= '9' &&
            MoneyAmount.Length < 18)
        {
            MoneyAmount += digit;
        }
    }

    public void BackspaceMoneyAmount()
    {
        if (Mode == PostCombatScreenMode.TakeMoney &&
            MoneyAmount.Length > 0)
        {
            MoneyAmount =
                MoneyAmount[..^1];
        }
    }

    public void SubmitMoneyTake()
    {
        if (Mode != PostCombatScreenMode.TakeMoney)
        {
            return;
        }
        if (LootSession.TryTakeMoney(MoneyAmount))
        {
            MoneyAmount = string.Empty;
            Mode = PostCombatScreenMode.LootMenu;
        }
    }

    public void CancelMoneyTake()
    {
        if (Mode == PostCombatScreenMode.TakeMoney)
        {
            MoneyAmount = string.Empty;
            Mode = PostCombatScreenMode.LootMenu;
        }
    }

    public void BeginCharacterView()
    {
        if (Mode == PostCombatScreenMode.LootMenu &&
            LootSession.CurrentCharacter is not null)
        {
            Mode = PostCombatScreenMode.ViewCharacter;
        }
    }

    public void EndCharacterView()
    {
        if (Mode == PostCombatScreenMode.ViewCharacter)
        {
            Mode = PostCombatScreenMode.LootMenu;
        }
    }

    public void CancelAbandon()
    {
        if (Mode == PostCombatScreenMode.ConfirmAbandon)
        {
            Mode = PostCombatScreenMode.LootMenu;
        }
    }

    private static PostCombatLoot MergeTreasure(
        PostCombatLoot combatLoot,
        PostCombatLoot pending)
    {
        var left = combatLoot.Money;
        var right = pending.Money;
        return new(
            new(
                checked(left.Silver + right.Silver),
                checked(left.Copper + right.Copper),
                checked(left.Bronze + right.Bronze),
                checked(left.Platinum + right.Platinum),
                checked(left.Steel + right.Steel),
                checked(left.Gems + right.Gems),
                checked(left.Jewelry + right.Jewelry)),
            combatLoot.Items
                .Concat(pending.Items)
                .ToArray());
    }
}
