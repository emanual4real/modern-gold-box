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
        BaseItemCatalog? itemCatalog = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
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
        ExperienceAwards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                Resolution,
                combatants,
                duel,
                loot.Money,
                loot.Items);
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
    public PostCombatLootSession LootSession { get; }
    public PostCombatLoot Loot => LootSession.RemainingLoot();
    public IReadOnlyList<Character> NpcShareRecipients { get; }
    public IReadOnlyList<string> NpcShareMessages { get; }

    public IReadOnlyDictionary<CharacterId, int>
        ExperienceAwards { get; }

    public bool ReturnRequested { get; private set; }

    public IReadOnlyList<string> MemberLines =>
        party.Members
            .Select(member =>
                $"{member.Identity.Name} HP " +
                $"{member.CurrentHitPoints}/" +
                $"{member.MaximumHitPoints} {member.Status}")
            .ToArray();

    public void Activate() => ReturnRequested = true;
}
