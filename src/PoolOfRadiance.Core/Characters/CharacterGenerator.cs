using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>
/// The rules of creating a character (OVL16.PAS:363-916, CreateCharacter): <see cref="Start"/> applies the four picks
/// and <see cref="Roll"/> is one pass of the "Keep this character?" loop.
/// </summary>
public sealed class CharacterGenerator
{
    private const int AbilityRolls = 6;
    private const byte StartingToHit = 40;
    private const byte StartingArmorClass = 50;
    private const byte StartingMovement = 12;
    private const byte MinimumClericWisdom = 13;
    private static readonly int[] MagicUserStartingSpells = [0x0B, 0x12, 0x13, 0x15];

    private readonly DiceRoller dice;
    private readonly IRandom random;

    public CharacterGenerator(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        dice = new DiceRoller(random);
    }

    /// <summary>The classes the race may pick, in menu order.</summary>
    // DECIDED (user, 2026-12-27): Paladin for humans and Ranger for humans and half-elves, as in AD&D. The game's table
    // (RaceClassChoices, DS:3E17) offers neither to anyone.
    public static IReadOnlyList<ClassCombination> ClassChoices(Race race)
    {
        var choices = ClassTables.RaceClassChoices[(int)race].Select(choice => (ClassCombination)choice).ToList();
        ClassCombination[] added = race switch
        {
            Race.Human => [ClassCombination.Paladin, ClassCombination.Ranger],
            Race.HalfElf => [ClassCombination.Ranger],
            _ => []
        };
        foreach (var which in added)
        {
            // The list is in class number order.
            var place = choices.FindIndex(choice => choice > which);
            choices.Insert(place < 0 ? choices.Count : place, which);
        }
        return choices;
    }

    /// <summary>The alignments the classes may pick, in menu order.</summary>
    // DECIDED (user, 2026-12-27): a ranger is good, as in DKK; the game's unused row offers every alignment.
    public static IReadOnlyList<Alignment> AlignmentChoices(ClassCombination classes) => classes == ClassCombination.Ranger
        ? [Alignment.LawfulGood, Alignment.NeutralGood, Alignment.ChaoticGood]
        : [.. ClassTables.ClassAlignmentChoices[(int)classes].Select(choice => (Alignment)choice)];

    public static IReadOnlyList<CharacterClass> ClassesIn(ClassCombination classes) => classes switch
    {
        ClassCombination.ClericFighter => [CharacterClass.Cleric, CharacterClass.Fighter],
        ClassCombination.ClericFighterMagicUser => [CharacterClass.Cleric, CharacterClass.Fighter, CharacterClass.MagicUser],
        ClassCombination.ClericRanger => [CharacterClass.Cleric, CharacterClass.Ranger],
        ClassCombination.ClericMagicUser => [CharacterClass.Cleric, CharacterClass.MagicUser],
        ClassCombination.ClericThief => [CharacterClass.Cleric, CharacterClass.Thief],
        ClassCombination.FighterMagicUser => [CharacterClass.Fighter, CharacterClass.MagicUser],
        ClassCombination.FighterThief => [CharacterClass.Fighter, CharacterClass.Thief],
        ClassCombination.FighterMagicUserThief => [CharacterClass.Fighter, CharacterClass.MagicUser, CharacterClass.Thief],
        ClassCombination.MagicUserThief => [CharacterClass.MagicUser, CharacterClass.Thief],
        _ => [(CharacterClass)classes]
    };

