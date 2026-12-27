using Krynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Characters;

public static class StartingAbilityRules
{
    private static readonly RaceLimit[] RaceLimits =
    [
        new((3, 3), (18, 16), (75, 0), 10, 18, 6, 18, 7, 19, 6, 18, 12, 18),
        new((7, 7), (18, 16), (75, 0), 8, 18, 3, 18, 7, 19, 7, 18, 8, 18),
        new((3, 3), (18, 17), (90, 0), 4, 18, 3, 18, 6, 18, 6, 18, 3, 18),
        new((8, 8), (18, 17), (99, 0), 3, 18, 3, 18, 3, 17, 12, 19, 3, 16),
        new((9, 9), (18, 17), (99, 0), 3, 18, 3, 18, 3, 17, 14, 19, 3, 12),
        new((6, 6), (16, 16), (0, 0), 6, 18, 3, 16, 8, 19, 10, 18, 6, 18),
        new((3, 3), (18, 18), (100, 50), 3, 18, 3, 18, 3, 18, 3, 18, 3, 18),
    ];

    private static readonly int[][] AgeLimits =
    [
        [250, 650, 1000, 1500, 2000],
        [250, 650, 1000, 1500, 2000],
        [40, 100, 175, 250, 325],
        [60, 175, 275, 400, 525],
        [50, 150, 250, 350, 450],
        [33, 68, 101, 144, 199],
        [20, 40, 60, 90, 120],
    ];

    private static readonly byte[,] ClassMinimums =
    {
        { 6, 6, 9, 0, 0, 0 },
        { 0, 0, 12, 0, 0, 15 },
        { 9, 0, 6, 6, 7, 0 },
        { 10, 7, 10, 8, 10, 0 },
        { 13, 13, 14, 0, 14, 0 },
        { 0, 9, 6, 6, 0, 0 },
        { 6, 6, 0, 9, 0, 0 },
        { 10, 7, 10, 8, 10, 0 },
        { 9, 0, 9, 0, 0, 0 },
        { 9, 9, 9, 0, 0, 0 },
        { 0, 13, 14, 0, 14, 0 },
        { 0, 9, 9, 0, 0, 0 },
        { 0, 0, 9, 9, 0, 0 },
        { 9, 9, 0, 0, 0, 0 },
        { 9, 0, 0, 9, 0, 0 },
        { 9, 9, 0, 9, 0, 0 },
        { 0, 9, 0, 9, 0, 0 },
    };

