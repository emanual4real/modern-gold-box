using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>
/// postcbt.pas:DetermineCombatResults' verdict (CoK 153-207, DKK 140-200), built up one party member at a time, before the
/// member's effects are removed.
/// </summary>
public sealed class AfterCombatTally
{
    private const byte NonPlayer = 0x80;

    /// <param name="duel">The fight is a duel: the party cannot be defeated.</param>
    /// <param name="reviveZone">The zone brings the fallen back.</param>
    /// <param name="anyoneAlive">Someone in the fight can still come back (<see cref="AfterCombatRules.IsAlive"/>).</param>
    /// <param name="anyoneRunning">A party member is running.</param>
    public AfterCombatTally(bool duel, bool reviveZone, bool anyoneAlive, bool anyoneRunning)
    {
        Defeated = !duel && !(reviveZone && anyoneAlive);
        Fled = anyoneRunning;
    }

    public bool Fled { get; private set; }

    public bool Defeated { get; private set; }

    public bool Won { get; private set; }

    /// <param name="onPartySide">The member fights for the party.</param>
    public void Count(CreatureStatus status, bool onPartySide, byte npc)
    {
        if (status is CreatureStatus.Running or CreatureStatus.Animated or CreatureStatus.Okay && onPartySide && npc < NonPlayer)
        {
            Defeated = false;
        }

        if (status is CreatureStatus.Animated or CreatureStatus.Okay)
        {
            Won = true;
            Fled = false;
        }
    }
}

/// <summary>postcbt.pas: the rules both games settle a fight by (DetermineLootExp, AwardExperience, DetermineCombatResults).</summary>
public static class AfterCombatRules
{
    public static bool IsAlive(CreatureStatus status, bool inPlay) =>
        inPlay || status is CreatureStatus.Unconscious or CreatureStatus.Running or CreatureStatus.Dying;

    /// <summary>In play and not animated: the member gets experience and is in the divisor.</summary>
    public static bool EarnsExperience(CreatureStatus status, bool inPlay) => inPlay && status != CreatureStatus.Animated;

    /// <summary>
    /// A member of a party that was neither defeated nor fled: a runner returns, an unconscious member with hit points gets up,
    /// and a dying one becomes unconscious; in a revive zone the dying and unconscious return with 1 hit point.
    /// </summary>
    public static void RestoreSurvivor(IHealable member, bool reviveZone)
    {
        ArgumentNullException.ThrowIfNull(member);
        switch (member.Status)
        {
            case CreatureStatus.Running:
            case CreatureStatus.Unconscious when member.HitPoints > 0:
                break;
            case CreatureStatus.Dying or CreatureStatus.Unconscious when reviveZone:
                member.HitPoints = 1;
                break;
            case CreatureStatus.Dying:
                member.Status = CreatureStatus.Unconscious;
                return;
            default:
                return;
        }

        member.Status = CreatureStatus.Okay;
        member.InPlay = true;
    }

    /// <summary>
    /// postcbt.pas:PostCombatCreatureCleanup (CoK 523-556, DKK 486-518), over the creatures that leave the party's list: those not
    /// in play count as defeated, the first one's state sets the first-monster-down flag, and a runner makes "one got away".
    /// </summary>
    public static (int Defeated, bool FirstDown, bool AnyRunning) CountRemoved(IEnumerable<(CreatureStatus Status, bool InPlay)> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        var creatures = removed.ToList();
        return (
            creatures.Count(creature => !creature.InPlay),
            creatures.Count > 0 && !creatures[0].InPlay,
            creatures.Any(creature => creature.Status == CreatureStatus.Running));
    }

    /// <summary>
    /// The experience of the pooled steel, gems and jewelry and of the magical items: 2, 250 and 2,200 a coin and 400 a plus.
    /// </summary>
    public static long TreasureExperience(long steel, long gems, long jewelry, IEnumerable<int> itemPluses)
    {
        ArgumentNullException.ThrowIfNull(itemPluses);
        return steel * 2 + gems * 250 + jewelry * 2200 + itemPluses.Where(plus => plus > 0).Sum(plus => plus * 400L);
    }

    /// <summary>
    /// postcbt.pas:AwardExperience: what a member of this class gets of the share. A single class with high prime requisites
    /// gets a tenth more, two classes half and three a third; a Knight has no prime requisite.
    /// </summary>
    // The cleric's Wisdom threshold is one below the others, in both sources.
    public static long MemberExperience(CharacterClass characterClass, Func<Ability, int> score, long share)
    {
        ArgumentNullException.ThrowIfNull(score);
        bool Over(Ability ability, int limit = 15) => score(ability) > limit;
        var bonus = share + share / 10;
        return characterClass switch
        {
            CharacterClass.Cleric => Over(Ability.Wisdom, 14) ? bonus : share,
            CharacterClass.Fighter => Over(Ability.Strength) ? bonus : share,
            CharacterClass.Paladin => Over(Ability.Strength) && Over(Ability.Wisdom) ? bonus : share,
            CharacterClass.Ranger => Over(Ability.Strength) && Over(Ability.Intelligence) && Over(Ability.Wisdom) ? bonus : share,
            CharacterClass.Mage => Over(Ability.Intelligence) ? bonus : share,
            CharacterClass.Thief => Over(Ability.Dexterity) ? bonus : share,
            CharacterClass.ClericFighter or CharacterClass.ClericRanger or CharacterClass.ClericMage or CharacterClass.ClericThief
                or CharacterClass.FighterMage or CharacterClass.FighterThief or CharacterClass.MageThief => share / 2,
            CharacterClass.ClericFighterMage or CharacterClass.FighterMageThief => share / 3,
            _ => share,
        };
    }
}
