using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterDerivedStatCalculator
{
    private readonly ThiefSkillCalculator thiefSkills = new();
    private readonly ItemClassMaskCatalog? itemClassMasks;

    public CharacterDerivedStatCalculator(
        ItemClassMaskCatalog? itemClassMasks = null)
    {
        this.itemClassMasks = itemClassMasks;
    }

    private static readonly byte[,] Thac0Table =
    {
        { 40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46, 46, 46 },
        { 40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46, 46, 46 },
        { 39, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51 },
        { 40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51 },
        { 40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51 },
        { 39, 39, 39, 39, 39, 39, 41, 41, 41, 41, 41, 43, 43 },
        { 40, 40, 40, 40, 40, 41, 41, 41, 41, 44, 44, 44, 44 },
        { 40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51 },
    };

    private static readonly byte[] ClassMasks =
        [0x02, 0x20, 0x08, 0x40, 0x80, 0x01, 0x04, 0x10];

    private static readonly byte[,] ClericProgression0 =
    {
        { 1, 0, 0, 0, 0 },
        { 0, 1, 0, 0, 0 },
        { 0, 1, 0, 0, 0 },
        { 1, 1, 1, 0, 0 },
        { 0, 0, 1, 0, 0 },
        { 0, 0, 0, 1, 0 },
        { 0, 0, 1, 1, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
    };

    private static readonly byte[,] ClericProgression1 =
    {
        { 0, 1, 0, 0, 0 },
        { 1, 1, 1, 0, 0 },
        { 1, 0, 1, 0, 0 },
        { 0, 1, 0, 0, 0 },
        { 0, 0, 0, 1, 0 },
        { 0, 1, 1, 0, 0 },
        { 0, 0, 0, 1, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
    };

    private static readonly byte[][][] SpellProgressions =
    [
        ToRows(ClericProgression0),
        ToRows(ClericProgression1),
        EmptyProgression(),
        EmptyProgression(),
        Rows(
            (0,0,0,0,0),(0,0,0,0,0),(0,0,0,0,0),
            (1,0,0,0,0),(1,0,0,0,0),(0,1,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0),(0,0,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0)),
        Rows(
            (0,0,0,0,0),(0,0,0,0,0),(0,0,0,0,0),
            (1,0,0,0,0),(1,0,0,0,0),(0,1,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0),(0,0,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0)),
        EmptyProgression(),
        Rows(
            (1,0,0,0,0),(0,1,0,0,0),(1,1,0,0,0),
            (1,0,1,0,0),(0,0,1,0,0),(0,1,0,1,0),
            (0,0,1,1,0),(0,0,0,0,0),(0,0,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0)),
        Rows(
            (1,0,0,0,0),(0,1,0,0,0),(1,1,1,0,0),
            (1,1,0,0,0),(0,0,1,0,0),(0,0,0,1,0),
            (0,0,1,1,0),(0,0,0,0,0),(0,0,0,0,0),
            (0,0,0,0,0),(0,0,0,0,0)),
        EmptyProgression(),
    ];

    private static readonly byte[][][] SavingThrowTable =
    [
        Rows((10,13,14,16,15),(10,13,14,16,15),(10,13,14,16,15),(9,12,13,15,14),(9,12,13,15,14),(9,12,13,15,14),(7,10,11,13,12),(7,10,11,13,12),(7,10,11,13,12),(6,9,10,12,11),(6,9,10,12,11),(6,9,10,12,11)),
        Rows((10,13,14,16,15),(10,13,14,16,15),(10,13,14,16,15),(9,12,13,15,14),(9,12,13,15,14),(9,12,13,15,14),(7,10,11,13,12),(7,10,11,13,12),(7,10,11,13,12),(6,9,10,12,11),(6,9,10,12,11),(6,9,10,12,11)),
        Rows((14,15,16,17,17),(14,15,16,17,17),(13,14,15,16,16),(13,14,15,16,16),(11,12,13,13,14),(11,12,13,13,14),(10,11,12,12,13),(10,11,12,12,13),(8,9,10,9,11),(8,9,10,9,11),(7,8,9,8,10),(7,8,9,8,10)),
        Rows((12,13,14,15,15),(12,13,14,15,15),(11,12,13,14,14),(11,12,13,14,14),(9,9,11,11,12),(9,9,11,11,12),(8,9,10,10,11),(9,9,10,10,11),(6,7,8,7,9),(6,7,8,7,9),(5,6,7,6,8),(5,6,7,6,8)),
        Rows((14,15,16,17,17),(14,15,16,17,17),(13,14,15,16,16),(13,14,15,16,16),(11,12,13,13,14),(11,12,13,13,14),(10,11,12,12,13),(10,11,12,12,13),(8,9,10,9,11),(8,9,10,9,11),(7,8,9,8,10),(7,8,9,8,10)),
        Rows((14,13,11,15,12),(14,13,11,15,12),(14,13,11,15,12),(14,13,11,15,12),(14,13,11,15,12),(13,11,9,13,10),(13,11,9,13,10),(13,11,9,13,10),(13,11,9,13,10),(13,11,9,13,10),(11,9,7,11,8),(11,9,7,11,8)),
        Rows((13,12,14,16,15),(13,12,14,16,15),(13,12,14,16,15),(13,12,14,16,15),(12,11,12,15,13),(12,11,12,15,13),(12,11,12,15,13),(12,11,12,15,13),(11,10,10,14,11),(11,10,10,14,11),(11,10,10,14,11),(11,10,10,14,11)),
        Rows((14,15,16,17,17),(14,15,16,17,17),(13,14,15,16,16),(13,14,15,16,16),(11,12,13,13,14),(11,12,13,13,14),(10,11,12,12,13),(10,11,12,12,13),(8,9,10,9,11),(8,9,10,9,11),(7,8,9,8,10),(7,8,9,8,10)),
    ];

    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var progression = character.Progression;
        progression.BaseThac0 = 0;
        var classMask = 0;
        var highestLevel = progression.HighestLevel;

        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = progression.ClassLevels[classIndex];
            if (level > 12)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(character),
                    level,
                    "Current class level must be between 0 and 12.");
            }

            if (level < 0)
            {
                continue;
            }

            progression.BaseThac0 = Math.Max(
                progression.BaseThac0,
                Thac0Table[classIndex, level]);
            highestLevel = Math.Max(highestLevel, level);
            if (level == 0)
            {
                continue;
            }

            classMask += ClassMasks[classIndex];
            if (classIndex == 2 && level > 6 ||
                classIndex == 4 && level > 7 ||
                classIndex == 7 && level > 6)
            {
                character.Runtime.Attacks = 3;
            }
        }

        if (character.Identity.Deity == 3 ||
            character.Identity.Deity == 6 &&
            character.Identity.Race is Race.MountainDwarf or Race.HillDwarf)
        {
            progression.BaseThac0 = checked(
                (byte)(progression.BaseThac0 + 1));
        }

        progression.HighestLevel = highestLevel;
        character.Runtime.ClassMask = checked((byte)classMask);
        RecalculateSpellSlots(character);
        RecalculateSaves(character);

        if (progression.EarlierClassActive)
        {
            for (var classIndex = 0; classIndex < 8; classIndex++)
            {
                var level = progression.EarlierClassLevels[classIndex];
                if (level <= 0)
                {
                    continue;
                }

                if (level > 12)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(character),
                        level,
                        "Earlier class level must be between 0 and 12.");
                }

                if (classIndex is 2 or 7 && level > 6 ||
                    classIndex == 4 && level > 7)
                {
                    character.Runtime.Attacks = 3;
                }

                progression.BaseThac0 = Math.Max(
                    progression.BaseThac0,
                    Thac0Table[classIndex, level]);
                if (level < highestLevel)
                {
                    classMask += ClassMasks[classIndex];
                }
            }

            character.Runtime.ClassMask = checked((byte)classMask);
        }

        if (progression.EffectiveLevel((int)CharacterClass.Thief) > 0)
        {
            thiefSkills.Recalculate(character);
        }

        if (itemClassMasks is not null)
        {
            foreach (var item in character.Inventory.Where(
                item => item.Equipped && !item.Cursed))
            {
                var itemMask = itemClassMasks.Require(item.Type);
                if ((itemMask & character.Runtime.ClassMask) == 0)
                {
                    item.Equipped = false;
                }
            }
        }

        RecalculateLevelBucket(character);
    }

    public static void RecalculateLevelBucket(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var progression = character.Progression;
        var earlierKnight = progression.EarlierClassLevels[(int)CharacterClass.Knight];
        var earlierContribution = progression.EarlierClassActive
            ? earlierKnight
            : (sbyte)0;
        var combined = earlierContribution +
            progression.ClassLevels[(int)CharacterClass.Knight] -
            1;
        var bucket = checked((byte)((combined / 5) + 1));
        progression.LevelBucket = bucket;
    }

    private static void RecalculateSpellSlots(Character character)
    {
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                character.SpellSlots.Set(
                    spellClass,
                    spellLevel,
                    0);
            }
        }

        RecalculateClericSlots(character);
        AddSpellProgression(
            character,
            character.Progression.ClassLevels[7],
            6,
            character.Identity.KnightOrder switch
            {
                1 => (int?)null,
                2 => 4,
                _ => 5,
            });
        AddRangerSpellSlots(character);
        AddMageSpellSlots(character);

        if (character.Inventory.Any(item =>
                item.Equipped &&
                item.Variant is StandardItemData standard &&
                standard.Special == 0x81))
        {
            for (byte spellLevel = 1; spellLevel <= 3; spellLevel++)
            {
                character.SpellSlots.Set(
                    3,
                    spellLevel,
                    checked((byte)(
                        character.SpellSlots.Get(3, spellLevel) * 2)));
            }
        }
    }

    private static void RecalculateClericSlots(Character character)
    {
        var level = character.Progression.ClassLevels[0];
        if (level <= 0)
        {
            return;
        }

        var progressionIndex =
            character.Identity.Deity <= 4 ? 0 : 1;
        character.SpellSlots.Set(
            0,
            1,
            progressionIndex == 0 ? (byte)1 : (byte)2);
        AddProgressionSlots(
            character,
            0,
            level,
            2,
            SpellProgressions[progressionIndex]);

        var wisdom = character.Abilities[Ability.Wisdom].Current;
        AddWisdomSlot(character, wisdom, 13, 1);
        AddWisdomSlot(character, wisdom, 14, 1);
        AddWisdomSlot(character, wisdom, 15, 2);
        AddWisdomSlot(character, wisdom, 16, 2);
        AddWisdomSlot(character, wisdom, 17, 3);
        AddWisdomSlot(character, wisdom, 18, 4);
        AddClericKnownSpells(character);
    }

    private static void AddSpellProgression(
        Character character,
        int level,
        int firstLevel,
        int? progressionIndex)
    {
        if (level < firstLevel || progressionIndex is null)
        {
            return;
        }

        AddProgressionSlots(
            character,
            0,
            level,
            firstLevel,
            SpellProgressions[progressionIndex.Value]);
        AddClericKnownSpells(character);
    }

    private static void AddRangerSpellSlots(Character character)
    {
        var level = character.Progression.ClassLevels[4];
        if (level <= 7)
        {
            return;
        }

        var progression = SpellProgressions[6];
        for (var currentLevel = 8; currentLevel <= level; currentLevel++)
        {
            var row = progression[currentLevel - 2];
            for (byte spellLevel = 1; spellLevel <= 3; spellLevel++)
            {
                AddSlot(character, 1, spellLevel, row[spellLevel - 1]);
            }

            AddSlot(character, 3, 1, row[3]);
            AddSlot(character, 3, 2, row[4]);
        }

        foreach (var definition in Magic.KnownSpellDefinitions.All)
        {
            if (definition.CastClass == 1)
            {
                character.Spells.SetKnown(definition.Id, true);
            }
        }
    }

    private static void AddMageSpellSlots(Character character)
    {
        var level = character.Progression.ClassLevels[5];
        if (level <= 0)
        {
            return;
        }

        AddSlot(character, 3, 1, 1);
        AddProgressionSlots(
            character,
            3,
            level,
            2,
            SpellProgressions[
                character.Identity.RobeOrder == 1 ? 7 : 8]);
    }

    private static void AddClericKnownSpells(Character character)
    {
        byte[][] known =
        [
            [1,3,5,6,8],
            [22,23,24,25,26,27,28],
            [37,39,41,42,43],
            [67,70,58,69],
        ];
        for (var index = 0; index < known.Length; index++)
        {
            if (character.SpellSlots.Get(0, (byte)(index + 1)) == 0)
            {
                continue;
            }

            foreach (var spell in known[index])
            {
                character.Spells.SetKnown(new(spell), true);
            }
        }
    }

    private static void AddProgressionSlots(
        Character character,
        byte spellClass,
        int level,
        int firstLevel,
        byte[][] progression)
    {
        for (var currentLevel = firstLevel;
             currentLevel <= level;
             currentLevel++)
        {
            var row = progression[currentLevel - 2];
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                AddSlot(
                    character,
                    spellClass,
                    spellLevel,
                    row[spellLevel - 1]);
            }
        }
    }

    private static void AddSlot(
        Character character,
        byte spellClass,
        byte spellLevel,
        byte amount)
    {
        if (amount == 0)
        {
            return;
        }

        character.SpellSlots.Set(
            spellClass,
            spellLevel,
            checked((byte)(
                character.SpellSlots.Get(spellClass, spellLevel) +
                amount)));
    }

    private static void RecalculateSaves(Character character)
    {
        var hasBonusItem = character.Inventory.Any(item =>
            item.Equipped &&
            item.Variant is StandardItemData standard &&
            standard.Special > 0x80 &&
            (standard.Special & 0x7F) == 6);
        for (byte save = 0; save < 5; save++)
        {
            var value = 20;
            for (var classIndex = 0; classIndex < 8; classIndex++)
            {
                var level = character.Progression.ClassLevels[classIndex];
                if (level > 0)
                {
                    value = Math.Min(
                        value,
                        SavingThrowTable[classIndex][level - 1][save]);
                }
            }

            var earlierLevel = character.Progression.EarlierClassLevels[7];
            if (character.Progression.ClassLevels[7] > earlierLevel &&
                earlierLevel > 0)
            {
                value = Math.Min(
                    value,
                    SavingThrowTable[7][earlierLevel - 1][save]);
            }

            if (save == 0)
            {
                var constitution = character.Abilities[Ability.Constitution].Current;
                if (character.Identity.Race is
                        Race.MountainDwarf or
                        Race.Kender or
                        Race.HillDwarf ||
                    hasBonusItem)
                {
                    value += constitution switch
                    {
                        >= 4 and <= 6 => 1,
                        >= 7 and <= 10 => 2,
                        >= 11 and <= 13 => 3,
                        >= 14 and <= 17 => 4,
                        18 => 5,
                        _ => 0,
                    };
                }

                value += constitution switch
                {
                    19 or 20 => 1,
                    21 or 22 => 2,
                    23 or 24 => 3,
                    25 => 4,
                    _ => 0,
                };
            }

            character.SavingThrows.Set(save, checked((byte)value));
        }
    }

    private static void AddWisdomSlot(
        Character character,
        byte wisdom,
        byte threshold,
        byte spellLevel)
    {
        if (wisdom > threshold &&
            character.SpellSlots.Get(0, spellLevel) > 0)
        {
            character.SpellSlots.Set(
                0,
                spellLevel,
                checked((byte)(
                    character.SpellSlots.Get(0, spellLevel) + 1)));
        }
    }

    private static byte[][] Rows(
        params (byte, byte, byte, byte, byte)[] rows) =>
        rows.Select(row => new[]
        {
            row.Item1,
            row.Item2,
            row.Item3,
            row.Item4,
            row.Item5,
        }).ToArray();

    private static byte[][] ToRows(byte[,] values)
    {
        var rows = new byte[values.GetLength(0)][];
        for (var row = 0; row < rows.Length; row++)
        {
            rows[row] = new byte[5];
            for (var column = 0; column < 5; column++)
            {
                rows[row][column] = values[row, column];
            }
        }

        return rows;
    }

    private static byte[][] EmptyProgression() =>
        Enumerable.Range(0, 11)
            .Select(_ => new byte[5])
            .ToArray();
}
