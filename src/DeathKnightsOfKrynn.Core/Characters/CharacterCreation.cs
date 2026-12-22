using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>The age rolls and limits of one race (gdconsts.pas:startingAges, raceStatLimits).</summary>
public sealed record AgeRoll(ushort Base, byte Dice, byte Sides);

/// <summary>
/// chargen.pas:CreateCharacterMenu (259-): the rules of making a character, a step at a time as the menus take them: the blank record,
/// race, class, deity, alignment, age, then the rolled abilities, hit points, starting spells and the training that takes the new
/// character to the levels its experience buys. Each step works on a copy and returns it.
/// </summary>
// SOURCE DEFECT: chargen.pas:437 and 473-496 test the race menu's loop counter (raceIndex), which that loop leaves at 6 (human), instead of
// the race chosen, so no race adjusts the rolled abilities (the dwarf, elf, half-elf and kender adjustments never apply). Kept as it is.
// SOURCE DEFECT: chargen.pas:476 "RollDice(3, 6) + 1" makes each roll 4 to 19, and the best of six is kept; kept as it is.
public static class CharacterCreation
{
    public const int Cleric = 0;
    public const int Fighter = 2;
    public const int Paladin = 3;
    public const int Ranger = 4;
    public const int Mage = 5;
    public const int Thief = 6;
    public const int Knight = 7;

    /// <summary>The experience a new character starts with, by the number of classes (chargen.pas:333-415).</summary>
    public const int SingleClassExperience = 210003;

    // c_effect.pas
    private const byte HalfElfResistance = 18, DwarfThac0 = 26, ProtectionFromEvilRadius = 45, DwarfArmorClassVsGiants = 47,
        ImmuneFear = 92, ConstitutionSaveBonus = 94, ElfResistance = 95, RangerBonusDamage = 105;

    // c_spell.pas
    private const int CharmPersonMage = 10, DetectMagicMage = 11, Enlarge = 12, MagicMissile = 15, ProtectionFromEvilMage = 16,
        ReadMagic = 18, Shield = 19, ProtectionFromEvilRadiusGift = 101, SilenceRadiusGift = 102, DetectMagicGift = 103,
        RemoveCurseGift = 104, BlessGift = 105, CharmPersonGift = 106, BurningHandsGift = 107;

    public static readonly string[] RaceNames =
        ["Silvanesti Elf", "Qualinesti Elf", "Half-elf", "Mountain Dwarf", "Hill Dwarf", "Kender", "Human", "Monster"];