    /// <summary>The character with its race, sex, classes, alignment and age, before the ability scores are rolled.</summary>
    public PoolCharacter Start(Race race, Sex sex, ClassCombination classes, Alignment alignment)
    {
        if (race is Race.Monster || !ClassChoices(race).Contains(classes))
        {
            throw new ArgumentException($"A {race} cannot be a {classes}.", nameof(classes));
        }
        if (!AlignmentChoices(classes).Contains(alignment))
        {
            throw new ArgumentException($"A {classes} cannot be {alignment}.", nameof(alignment));
        }
        var character = new PoolCharacter
        {
            RandomTag = (byte)random.Next(0, 255),
            Race = race,
            Sex = sex,
            Classes = classes,
            Alignment = alignment,
            BaseArmorClass = StartingArmorClass,
            ToHit = StartingToHit,
            CombatSize = 1,
            HighestLevel = 1,
            Head = 1,
            Body = 1,
            IconSize = (byte)(race is Race.Dwarf or Race.Gnome or Race.Halfling ? 1 : 2)
        };
        foreach (var effect in EffectsOf(race))
        {
            character.Effects.Add(new Effect((byte)effect, 0, 0xFF, 0));
        }
        foreach (var which in ClassesIn(classes))
        {
            character.ClassLevels[(int)which] = 1;
        }
        // DECIDED (user, 2026-12-27): as DKK's chargen.pas gives them, lasting effects: a paladin's protection from evil,
        // which also covers those beside (OVL24.PAS:92-135), and a ranger's damage bonus.
        if (classes == ClassCombination.Paladin)
        {
            character.Effects.Add(new Effect((byte)EffectKind.ProtectionFromEvilRadius, 0, 0xFF, 0));
        }
        else if (classes == ClassCombination.Ranger)
        {
            character.Effects.Add(new Effect((byte)EffectKind.RangerBonusDamage, 0, 0xFF, 0));
        }
        // The thief skills are worked out here, with every score still 0, and not again until the character joins the
        // party (ClassStatistics.Recalculate).
        if (character.Level(CharacterClass.Thief) > 0)
        {
            ClassStatistics.ComputeThiefSkills(character);
        }
        character.ToHit = 0;
        foreach (var which in ClassesIn(classes))
        {
            character.ToHit = Math.Max(character.ToHit, ClassTables.ToHit[(int)which][1]);
            character.ItemBits += ClassTables.ItemBits[(int)which];
        }
        ClassStatistics.ComputeSavingThrows(character);
        character.Age = StartingAge(race, classes);
        return character;
    }

    private static EffectKind[] EffectsOf(Race race) => race switch
    {
        Race.Halfling => [EffectKind.PoisonSaveBonus, EffectKind.WandAndSpellSaveBonus],
        Race.Dwarf =>
        [
            EffectKind.PoisonSaveBonus, EffectKind.WandAndSpellSaveBonus, EffectKind.DwarfThac0,
            EffectKind.DwarfArmorClassVsGiants
        ],
        Race.Gnome =>
        [
            EffectKind.WandAndSpellSaveBonus, EffectKind.BonusVersusKoboldGoblin, EffectKind.DwarfArmorClassVsGiants,
            EffectKind.PenaltyFromGnollBugbear
        ],
        Race.Elf => [EffectKind.ElfResistance],
        Race.HalfElf => [EffectKind.HalfElfResistance],
        _ => []
    };

    /// <summary>
    /// OVL16.PAS:672-704: a single class rolls its starting age; more than one class takes the highest age of one of
    /// them, the cleric's if there is one, else the magic-user's, else the fighter's.
    /// </summary>
    private int StartingAge(Race race, ClassCombination classes)
    {
        var ages = ClassTables.StartingAges[(int)race];
        if (classes <= ClassCombination.Monk)
        {
            var (start, count, sides) = ages[(int)classes];
            // The game has no half-elf ranger age; DKK gives a half-elf ranger the fighter's.
            if (count == 0)
            {
                (start, count, sides) = ages[(int)CharacterClass.Fighter];
            }
            return dice.Roll(count, sides) + start;
        }
        // SOURCE DEFECT: OVL16.PAS:678-703 has no case for Cleric/Ranger, whose age stays 0. No race offers it, so the
        // case cannot be reached.
        if (classes == ClassCombination.ClericRanger)
        {
            return 0;
        }
        var parts = ClassesIn(classes);
        var oldest = parts.Contains(CharacterClass.Cleric) ? CharacterClass.Cleric
            : parts.Contains(CharacterClass.MagicUser) ? CharacterClass.MagicUser
            : CharacterClass.Fighter;
        var entry = ages[(int)oldest];
        return entry.Base + entry.Sides * entry.Count;
    }

    /// <summary>
    /// OVL16.PAS:708-893: the ability scores (the best of six 3d6 each, then age, race and class limits), hit points,
    /// starting gold and first spells.
    /// </summary>
    public void Roll(PoolCharacter character)
    {
        character.ExceptionalStrength = 0;
        for (var index = 0; index <= (int)Ability.Charisma; index++)
        {
            byte best = 0;
            for (var roll = 0; roll < AbilityRolls; roll++)
            {
                // SOURCE DEFECT: OVL16.PAS:716-738 adjusts the roll by race (a dwarf +1 constitution -1 charisma, and so
                // on) but tests the race menu's loop variable, which is always Human by then, so no adjustment applies.
                best = Math.Max(best, dice.Roll(3, 6));
            }
            character.Abilities[index] = best;
            FinishScore(character, (Ability)index);
        }
        character.Attacks = 2;
        character.BaseDamageSides = 2;
        character.Movement = StartingMovement;
        FinishClasses(character);
    }

