using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Characters;

public enum PoolTrainingOutcome
{
    /// <summary>OVL16.PAS:1235-1239: the character is not Okay, asked before the fee.</summary>
    NotConscious,

    /// <summary>OVL16.PAS:1236-1242: less than 1000 gold pieces.</summary>
    CannotPay,

    /// <summary>The hall trains none of the classes held.</summary>
    ClassNotTrained,

    /// <summary>No class held, and trained here, has the experience for its next level.</summary>
    NotEnoughExperience,

    Ready,
}

/// <summary>OVL16.PAS:1198-1349, TrainCharacter, on the shared <see cref="LevelTrainingRules"/>.</summary>
public static class PoolTraining
{
    public const int Cost = 1000;

    // Experience for level 2 up, per class (POOLVARS.PAS, ExperienceTable at DS:409B); druids and monks have none.
    // DECIDED (user, 2026-12-27): the game's table has no paladin or ranger row (-1), since it offers neither class;
    // they take DKK's experience up to level 8, the fighter's limit.
    private static readonly int[][] Experience =
    [
        [1501, 3001, 6001, 13001, 27501],
        [],
        [2001, 4001, 8001, 18001, 35001, 70001, 125001],
        [2751, 5501, 12001, 24001, 45001, 95001, 175001],
        [2251, 4501, 10001, 20001, 40001, 90001, 150001],
        [2501, 5001, 10001, 22501, 40001],
        [1251, 2501, 5001, 10001, 20001, 42501, 70001, 110001],
        [],
    ];

    /// <summary>The experience for the level after <paramref name="level"/>, 0 when there is none.</summary>
    public static int NextLevel(CharacterClass which, int level)
    {
        var table = Experience[(int)which];
        return level >= 1 && level <= table.Length ? table[level - 1] : 0;
    }

    /// <summary>RES12.PAS:1823-1878, IsMaxClassLevel: the race has reached its limit in the class.</summary>
    public static bool Capped(PoolCharacter character, CharacterClass which)
    {
        ArgumentNullException.ThrowIfNull(character);
        var level = character.Level(which);
        var strength = character.Score(Ability.Strength);
        if (level == 0)
        {
            return false;
        }

        if (character.Race == Race.HalfElf && which == CharacterClass.Cleric)
        {
            return level == 5;
        }

        if (which != CharacterClass.Fighter)
        {
            return false;
        }

        // The level a Strength below 17 stops at; 17 goes one higher.
        (int Limit, bool AlwaysAt) = character.Race switch
        {
            Race.Dwarf => (7, false),
            Race.Elf => (5, true),
            Race.HalfElf => (6, true),
            Race.Halfling => (4, true),
            _ => (0, false),
        };
        if (character.Race == Race.Gnome)
        {
            return level == 6 || (level == 5 && strength < 18);
        }

        return Limit > 0 && ((level == Limit && strength < 17)
            || (level == Limit + 1 && strength == 17)
            || (AlwaysAt && level == Limit + 2));
    }

    /// <summary>
    /// Any class held has the experience for its next level, whatever a hall trains or the fee (DKK
    /// charhlp.pas:1783-1806, CanLevelUp).
    /// </summary>
    public static bool IsReadyToTrain(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return LevelTrainingRules.HasEarnedLevel(
            character.ClassLevels, character.Experience, byte.MaxValue, ClassTables.TrainingClassBits,
            (index, _) => Capped(character, (CharacterClass)index),
            (index, level) => NextLevel((CharacterClass)index, level));
    }

    /// <summary>
    /// What a visit to a hall finds. Experience past the level after next is cut before the refusals, so a refused or
    /// declined visit costs it too (OVL16.PAS:1290-1295).
    /// </summary>
    /// <param name="hall">The classes the hall trains, a mask over <see cref="ClassTables.TrainingClassBits"/>.</param>
    /// <returns>The outcome, and for <see cref="PoolTrainingOutcome.Ready"/> the classes that may gain a level.</returns>
    /// <param name="cheat">
    /// The 'J' cheat (StingCheat): no check of the character's state, money, experience or the hall's classes; every class
    /// held, under its limit and with a next level advances.
    /// </param>
    public static (PoolTrainingOutcome Outcome, byte Allowed) Plan(PoolCharacter character, byte hall, bool cheat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (cheat)
        {
            return CheatPlan(character);
        }

        if (character.Status != CreatureStatus.Okay)
        {
            return (PoolTrainingOutcome.NotConscious, 0);
        }

        if (PoolCoins.GoldValue(character) < Cost)
        {
            return (PoolTrainingOutcome.CannotPay, 0);
        }

        var readiness = LevelTrainingRules.Find(
            character.ClassLevels, character.Experience, false, ClassTables.TrainingClassBits,
            (index, _) => Capped(character, (CharacterClass)index),
            (index, level) => NextLevel((CharacterClass)index, level));
        if (readiness.Trim > 0)
        {
            character.Experience = readiness.Trim;
        }

        if ((readiness.Held & hall) == 0)
        {
            return (PoolTrainingOutcome.ClassNotTrained, 0);
        }

        return (readiness.Ready & hall) == 0
            ? (PoolTrainingOutcome.NotEnoughExperience, (byte)0)
            : (PoolTrainingOutcome.Ready, unchecked((byte)(readiness.Ready & hall)));
    }