    public static readonly string[] ClassNames =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief", "Knight", "Cleric/Fighter", "Cleric/Fighter/Mage",
        "Cleric/Ranger", "Cleric/Mage", "Cleric/Thief", "Fighter/Mage", "Fighter/Thief", "Fighter/Mage/Thief", "Mage/Thief", "0 Level",
    ];

    public static readonly string[] GenderNames = ["Male", "Female"];

    public static readonly string[] DeityNames = ["None", "Paladine", "Majere", "Kiri-Jolith", "Mishakal", "Sirrion", "Reorx", "Shinare"];

    public static readonly string[] AlignmentNames =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good", "True Neutral", "Neutral Evil", "Chaotic Good", "Chaotic Neutral",
        "Chaotic Evil",
    ];

    /// <summary>gdconsts.pas:raceClasses: by race, the class ids it may take, in menu order.</summary>
    public static readonly byte[][] RaceClasses =
    [
        [0, 2, 5, 4, 3, 8, 9, 10, 11, 13],
        [0, 2, 5, 6, 4, 8, 10, 9, 11, 13, 14, 15, 16],
        [0, 2, 5, 6, 4, 7, 8, 10, 9, 11, 13, 14, 15, 16],
        [0, 2, 6, 3, 8, 12, 14],
        [0, 2, 6, 4, 8, 10, 12, 14],
        [0, 2, 6, 4, 8, 10, 12, 14],
        [0, 2, 5, 6, 4, 7, 3],
    ];

    /// <summary>gdconsts.pas:alignmentChoices.</summary>
    public static readonly byte[] AlignmentChoices = [0, 1, 3, 4, 6, 7];

    /// <summary>gdconsts.pas:iconColorSlots (1..6).</summary>
    public static readonly byte[] IconColorSlots = [1, 2, 3, 4, 6, 7];

    /// <summary>gdconsts.pas:classAlignments: by class id, a bit per alignment choice.</summary>
    public static readonly byte[] ClassAlignments = [0x3F, 0x3F, 0x3F, 0x01, 0x15, 0x3F, 0x2E, 0x01, 0x3F, 0x3F, 0x15, 0x3F, 0x2E, 0x3F, 0x2E, 0x2E, 0x2E];

    /// <summary>gdconsts.pas:classStatMinimums: by class id, then strength, intelligence, wisdom, dexterity, constitution, charisma.</summary>
    public static readonly byte[][] ClassStatMinimums =
    [
        [6, 6, 9, 0, 6, 6], [6, 6, 12, 0, 6, 15], [9, 0, 6, 6, 7, 6], [12, 9, 13, 6, 9, 17], [13, 13, 14, 6, 14, 6], [3, 9, 6, 6, 6, 6],
        [6, 6, 0, 9, 6, 6], [10, 7, 10, 8, 10, 6], [9, 6, 9, 6, 7, 6], [9, 9, 9, 6, 7, 6], [13, 13, 14, 6, 14, 6], [6, 9, 9, 6, 6, 6],
        [6, 6, 9, 9, 6, 6], [9, 9, 6, 6, 6, 6], [9, 6, 6, 9, 6, 6], [9, 9, 6, 9, 6, 6], [6, 9, 6, 9, 6, 6],
    ];

    /// <summary>gdconsts.pas:startingAges: by race, then class 0..7.</summary>
    public static readonly AgeRoll[][] StartingAges =
    [
        Ages(250, 10, 10, 0, 0, 0, 150, 5, 6, 150, 5, 6, 150, 5, 6, 250, 10, 10, 150, 5, 4, 130, 5, 6),
        Ages(250, 10, 10, 0, 0, 0, 150, 5, 6, 150, 5, 6, 150, 5, 6, 250, 10, 10, 150, 5, 4, 130, 5, 6),
        Ages(40, 3, 6, 0, 0, 0, 22, 3, 4, 22, 3, 4, 22, 3, 4, 40, 3, 6, 22, 3, 8, 22, 3, 4),
        Ages(60, 3, 10, 0, 0, 0, 60, 3, 6, 60, 3, 6, 60, 3, 6, 60, 3, 10, 22, 3, 4, 22, 3, 6),
        Ages(60, 3, 10, 0, 0, 0, 60, 3, 6, 60, 3, 6, 60, 3, 6, 60, 3, 10, 22, 3, 4, 22, 3, 6),
        Ages(33, 3, 6, 0, 0, 0, 22, 3, 4, 22, 3, 4, 22, 3, 6, 33, 3, 6, 20, 2, 4, 22, 1, 4),
        Ages(18, 1, 4, 18, 1, 4, 15, 1, 4, 17, 1, 4, 20, 1, 4, 24, 2, 4, 18, 1, 4, 20, 1, 4),
    ];

    /// <summary>gdconsts.pas:ageThresholds: by race, the ages the ability adjustments start at.</summary>
    public static readonly ushort[][] AgeThresholds =
    [
        [250, 650, 1000, 1500, 2000], [250, 650, 1000, 1500, 2000], [40, 100, 175, 250, 325], [60, 175, 275, 400, 525],
        [50, 150, 250, 350, 450], [33, 68, 101, 144, 199], [20, 40, 60, 90, 120],
    ];

    // gdconsts.pas:raceStatLimits: strength minimum and maximum by gender, the exceptional maximum by gender, then the minimum and
    // maximum of intelligence, wisdom, dexterity, constitution and charisma.
    private sealed record Limits(byte[] StrengthMinimum, byte[] StrengthMaximum, byte[] ExceptionalMaximum, byte[][] Range);

    private static readonly Limits[] RaceLimits =
    [
        new([3, 3], [18, 16], [75, 0], [[10, 18], [6, 18], [7, 19], [6, 18], [12, 18]]),
        new([7, 7], [18, 16], [75, 0], [[8, 18], [6, 18], [7, 19], [7, 18], [8, 18]]),
        new([3, 3], [18, 17], [90, 0], [[4, 18], [3, 18], [6, 18], [6, 18], [3, 18]]),
        new([8, 8], [18, 17], [99, 0], [[3, 18], [3, 18], [3, 17], [12, 19], [3, 16]]),
        new([9, 9], [18, 17], [99, 0], [[3, 18], [3, 18], [3, 17], [14, 19], [3, 12]]),
        new([6, 6], [16, 16], [0, 0], [[6, 18], [3, 16], [8, 19], [10, 18], [6, 18]]),
        new([3, 3], [18, 18], [100, 50], [[3, 18], [3, 18], [3, 18], [3, 18], [3, 18]]),
    ];

    /// <summary>gdconsts.pas:raceStatLimits: the lowest and highest strength of a race and gender.</summary>
    public static (byte Minimum, byte Maximum) StrengthRange(Race race, int gender) =>
        (RaceLimits[(int)race].StrengthMinimum[gender], RaceLimits[(int)race].StrengthMaximum[gender]);

    /// <summary>gdconsts.pas:raceStatLimits.exceptionalMaximum of a race and gender.</summary>
    public static byte ExceptionalMaximum(Race race, int gender) => RaceLimits[(int)race].ExceptionalMaximum[gender];

    /// <summary>gdconsts.pas:raceStatLimits.range: the lowest and highest of an ability from intelligence (1) to charisma (5).</summary>
    public static (byte Minimum, byte Maximum) AbilityRange(Race race, int stat) =>
        (RaceLimits[(int)race].Range[stat - 1][0], RaceLimits[(int)race].Range[stat - 1][1]);

    private static AgeRoll[] Ages(params int[] values)
    {
        var rolls = new AgeRoll[values.Length / 3];
        for (var i = 0; i < rolls.Length; i++)
        {
            rolls[i] = new AgeRoll((ushort)values[i * 3], (byte)values[i * 3 + 1], (byte)values[i * 3 + 2]);
        }
        return rolls;
    }

    /// <summary>The blank record (chargen.pas:259-297 FillChar and the fields it sets).</summary>
    public static DeathKnightsCharacter Blank(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var colors = IconColorSlots.Select(slot => (byte)(slot + (slot + 8) * 16)).ToArray();
        return new DeathKnightsCharacter(
            new Identity(string.Empty, Race.Human, CharacterClass.Cleric, 0, 0, 0, 0, 0, 0, 0, 0, (byte)random.Next(0, 255), 0, 0),
            CreatureStatus.Okay,
            true,
            Enumerable.Range(0, 6).Select(_ => new AbilityScore(0, 0)).ToArray(),
            0,
            0,
            new HitPoints(0, 0, 0, 0, 0),
            new Progression(new sbyte[8], new sbyte[8], 0, 0, 0, 0, 0),
            new Money(0, 0, 0),
            0,
            null,
            new CombatStats(
                40, 0, 50, 50, 50, 0, 0, 0, 0,
                [new AttackProfile(0, 0, 0, 0), new AttackProfile(0, 0, 0, 0)],
                [new AttackProfile(0, 0, 0, 0), new AttackProfile(0, 0, 0, 0)],
                new byte[5], 0, new byte[8], 0, 0, 0, false, 0, 0, 0),
            new Appearance(1, 0, 0, 0, 10, colors),
            0,
            0,
            [],
            []);
    }

    private static DeathKnightsCharacter AddEffect(DeathKnightsCharacter character, byte id) =>
        character with { Effects = [.. character.Effects, new Effect(id, 0, 255, 0)] };

    /// <summary>chargen.pas:299-326: the race, its icon size and the effects it brings.</summary>
    public static DeathKnightsCharacter WithRace(DeathKnightsCharacter character, Race race)
    {
        var result = character with { Identity = character.Identity with { Race = race } };
        byte size;
        switch (race)
        {
            case Race.Kender:
                size = 1;
                result = AddEffect(AddEffect(result, ImmuneFear), ConstitutionSaveBonus);
                break;
            case Race.MountainDwarf or Race.HillDwarf:
                size = 1;
                result = AddEffect(AddEffect(AddEffect(result, ConstitutionSaveBonus), DwarfThac0), DwarfArmorClassVsGiants);
                break;
            case Race.SilvanestiElf or Race.QualinestiElf:
                size = 2;
                result = AddEffect(result, ElfResistance);
                break;
            case Race.HalfElf:
                size = 2;
                result = AddEffect(result, HalfElfResistance);
                break;
            default:
                size = 2;
                break;
        }
        return result with { Appearance = result.Appearance with { IconSize = size } };
    }

    /// <summary>chargen.pas:355-: the class ids the race may take, in the order of the menu.</summary>
    public static IReadOnlyList<byte> ClassesOf(Race race) => RaceClasses[(int)race];

    /// <summary>chargen.pas:333-: the class, its levels, experience, spell book, effects and starting values.</summary>
    public static DeathKnightsCharacter WithClass(DeathKnightsCharacter character, byte classId)
    {
        var id = (CharacterClass)classId;
        var levels = new sbyte[8];
        var experience = SingleClassExperience;
        var knightOrder = character.Identity.KnightOrder;
        var effects = new List<byte>();
        switch (id)
        {
            case CharacterClass.Cleric: levels[Cleric] = 1; break;
            case CharacterClass.Thief: levels[Thief] = 1; break;
            case CharacterClass.Fighter: levels[Fighter] = 1; break;
            case CharacterClass.Mage: levels[Mage] = 1; break;
            case CharacterClass.Ranger:
                levels[Ranger] = 2;
                effects.Add(RangerBonusDamage);
                break;
            case CharacterClass.Knight:
                levels[Knight] = 1;
                knightOrder = 1;
                break;
            case CharacterClass.Paladin:
                levels[Paladin] = 1;
                effects.Add(ProtectionFromEvilRadius);
                break;
            case CharacterClass.ClericFighter: levels[Cleric] = levels[Fighter] = 1; experience = 105002; break;
            case CharacterClass.ClericFighterMage: levels[Cleric] = levels[Fighter] = levels[Mage] = 1; experience = 70001; break;
            case CharacterClass.ClericRanger:
                levels[Cleric] = levels[Ranger] = 1;
                effects.Add(RangerBonusDamage);
                experience = 105002;
                break;
            case CharacterClass.ClericMage: levels[Cleric] = levels[Mage] = 1; experience = 105002; break;
            case CharacterClass.ClericThief: levels[Cleric] = levels[Thief] = 1; experience = 105002; break;
            case CharacterClass.FighterMage: levels[Fighter] = levels[Mage] = 1; experience = 105002; break;
            case CharacterClass.FighterThief: levels[Fighter] = levels[Thief] = 1; experience = 105002; break;
            case CharacterClass.FighterMageThief: levels[Fighter] = levels[Mage] = levels[Thief] = 1; experience = 70001; break;
            case CharacterClass.MageThief: levels[Mage] = levels[Thief] = 1; experience = 105002; break;
            default: experience = SingleClassExperience; break;
        }

        // chargen.pas:341-346: a fighter, thief or fighter/thief has no spell book; the rest start with an empty one.
        SpellBlock? spells = id is CharacterClass.Fighter or CharacterClass.Thief or CharacterClass.FighterThief
            ? null
            : new SpellBlock([], new byte[SpellBlock.SpellCount], Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[8]).ToArray());

        var result = character with
        {
            Identity = character.Identity with { CharacterClass = id, KnightOrder = knightOrder },
            Progression = character.Progression with { ClassLevels = levels, Experience = experience },
            Spells = spells,
        };
        foreach (var effect in effects)
        {
            result = AddEffect(result, effect);
        }

        // chargen.pas:415-433: thief skills, then the best THAC0 and the class mask of the classes held, then the saves.
        if (levels[Thief] > 0)
        {
            result = result with { Combat = result.Combat with { ThiefSkills = ClassCalculator.RecalcThiefSkills(result) } };
        }
        byte thac0 = 0;
        byte mask = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] > 0)
            {
                thac0 = Math.Max(thac0, ClassTables.Thac0[index][levels[index]]);
                mask += ClassTables.ClassMaskBits[index];
            }
        }
        result = result with { Combat = result.Combat with { BaseThac0 = thac0, ClassMask = mask } };
        return result with { Combat = result.Combat with { SavingThrows = ClassCalculator.RecalcSaves(result) } };
    }

    /// <summary>True when the class has cleric levels, so a deity is asked for.</summary>
    public static bool NeedsDeity(DeathKnightsCharacter character) => character.Progression.ClassLevels[Cleric] > 0;

    private static bool IsDwarf(Race race) => race is Race.MountainDwarf or Race.HillDwarf;

    /// <summary>chargen.pas:437-452: the deities offered: a dwarf has only Reorx (6), the others the seven.</summary>
    public static IReadOnlyList<byte> DeitiesOf(DeathKnightsCharacter character) =>
        IsDwarf(character.Identity.Race) ? [6] : [1, 2, 3, 4, 5, 6, 7];

    /// <summary>chargen.pas:453-503: the deity (none for a character with no cleric levels), its gift spell and what it adds to THAC0.</summary>
    /// <returns>The character and the alignments the deity allows (a bit per alignment choice).</returns>
    public static (DeathKnightsCharacter Character, byte DeityAlignments) WithDeity(DeathKnightsCharacter character, byte deity)
    {
        if (!NeedsDeity(character))
        {
            return (character with { Identity = character.Identity with { Deity = 0 } }, 0xFF);
        }

        var chosen = IsDwarf(character.Identity.Race) ? (byte)6 : deity;
        var known = character.Spells!.Known.ToArray();
        byte alignments;
        var thac0 = character.Combat.BaseThac0;
        switch (chosen)
        {
            case 1: alignments = 0x15; known[ProtectionFromEvilRadiusGift - 1] = 1; break;
            case 2: alignments = 0x15; known[SilenceRadiusGift - 1] = 1; break;
            case 3: alignments = 0x15; known[DetectMagicGift - 1] = 1; thac0++; break;
            case 4:
                alignments = 0x15;
                known[RemoveCurseGift - 1] = 1;
                known[BlessGift - 1] = 1;
                known[CharmPersonGift - 1] = 1;
                break;
            case 5: alignments = 0x2E; known[BurningHandsGift - 1] = 1; break;
            case 6:
                alignments = 0x2E;
                if (IsDwarf(character.Identity.Race))
                {
                    thac0++;
                }
                break;
            default: alignments = 0x2E; known[CharmPersonGift - 1] = 1; break;
        }
        return (character with
        {
            Identity = character.Identity with { Deity = (sbyte)chosen },
            Spells = character.Spells with { Known = known },
            Combat = character.Combat with { BaseThac0 = thac0 },
        }, alignments);
    }

    /// <summary>chargen.pas:504-525: the alignments the class and the deity both allow, in the menu's order.</summary>
    public static IReadOnlyList<byte> AlignmentsOf(DeathKnightsCharacter character, byte deityAlignments)
    {
        var allowed = new List<byte>();
        for (var index = 0; index < 6; index++)
        {
            if ((((ClassAlignments[(byte)character.Identity.CharacterClass] & deityAlignments) >> index) & 1) != 0)
            {
                allowed.Add(AlignmentChoices[index]);
            }
        }
        return allowed;
    }

    /// <summary>chargen.pas:538-549: the alignment, and a mage's robe order (white for 0, 3, 6; red for 1, 4, 7).</summary>
    public static DeathKnightsCharacter WithAlignment(DeathKnightsCharacter character, byte alignment)
    {
        var identity = character.Identity with { Alignment = (sbyte)alignment };
        if (character.Progression.ClassLevels[Mage] > 0)
        {
            if (alignment is 0 or 3 or 6)
            {
                identity = identity with { RobeOrder = 1 };
            }
            else if (alignment is 1 or 4 or 7)
            {
                identity = identity with { RobeOrder = 2 };
            }
        }
        return character with { Identity = identity };
    }

    /// <summary>chargen.pas:550-575: a single class rolls its age; a multi-class character takes the top of the roll of its main class.</summary>
    public static DeathKnightsCharacter WithAge(DeathKnightsCharacter character, IRandom random)
    {
        var race = (int)character.Identity.Race;
        var classId = (byte)character.Identity.CharacterClass;
        var rolls = new CombatRolls(random);
        int age;
        if (classId <= Knight)
        {
            var row = StartingAges[race][classId];
            age = row.Base + rolls.Roll(row.Dice, row.Sides);
        }
        else
        {
            var source = (CharacterClass)classId switch
            {
                CharacterClass.ClericFighter or CharacterClass.ClericFighterMage or CharacterClass.ClericMage or CharacterClass.ClericRanger => Cleric,
                CharacterClass.FighterMage or CharacterClass.FighterMageThief or CharacterClass.MageThief or CharacterClass.ClericThief => Mage,
                _ => Fighter,
            };
            var row = StartingAges[race][source];
            age = row.Base + row.Sides * row.Dice;
        }
        return character with { Identity = character.Identity with { Age = (ushort)age } };
    }

    private static int Clamp(int value, int low, int high) => value < low ? low : value > high ? high : value;

    /// <summary>
    /// chargen.pas:577-762: the body of the reroll loop: the levels back to 1, the six abilities (the best of six rolls, adjusted for age and
    /// bounded by race and class), hit points, the spells every starting class knows, 500 steel, then training until no class is ready.
    /// </summary>
    /// <param name="table">The item table the class values are worked out against (null puts no item away).</param>
    public static DeathKnightsCharacter RollAbilities(DeathKnightsCharacter character, IRandom random, BaseItemTable? table)
    {
        ArgumentNullException.ThrowIfNull(random);
        var rolls = new CombatRolls(random);
        var levels = character.Progression.ClassLevels.Select(level => level > 0 ? (sbyte)1 : level).ToArray();
        var race = (int)character.Identity.Race;
        var gender = character.Identity.Gender;
        var classId = (byte)character.Identity.CharacterClass;
        var age = character.Identity.Age;
        var limits = RaceLimits[race];
        var thresholds = AgeThresholds[race];
        var abilities = new AbilityScore[6];
        byte exceptional = 0;
        for (var stat = 0; stat < 6; stat++)
        {
            var best = 0;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                // SOURCE DEFECT: no race adjusts the roll (see the class comment).
                var roll = (byte)(rolls.Roll(3, 6) + 1);
                best = Math.Max(best, roll);
            }
            var value = best;
            var minimum = ClassStatMinimums[classId][stat];
            switch (stat)
            {
                case 0:
                    value += value > 0 && thresholds[0] < age ? 1 : 0;
                    value -= value > 0 && thresholds[1] < age ? 1 : 0;
                    value -= value > 0 && thresholds[2] < age ? 2 : 0;
                    value -= value > 0 && thresholds[3] < age ? 1 : 0;
                    value = Math.Max(value, limits.StrengthMinimum[gender]);
                    value = Math.Min(value, limits.StrengthMaximum[gender]);
                    value = Math.Max(value, minimum);
                    if (value == 18 && (levels[Fighter] > 0 || levels[Ranger] > 0 || levels[Paladin] > 0 || levels[Knight] > 0))
                    {
                        exceptional = (byte)Math.Min(random.Next(1, 100), limits.ExceptionalMaximum[gender]);
                    }
                    break;
                case 1:
                    value += thresholds[1] < age ? 1 : 0;
                    value += thresholds[3] < age ? 1 : 0;
                    value = Math.Max(Clamp(value, limits.Range[0][0], limits.Range[0][1]), minimum);
                    break;
                case 2:
                    value -= thresholds[0] >= age ? 1 : 0;
                    value += thresholds[1] < age ? 1 : 0;
                    value += thresholds[2] < age ? 1 : 0;
                    value += thresholds[3] < age ? 1 : 0;
                    value = Math.Max(Clamp(value, limits.Range[1][0], limits.Range[1][1]), minimum);
                    if (value < 13 && classId is >= 8 and <= 12)
                    {
                        value = 13;
                    }
                    break;
                case 3:
                    value -= thresholds[2] < age ? 2 : 0;
                    value -= thresholds[3] < age ? 1 : 0;
                    value = Math.Max(Clamp(value, limits.Range[2][0], limits.Range[2][1]), minimum);
                    break;
                case 4:
                    value -= thresholds[1] < age ? 1 : 0;
                    value -= thresholds[2] < age ? 1 : 0;
                    value -= thresholds[3] < age ? 1 : 0;
                    value = Math.Max(Clamp(value, limits.Range[3][0], limits.Range[3][1]), minimum);
                    break;
                default:
                    value = Math.Max(Clamp(value, limits.Range[4][0], limits.Range[4][1]), minimum);
                    break;
            }
            abilities[stat] = new AbilityScore((byte)value, (byte)value);
        }

        var result = character with
        {
            Abilities = abilities,
            ExceptionalStrength = exceptional,
            BaseExceptionalStrength = exceptional,
            Progression = character.Progression with { ClassLevels = levels },
            Combat = character.Combat with
            {
                AttackRate = 2,
                Unarmed = [new AttackProfile(0, 1, 2, 0), character.Combat.Unarmed[1]],
                UsesStrength = true,
                BaseMovement = 12,
            },
            Money = new Money(500, 0, 0),
            HitPoints = new HitPoints(0, 0, 0, 0, 0),
        };

        // chargen.pas:629-668: each class held adds what the first level knows.
        byte classCount = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] <= 0)
            {
                continue;
            }
            classCount++;
            if (index == Cleric)
            {
                // Unimplemented: chargen.pas:621-623 and 634-636 set the first cleric slot (1, or 2 for a deity above Mishakal) and call
                // RecalcClericSlots before the training; the training works every slot out again from the levels, so only the spells known
                // are set here.
                var known = result.Spells!.Known.ToArray();
                foreach (var spell in ClassTables.SpellsByLevel[0][0].TakeWhile(spell => spell != 0))
                {
                    known[spell - 1] = 1;
                }
                result = result with { Spells = result.Spells with { Known = known } };
            }
            else if (index == Mage)
            {
                var known = result.Spells!.Known.ToArray();
                foreach (var spell in new[] { CharmPersonMage, DetectMagicMage, Enlarge, MagicMissile, ProtectionFromEvilMage, ReadMagic, Shield })
                {
                    known[spell - 1] = 1;
                }
                result = result with { Spells = result.Spells with { Known = known } };
            }
        }

        result = ClassCalculator.AdjustLevelHitPoints(result, 255, classCount, true, rolls.Roll);
        return AutoTrain(result, random, table);
    }

    /// <summary>chargen.pas:TrainingMenu repeated with autoTraining on (645-760 and the loop at 668-676): every class that has the experience for its next level gains it, until none has.</summary>
    public static DeathKnightsCharacter AutoTrain(DeathKnightsCharacter character, IRandom random, BaseItemTable? table)
    {
        var rolls = new CombatRolls(random);
        while (true)
        {
            var (next, done) = TrainOnce(character, rolls, table);
            character = next;
            if (done)
            {
                return character;
            }
        }
    }

    // chargen.pas:1646-1816 with GDVars.autoTraining set, testTrainMode 0, the train mask $FF and a conscious character.
    private static (DeathKnightsCharacter Character, bool Done) TrainOnce(DeathKnightsCharacter character, CombatRolls rolls, BaseItemTable? table)
    {
        var levels = character.Progression.ClassLevels.ToArray();
        var race = (int)character.Identity.Race;
        byte ready = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] <= 0)
            {
                continue;
            }
            var capped = ClassTables.RacialLevelCaps[race][index] <= levels[index];
            var row = ClassTables.ClassProgression[ClassCalculator.ClassSuborderIndex(character, (byte)index)];
            // The progression's experience starts at level 2, so the next level's is at the level minus 1.
            var needed = levels[index] >= 18 ? 0 : row.Experience[levels[index] - 1];
            if (!capped && needed <= character.Progression.Experience && needed > 0)
            {
                ready += ClassTables.TrainingClassBits[index];
            }
        }
        if (ready == 0)
        {
            return (character, true);
        }

        byte classCount = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] > 0)
            {
                classCount++;
                if ((ClassTables.TrainingClassBits[index] & ready) > 0)
                {
                    levels[index]++;
                }
            }
        }
        var result = character with { Progression = character.Progression with { ClassLevels = levels } };
        result = ClassCalculator.RecalcClassStats(result, table);
        if (result.Spells is { } block)
        {
            var known = block.Known.ToArray();
            var white = result.Identity.RobeOrder == 1;
            int[] spells = (white, levels[Mage]) switch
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
            result = result with { Spells = block with { Known = known } };
        }
        result = ClassCalculator.AdjustLevelHitPoints(result, ready, classCount, true, rolls.Roll);
        return (result with { Progression = result.Progression with { LevelUpReady = CharacterRules.CanLevelUp(result) ? (byte)1 : (byte)0 } }, false);
    }
}