    /// <summary>OVL16.PAS:740-838: the age brackets, then the race's limits, then the classes' minimums.</summary>
    private void FinishScore(PoolCharacter character, Ability ability)
    {
        var race = (int)character.Race;
        var brackets = ClassTables.AgeBrackets[race];
        var score = AbilityAgeRules.Adjust(
            (int)ability, character.Abilities[(int)ability], character.Age,
            new AgeBrackets(brackets[0], brackets[1], brackets[2], brackets[3]));

        // Strength has a (male, female) pair of minimums and maximums; the others one pair each from column 6.
        var limits = ClassTables.RaceLimits[race];
        var sex = (int)character.Sex;
        var (minimum, maximum) = ability == Ability.Strength
            ? (limits[sex], limits[2 + sex])
            : (limits[4 + (2 * (int)ability)], limits[5 + (2 * (int)ability)]);
        score = Math.Min(Math.Max(score, minimum), maximum);
        score = Math.Max(score, ClassMinimum(character.Classes, ability));
        if (ability == Ability.Wisdom &&
            character.Classes is >= ClassCombination.ClericFighter and <= ClassCombination.ClericThief)
        {
            score = Math.Max(score, MinimumClericWisdom);
        }
        character.Abilities[(int)ability] = (byte)score;

        // DECIDED (user, 2026-12-27): a paladin or ranger gets the percentile too, as in DKK; the source tests the fighter
        // level only.
        if (ability == Ability.Strength && score == 18 && (character.Level(CharacterClass.Fighter) > 0 ||
            character.Level(CharacterClass.Paladin) > 0 || character.Level(CharacterClass.Ranger) > 0))
        {
            character.ExceptionalStrength = (byte)Math.Min(random.Next(1, 100), limits[4 + sex]);
        }
    }

    // DECIDED (user, 2026-12-27): DKK's paladin and ranger minimums; the game's unused rows differ (POOLVARS.PAS:2091).
    internal static byte ClassMinimum(ClassCombination classes, Ability ability) => classes switch
    {
        ClassCombination.Paladin => PaladinRangerRules.PaladinMinimums[(int)ability],
        ClassCombination.Ranger => PaladinRangerRules.RangerMinimums[(int)ability],
        _ => ClassTables.ClassMinimums[(int)classes][(int)ability]
    };

    /// <summary>OVL16.PAS:849-890.</summary>
    private void FinishClasses(PoolCharacter character)
    {
        byte goldDice = 0;
        var classes = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            if (character.ClassLevels[index] == 0)
            {
                continue;
            }
            var which = (CharacterClass)index;
            if (which is CharacterClass.Cleric or CharacterClass.MagicUser)
            {
                character.SpellSlots[which == CharacterClass.Cleric ? 0 : 1][0] = 1;
            }
            var gold = ClassTables.StartingGoldDice[index];
            goldDice = unchecked((byte)(goldDice + dice.Roll(gold[0], gold[1])));
            classes++;
            if (which == CharacterClass.Cleric)
            {
                ClassStatistics.AddWisdomBonusSpells(character);
                for (var spell = 1; spell <= PoolCharacter.SpellCount; spell++)
                {
                    if (ClassTables.Spells[spell] is (0, 1))
                    {
                        character.KnownSpells[spell] = true;
                    }
                }
            }
            else if (which == CharacterClass.MagicUser)
            {
                foreach (var spell in MagicUserStartingSpells)
                {
                    character.KnownSpells[spell] = true;
                }
            }
        }
        character.Coins[(int)CoinKind.Gold] = (ushort)(goldDice * 10 / classes);

        var (rolled, bonus) = HitPoints.Roll(character, byte.MaxValue, classes, dice);
        // A penalty larger than the roll leaves 1 hit point, as OVL16.PAS:879-884 does.
        character.MaximumHitPoints = (byte)Math.Max(1, rolled + bonus);
        character.CurrentHitPoints = character.MaximumHitPoints;
        character.RolledHitPoints = (byte)rolled;
    }
}