    // OVL16.PAS:1235-1310 with StingCheat set. The experience is still cut as on any visit.
    // DECIDED (user, 2026-12-29): with no class to advance, OVL16.PAS:1297-1310 still asks to train and then adds a hit
    // point; the port refuses with "not enough experience", as the Krynn trainers do.
    private static (PoolTrainingOutcome Outcome, byte Allowed) CheatPlan(PoolCharacter character)
    {
        byte ready = 0;
        var trim = 0;
        for (var index = 0; index < character.ClassLevels.Length; index++)
        {
            var which = (CharacterClass)index;
            var level = character.Level(which);
            if (level == 0 || Capped(character, which) || NextLevel(which, level) == 0)
            {
                continue;
            }

            ready |= ClassTables.TrainingClassBits[index];
            trim = LevelTrainingRules.Trimmed(trim, NextLevel(which, level + 1), character.Experience);
        }

        if (trim > 0)
        {
            character.Experience = trim;
        }

        return ready == 0 ? (PoolTrainingOutcome.NotEnoughExperience, (byte)0) : (PoolTrainingOutcome.Ready, ready);
    }

    /// <summary>The classes that gain a level.</summary>
    public static IReadOnlyList<CharacterClass> Advancing(PoolCharacter character, byte allowed)
    {
        ArgumentNullException.ThrowIfNull(character);
        return [.. LevelTrainingRules.AdvancingClasses(character.ClassLevels, allowed, ClassTables.TrainingClassBits)
            .Select(index => (CharacterClass)index)];
    }

    /// <summary>Takes the fee, raises the classes and adds their hit points.</summary>
    /// <returns>True when a magic-user gained a level and a spell is to be chosen.</returns>
    public static bool LevelUp(PoolCharacter character, byte allowed, DiceRoller dice, bool free = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var mageBefore = character.Level(CharacterClass.MagicUser);
        var classes = character.ClassLevels.Count(level => level > 0);
        var advancing = Advancing(character, allowed);
        if (!free)
        {
            PoolCoins.Pay(character, Cost);
        }

        foreach (var which in advancing)
        {
            character.ClassLevels[(int)which]++;

            // OVL16.PAS:1343-1349: each level gained also gives back one drained level's share of the lost hit points.
            if (character.DrainedLevels > 0)
            {
                character.LostHitPoints -= (byte)(character.LostHitPoints / character.DrainedLevels);
                character.DrainedLevels--;
            }
        }

        ClassStatistics.Recalculate(character);

        // DECIDED (user, 2026-12-27): the Krynn games' hit points (HitPoints.Roll). OVL16.PAS:1380-1400 adds the
        // Constitution bonus of every class and gains at least 1.
        var (rolled, bonus) = HitPoints.Roll(character, allowed, classes, dice);
        var missing = character.MaximumHitPoints - character.CurrentHitPoints;
        character.RolledHitPoints = unchecked((byte)(character.RolledHitPoints + rolled));
        character.MaximumHitPoints = unchecked((byte)(character.MaximumHitPoints + rolled + bonus));
        character.CurrentHitPoints = unchecked((byte)(character.MaximumHitPoints - missing));
        return character.Level(CharacterClass.MagicUser) > mageBefore;
    }

    /// <summary>OVL22.PAS:301-340, BuildSpellList kind 4: the unknown spells of a level the character has a slot for.</summary>
    // SOURCE DEFECT: OVL16.PAS:1370-1376 marks spell 0 known, which is the maximum hit points, when there is none to
    // choose; nothing is marked here.
    public static IReadOnlyList<int> LearnableSpells(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return [.. Enumerable.Range(1, PoolCharacter.SpellCount).Where(spell =>
        {
            var (spellClass, level) = ClassTables.Spells[spell];
            return level >= 1 && level <= PoolCharacter.SpellLevels
                && character.SpellSlots[spellClass][level - 1] > 0 && !character.KnownSpells[spell];
        })];
    }
}
