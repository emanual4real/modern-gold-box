using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Combat;

/// <summary>How a fight ended for the party (OVL05.PAS:188-353).</summary>
/// <param name="Experience">What each member got.</param>
/// <param name="Looted">A monster was left to loot, which the result screen calls a win.</param>
/// <param name="Removed">The monsters no longer in play (word 712).</param>
/// <param name="LeftBehind">The members a party that fled leaves behind.</param>
public sealed record PoolBattleResult(
    bool Destroyed, bool Fled, bool Looted, long Experience, int Removed, IReadOnlyList<PoolCharacter> LeftBehind);

/// <summary>Settles a fight (OVL05.PAS:ComputeBattleExperience, SettleBattleOutcome and RemoveBattleCombatants).</summary>
// Unimplemented: duels (DuelMode), which no ported command starts.
public static class PoolAftermath
{
    // OVL05.PAS:59-60.
    private const int MaximumWorthlessItems = 8, WorthlessItemChance = 3;

    /// <param name="monsters">The monsters that were fought.</param>
    /// <param name="treasure">The treasure before the party, which the monsters' money and items join.</param>
    /// <param name="noItemLoot">Word 739: the monsters' items are not looted.</param>
    /// <param name="fixedExperience">Word 742: the party is not destroyed however it stands (OVL05.PAS:213).</param>
    public static PoolBattleResult Settle(
        IReadOnlyList<PoolCharacter> party,
        IReadOnlyList<PoolCharacter> monsters,
        PoolTreasure treasure,
        bool noItemLoot,
        bool fixedExperience,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(treasure);
        ArgumentNullException.ThrowIfNull(random);

        var tally = new AfterCombatTally(
            duel: false, reviveZone: false, anyoneAlive: true,
            anyoneRunning: party.Any(member => member.Status == CreatureStatus.Running));
        foreach (var member in party)
        {
            tally.Count(member.Status, member.Side == 0, member.Npc);
        }

        var destroyed = tally.Defeated && !fixedExperience;
        var removed = AftermathRules.CountRemoved(
            monsters.Select(monster => (monster.Status, monster.Status == CreatureStatus.Okay))).Defeated;
        var looted = false;
        long experience = 0;
        if (tally.Won)
        {
            var defeated = Loot(monsters, treasure, noItemLoot, random, out looted);
            // OVL05.PAS:222: members out of play, and the animated, do not divide it.
            var sharers = party.Count(member => member.Status == CreatureStatus.Okay);
            experience = PoolTreasureRewards.Experience(treasure, Math.Max(1, sharers), defeated);
            foreach (var member in party.Where(member => member.Status is CreatureStatus.Okay or CreatureStatus.Animated))
            {
                PoolTreasureRewards.Award(member, experience);
            }
        }

        List<PoolCharacter> leftBehind = [];
        if (!destroyed)
        {
            foreach (var member in party)
            {
                if (!tally.Fled)
                {
                    AftermathRules.RestoreSurvivor(member, reviveZone: false);
                }
                else if (member.Status == CreatureStatus.Running)
                {
                    member.Status = CreatureStatus.Okay;
                }
                else
                {
                    leftBehind.Add(member);
                }
            }
        }

        return new(destroyed, tally.Fled, looted, experience, removed, leftBehind);
    }

    // OVL05.PAS:92-130: every monster that did not get away, standing or not, gives its money, its experience and its items.
    private static long Loot(
        IReadOnlyList<PoolCharacter> monsters, PoolTreasure treasure, bool noItemLoot, IRandom random, out bool looted)
    {
        long experience = 0;
        var worthless = 0;
        looted = false;
        foreach (var monster in monsters.Where(monster => monster.Status != CreatureStatus.Running))
        {
            looted = true;
            for (var kind = 0; kind < treasure.Money.Length; kind++)
            {
                treasure.Money[kind] += monster.Coins[kind];
            }

            experience += monster.ExperienceValue + (monster.ExperiencePerHitPoint * monster.RolledHitPoints);
            if (noItemLoot)
            {
                continue;
            }

            foreach (var item in monster.Items)
            {
                // SOURCE DEFECT: OVL05.PAS:102-104 counts every item taken towards the eight worthless ones.
                if (item.Value > 0 ||
                    (worthless < MaximumWorthlessItems && random.Next(1, 10) <= WorthlessItemChance))
                {
                    worthless++;
                    var taken = item.Clone();
                    taken.Equipped = false;
                    treasure.Items.Insert(0, taken);
                }
            }
        }

        return experience;
    }
}
