using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

public enum TrainingOutcome
{
    /// <summary>chargen.pas:1672-1676: only a character who is okay can train.</summary>
    Unconscious,

    /// <summary>chargen.pas:1731-1733: none of the classes held is trained here.</summary>
    ClassNotTrained,

    /// <summary>chargen.pas:1734-1739: no class held, and trained here, has the experience for its next level.</summary>
    NotEnoughExperience,

    /// <summary>The classes in <see cref="TrainingPlan.Allowed"/> may gain a level.</summary>
    Ready,
}

/// <summary>What a visit to the trainer finds; <see cref="Character"/> carries the experience the source leaves it with.</summary>
public sealed record TrainingPlan(TrainingOutcome Outcome, DeathKnightsCharacter Character, byte Allowed);

/// <summary>chargen.pas:TrainingMenu (1646-1816): what a character may train in, and the level gained.</summary>
public static class CharacterTraining
{
    /// <summary>The classes of a trainer's mask that an automatic training (a new character's) takes.</summary>
    public const byte AllClasses = 0xFF;

    // classProgression's experience for the level after <level> (the table starts at level 2); 0 where the table ends (the source reads past
    // the array for a level of 18 or more).
    private static int Needed(DeathKnightsCharacter character, int classLevel, int level)
    {
        var row = ClassTables.ClassProgression[classLevel];
        return level is >= 1 and <= 17 ? row.Experience[level - 1] : 0;
    }

    /// <summary>
    /// chargen.pas:1668-1739: the classes ready to train, and, so a character gains a level at a time, the experience lowered to just under
    /// the level after next.
    /// </summary>
    // SOURCE DEFECT: chargen.pas:1704-1721 choose the class to ready, and the experience to keep, with abilityLevel and classLevel as the first
    // loop left them (those of the last class held), not those of each class; kept as it is.
    // SOURCE DEFECT: chargen.pas:1734-1737 lower the experience before testing whether a class can train here, so a visit to a trainer who
    // does not train the class still costs the experience; kept as it is.
    public static TrainingPlan Plan(DeathKnightsCharacter character, byte mask)
    {
        if (character.Status != CreatureStatus.Okay)
        {
            return new TrainingPlan(TrainingOutcome.Unconscious, character, 0);
        }
        var levels = character.Progression.ClassLevels;
        var race = (int)character.Identity.Race;
        long experience = character.Progression.Experience;
        byte ready = 0;
        byte held = 0;
        long words = 0;
        var lastLevel = 0;
        var lastClassLevel = 0;
        unchecked
        {
            for (var index = 0; index < 8; index++)
            {
                if (levels[index] <= 0)
                {
                    continue;
                }
                held += ClassTables.TrainingClassBits[index];
                lastLevel = levels[index];
                lastClassLevel = ClassCalculator.ClassSuborderIndex(character, (byte)index);
                var capped = ClassTables.RacialLevelCaps[race][index] <= levels[index];
                var needed = Needed(character, lastClassLevel, lastLevel);
                if (!capped && needed <= experience && needed > 0)
                {
                    ready += ClassTables.TrainingClassBits[index];
                    var next = Needed(character, lastClassLevel, lastLevel + 1);
                    if (next > 0 && experience >= next && next > words)
                    {
                        words = next - 1;
                    }
                }
            }

            var best = 0;
            var chosen = 0;
            for (var index = 0; index < 8; index++)
            {
                if ((ClassTables.TrainingClassBits[index] & ready) != 0 && Needed(character, lastClassLevel, lastLevel) > best)
                {
                    best = Needed(character, lastClassLevel, lastLevel);
                    chosen = index;
                }
            }
            if (best > 0)
            {
                ready |= ClassTables.TrainingClassBits[chosen];
                var next = Needed(character, lastClassLevel, lastLevel + 1);
                if (next > 0 && experience >= next && next > words)
                {
                    words = next - 1;
                }
            }
        }
        if (words > 0)
        {
            character.Progression = character.Progression.With(_w => { _w.Experience = (int)words; });
        }
        if ((held & mask) == 0)
        {
            return new TrainingPlan(TrainingOutcome.ClassNotTrained, character, 0);
        }
        if ((ready & mask) == 0)
        {
            return new TrainingPlan(TrainingOutcome.NotEnoughExperience, character, 0);
        }
        return new TrainingPlan(TrainingOutcome.Ready, character, (byte)(ready & mask));
    }

    /// <summary>The classes that will gain a level, as the screen lists them: class id and the level it will be.</summary>
    public static IReadOnlyList<(int ClassId, int Level)> Becoming(DeathKnightsCharacter character, byte allowed) =>
        [.. Enumerable.Range(0, 8)
            .Where(index => character.Progression.ClassLevels[index] > 0 && (ClassTables.TrainingClassBits[index] & allowed) > 0)
            .Select(index => (index, character.Progression.ClassLevels[index] + 1))];

    /// <summary>
    /// chargen.pas:1741-1816: each class in <paramref name="allowed"/> gains a level, the class values are worked out again and the hit points
    /// of the levels are added. An automatic training also teaches a mage the spells of its new level.
    /// </summary>
    /// <returns>True when the player is to choose a spell to learn (<see cref="ChoosesASpell"/>). The character is changed in place.</returns>
    public static bool LevelUp(DeathKnightsCharacter character, byte allowed, CombatRolls rolls, BaseItemTable? table, bool automatic)
    {
        var mageBefore = character.Progression.ClassLevels[CharacterCreation.Mage];
        var rangerBefore = character.Progression.ClassLevels[CharacterCreation.Ranger];
        var levels = character.Progression.ClassLevels.ToArray();
        byte classCount = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] > 0)
            {
                classCount++;
                if ((ClassTables.TrainingClassBits[index] & allowed) > 0)
                {
                    levels[index]++;
                }
            }
        }
        var result = character;
        result.Progression = result.Progression.With(_w => { _w.ClassLevels = levels; });
        ClassCalculator.RecalcClassStats(result, table);
        if (automatic && result.Spells is { } block)
        {
            var known = block.Known.ToArray();
            var white = result.Identity.RobeOrder == 1;
            int[] spells = (white, levels[CharacterCreation.Mage]) switch
            {
                (true, 3) => [29, 33, 34],
                (true, 5) => [46, 47, 51],
                (true, 7) => [81, 82, 85, 87],
                (false, 3) => [30, 31, 32, 34],
                (false, 5) => [45, 47, 48, 50],
                (false, 7) => [83, 85, 84, 87],
                _ => [],
            };
            foreach (var spell in spells)
            {
                known[spell - 1] = 1;
            }
            result.Spells = block.With(_w => { _w.Known = known; });
        }
        ClassCalculator.AdjustLevelHitPoints(result, allowed, classCount, true, rolls.Roll);
        result.Progression = result.Progression.With(_w => { _w.LevelUpReady = CharacterRules.CanLevelUp(result) ? (byte)1 : (byte)0; });
        return ChoosesASpell(mageBefore, rangerBefore, result);
    }

    /// <summary>chargen.pas:1766-1771: a mage's new level, or a ranger's above 8, lets the player choose a spell to learn.</summary>
    public static bool ChoosesASpell(sbyte mageBefore, sbyte rangerBefore, DeathKnightsCharacter after) =>
        after.Progression.ClassLevels[CharacterCreation.Mage] > mageBefore
        || (after.Progression.ClassLevels[CharacterCreation.Ranger] > 8
            && after.Progression.ClassLevels[CharacterCreation.Ranger] > rangerBefore);
}
