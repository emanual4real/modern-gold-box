using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public static class PostCombatExperienceCalculator
{
    public static IReadOnlyDictionary<CharacterId, int> AwardCombat(
        Party party,
        PostCombatResolution resolution,
        IReadOnlyList<CombatantState> combatants,
        bool duel,
        Money? lootMoney = null,
        IEnumerable<Item>? treasureItems = null,
        bool withholdExperience = false,
        Character? currentCharacter = null)
    {
        var share = CalculateCombatShare(
            party,
            resolution,
            combatants,
            duel,
            lootMoney,
            treasureItems,
            currentCharacter);
        return share is { } value
            ? Award(
                party,
                value,
                withholdExperience,
                resolution.ExperienceRecipients)
            : new Dictionary<CharacterId, int>();
    }

    /// <summary>
    /// The experience each character is awarded before class adjustment
    /// (GDVars.expShare, which postcbt.pas:PostCombatSummary prints), or
    /// null when the battle awards none: it was not won, or no member is
    /// in play.
    /// </summary>
    public static int? CalculateCombatShare(
        Party party,
        PostCombatResolution resolution,
        IReadOnlyList<CombatantState> combatants,
        bool duel,
        Money? lootMoney = null,
        IEnumerable<Item>? treasureItems = null,
        Character? currentCharacter = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(combatants);
        if (resolution.Outcome != CombatOutcome.PlayerVictory ||
            party.Members.Count == 0)
        {
            return null;
        }

        // postcbt.pas:107 divides by partySize - nonAnimCount, counted
        // before survivors were restored (PostCombatResolution).
        var recipients = resolution.ExperienceRecipients?.Count ??
            party.Members.Count(member =>
                member.InPlay &&
                member.Status != CreatureStatus.Animated);
        if (recipients == 0)
        {
            // SOURCE DEFECT (postcbt.pas:107): a battle won with every
            // standing member animated divides by zero (runtime error
            // 200). PORT DEFECT: the port awards nothing instead of
            // stopping the game.
            return null;
        }

        return duel
            // postcbt.pas:57-58 reads GDVars.curChar: the last bank owner
            // when BankPoolClone gave anything back
            // (CombatEndResult.LastBankOwner), else the party's current
            // character.
            ? CalculateDuelShare(
                currentCharacter ??
                party.Current ??
                throw new InvalidOperationException(
                    "A duel requires a current character."))
            : CalculateLootShare(
                combatants.Where(combatant =>
                    combatant.Side == CombatSide.Enemy),
                lootMoney ?? Money.Empty,
                treasureItems ?? [],
                recipients);
    }

    /// <summary>
    /// postcbt.pas:57-58: levelHighest * 100 of the current character; a
    /// level of 0 (for example a monster left as curChar by BankPoolClone,
    /// line 629) gives a share of 0.
    /// </summary>
    public static int CalculateDuelShare(Character current) =>
        checked(
            current?.Progression.HighestLevel is sbyte and >= 0
                ? current.Progression.HighestLevel * 100
                : throw new ArgumentException(
                    "The current character has no duel level.",
                    nameof(current)));

    public static int CalculateLootShare(
        IEnumerable<CombatantState> defeatedEnemies,
        Money lootMoney,
        IEnumerable<Item> treasureItems,
        int survivingRecipientCount)
    {
        ArgumentNullException.ThrowIfNull(defeatedEnemies);
        ArgumentNullException.ThrowIfNull(lootMoney);
        ArgumentNullException.ThrowIfNull(treasureItems);
        ArgumentOutOfRangeException.ThrowIfNegative(survivingRecipientCount);
        if (survivingRecipientCount == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(survivingRecipientCount),
                "A combat share requires at least one surviving recipient.");
        }

        var total = checked(
            defeatedEnemies
                .Where(enemy =>
                    enemy.Side == CombatSide.Enemy &&
                    enemy.Character.Status is not (
                        CreatureStatus.Okay or
                        CreatureStatus.Running))
                .Sum(enemy =>
                    enemy.Character.Progression.ExperienceAward +
                    enemy.Character.Progression.ExperienceBonusPerHitPoint *
                        enemy.Character.Progression.RolledHitPoints));
        total = checked(total +
            (int)(lootMoney.Silver / 100) +
            (int)(lootMoney.Copper / 20) +
            (int)(lootMoney.Bronze / 10) +
            (int)lootMoney.Platinum +
            checked((int)AfterCombatRules.TreasureExperience(
                lootMoney.Steel,
                lootMoney.Gems,
                lootMoney.Jewelry,
                treasureItems.Select(item => (int)item.Plus))));
        return checked(total / survivingRecipientCount);
    }

    /// <param name="recipients">
    /// The members AwardExperience gives a share to (postcbt.pas:118, in
    /// play and not animated when it ran); null reads each member's
    /// current state.
    /// </param>
    public static IReadOnlyDictionary<CharacterId, int> Award(
        Party party,
        int share,
        bool withholdExperience,
        IReadOnlyCollection<CharacterId>? recipients = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentOutOfRangeException.ThrowIfNegative(share);
        if (withholdExperience)
        {
            return new Dictionary<CharacterId, int>();
        }

        var awards = new Dictionary<CharacterId, int>();
        foreach (var member in party.Members)
        {
            if (recipients is not null
                    ? !recipients.Contains(member.Identity.Id)
                    : !member.InPlay ||
                        member.Status == CreatureStatus.Animated)
            {
                continue;
            }

            var award = CalculateMemberAward(member, share);
            member.Progression.Experience = checked(
                member.Progression.Experience + award);
            awards.Add(member.Identity.Id, award);
        }

        return awards;
    }

    private static int CalculateMemberAward(
        Character member,
        int share) =>
        checked((int)AfterCombatRules.MemberExperience(
            member.Identity.CharacterClass,
            ability => member.Abilities[ability].Current,
            share));
}