    public static void Roll(
        Character character,
        CharacterClass characterClass,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        character.Progression.ExceptionalStrength = 0;
        for (var ability = 0; ability < 6; ability++)
        {
            var best = 0;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var roll = 1;
                for (var die = 0; die < 3; die++)
                {
                    roll += random.Next(1, 6);
                }

                best = Math.Max(best, roll);
            }

            var value = Adjust(
                character,
                characterClass,
                (Ability)ability,
                best,
                random);
            character.Abilities[(Ability)ability] = new(value, value);
        }
    }

    public static byte Minimum(
        Character character,
        CharacterClass characterClass,
        Ability ability)
    {
        ArgumentNullException.ThrowIfNull(character);
        var race = RaceLimits[(int)character.Identity.Race];
        var gender = character.Identity.Gender;
        ValidateGender(gender);
        var raceMinimum = ability switch
        {
            Ability.Strength => Select(race.StrengthMinimum, gender),
            Ability.Intelligence => race.IntelligenceMinimum,
            Ability.Wisdom => race.WisdomMinimum,
            Ability.Dexterity => race.DexterityMinimum,
            Ability.Constitution => race.ConstitutionMinimum,
            Ability.Charisma => race.CharismaMinimum,
            _ => throw new ArgumentOutOfRangeException(nameof(ability)),
        };
        var minimum = (byte)Math.Max(
            raceMinimum,
            ClassMinimums[(int)characterClass, (int)ability]);
        if (ability == Ability.Wisdom &&
            minimum < 13 &&
            characterClass is
                CharacterClass.ClericFighter or
                CharacterClass.ClericFighterMage or
                CharacterClass.ClericRanger or
                CharacterClass.ClericMage or
                CharacterClass.ClericThief)
        {
            minimum = 13;
        }

        return minimum;
    }

    public static byte Maximum(
        Character character,
        Ability ability)
    {
        ArgumentNullException.ThrowIfNull(character);
        var race = RaceLimits[(int)character.Identity.Race];
        var gender = character.Identity.Gender;
        ValidateGender(gender);
        return ability switch
        {
            Ability.Strength => Select(race.StrengthMaximum, gender),
            Ability.Intelligence => race.IntelligenceMaximum,
            Ability.Wisdom => race.WisdomMaximum,
            Ability.Dexterity => race.DexterityMaximum,
            Ability.Constitution => race.ConstitutionMaximum,
            Ability.Charisma => race.CharismaMaximum,
            _ => throw new ArgumentOutOfRangeException(nameof(ability)),
        };
    }

    public static byte ExceptionalStrengthMaximum(
        Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var gender = character.Identity.Gender;
        ValidateGender(gender);
        return Select(
            RaceLimits[(int)character.Identity.Race]
                .ExceptionalStrengthMaximum,
            gender);
    }

    // SOURCE DEFECT: Pascal checks its race-menu loop variable while applying
    // racial roll modifiers, so no racial modifier is applied here.

    private static byte Adjust(
        Character character,
        CharacterClass characterClass,
        Ability ability,
        int value,
        IRandom random)
    {
        var raceIndex = (int)character.Identity.Race;
        var age = character.Identity.Age;
        var limits = AgeLimits[raceIndex];
        var race = RaceLimits[raceIndex];
        var gender = character.Identity.Gender;
        if (gender is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character.Identity.Gender));
        }

        value = ability switch
        {
            Ability.Strength => ApplyStrengthAge(
                value,
                age,
                limits),
            Ability.Intelligence =>
                value + (limits[1] < age ? 1 : 0) +
                (limits[3] < age ? 1 : 0),
            Ability.Wisdom =>
                value - (limits[0] >= age ? 1 : 0) +
                (limits[1] < age ? 1 : 0) +
                (limits[2] < age ? 1 : 0) +
                (limits[3] < age ? 1 : 0),
            Ability.Dexterity =>
                value -
                (limits[2] < age ? 2 : 0) -
                (limits[3] < age ? 1 : 0),
            Ability.Constitution =>
                value -
                (limits[1] < age ? 1 : 0) -
                (limits[2] < age ? 1 : 0) -
                (limits[3] < age ? 1 : 0),
            _ => value,
        };

        var bounded = ability switch
        {
            Ability.Strength => Clamp(
                value,
                Select(race.StrengthMinimum, gender),
                Select(race.StrengthMaximum, gender)),
            Ability.Intelligence => Clamp(
                value, race.IntelligenceMinimum, race.IntelligenceMaximum),
            Ability.Wisdom => Clamp(
                value, race.WisdomMinimum, race.WisdomMaximum),
            Ability.Dexterity => Clamp(
                value, race.DexterityMinimum, race.DexterityMaximum),
            Ability.Constitution => Clamp(
                value, race.ConstitutionMinimum, race.ConstitutionMaximum),
            Ability.Charisma => Clamp(
                value, race.CharismaMinimum, race.CharismaMaximum),
            _ => throw new InvalidOperationException(),
        };
        bounded = Math.Max(
            bounded,
            ClassMinimums[(int)characterClass, (int)ability]);
        if (ability == Ability.Wisdom &&
            bounded < 13 &&
            characterClass is
                CharacterClass.ClericFighter or
                CharacterClass.ClericFighterMage or
                CharacterClass.ClericRanger or
                CharacterClass.ClericMage or
                CharacterClass.ClericThief)
        {
            bounded = 13;
        }

        if (ability != Ability.Strength ||
            bounded != 18 ||
            character.Progression.ClassLevels[2] <= 0 &&
            character.Progression.ClassLevels[4] <= 0 &&
            character.Progression.ClassLevels[7] <= 0)
        {
            return bounded;
        }

        character.Progression.ExceptionalStrength = (byte)Math.Min(
            Select(
                race.ExceptionalStrengthMaximum,
                gender),
            random.Next(1, 100));
        return bounded;
    }

    private static int ApplyStrengthAge(
        int value,
        int age,
        IReadOnlyList<int> limits)
    {
        if (value <= 0)
        {
            return value;
        }

        if (limits[0] < age)
        {
            value++;
        }

        if (limits[1] < age)
        {
            value--;
        }

        if (limits[2] < age)
        {
            value -= 2;
        }

        if (limits[3] < age)
        {
            value--;
        }

        return value;
    }

    private static byte Clamp(
        int value,
        int minimum,
        int maximum) =>
        (byte)Math.Clamp(value, minimum, maximum);

    private static byte Select(
        (byte Male, byte Female) values,
        sbyte gender) =>
        gender == 0 ? values.Male : values.Female;

    private static void ValidateGender(sbyte gender)
    {
        if (gender is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(gender));
        }
    }

    private readonly record struct RaceLimit(
        (byte Male, byte Female) StrengthMinimum,
        (byte Male, byte Female) StrengthMaximum,
        (byte Male, byte Female) ExceptionalStrengthMaximum,
        byte IntelligenceMinimum,
        byte IntelligenceMaximum,
        byte WisdomMinimum,
        byte WisdomMaximum,
        byte DexterityMinimum,
        byte DexterityMaximum,
        byte ConstitutionMinimum,
        byte ConstitutionMaximum,
        byte CharismaMinimum,
        byte CharismaMaximum);
}
