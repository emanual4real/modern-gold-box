using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterDerivedStatCalculatorTests
{
    public static IEnumerable<object[]> SaveRows()
    {
        byte[][][] table =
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
        for (var classIndex = 0; classIndex < table.Length; classIndex++)
        {
            for (var level = 1; level <= 12; level++)
            {
                yield return
                [
                    classIndex,
                    level,
                    table[classIndex][level - 1],
                ];
            }
        }
    }

    [Theory]
    [MemberData(nameof(SaveRows))]
    public void MatchesPascalSavingThrowTable(
        int classIndex,
        int level,
        byte[] expected)
    {
        var character = CreateCharacter(
            (CharacterClass)classIndex,
            checked((sbyte)level));

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(
            expected,
            Enumerable.Range(0, 5)
                .Select(index => character.SavingThrows.Get(index))
                .ToArray());
    }

    [Fact]
    public void UsesBestCurrentThac0AndThreeAttacksForFighterSeven()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 7);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(46, character.Progression.BaseThac0);
        Assert.Equal(7, character.Progression.HighestLevel);
        Assert.Equal<byte?>(3, character.Runtime.Attacks);
        Assert.Equal(0x08, character.Runtime.ClassMask);
    }

    [Fact]
    public void IncludesZeroLevelThac0TableEntries()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 0);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(40, character.Progression.BaseThac0);
    }

    [Fact]
    public void AppliesDeityThac0BonusAndActiveEarlierKnightClass()
    {
        var character = CreateCharacter(
            CharacterClass.Mage,
            level: 2);
        character.Identity.Deity = 3;
        character.Progression.DualClassThreshold = 1;
        character.Progression.SetEarlierClassLevel(7, 7);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(46, character.Progression.BaseThac0);
        Assert.Equal<byte?>(3, character.Runtime.Attacks);
        Assert.Equal(0x01, character.Runtime.ClassMask);
    }

    [Fact]
    public void BuildsClericSlotsAndWisdomBonusesFromSourceProgression()
    {
        var character = CreateCharacter(
            CharacterClass.Cleric,
            level: 5);
        character.Identity.Deity = 6;
        character.Abilities[Ability.Wisdom] = new(18, 18);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(6, character.SpellSlots.Get(0, 1));
        Assert.Equal(5, character.SpellSlots.Get(0, 2));
        Assert.Equal(3, character.SpellSlots.Get(0, 3));
        Assert.Equal(0, character.SpellSlots.Get(0, 4));
        Assert.Equal(0, character.SpellSlots.Get(0, 5));
    }

    [Fact]
    public void BuildsKnightClericSlotsFromOrderProgression()
    {
        var character = CreateCharacter(
            CharacterClass.Knight,
            level: 8);
        var ordered = new Character(
            new(
                character.Identity.Id,
                character.Identity.Name,
                Race.Human,
                CharacterClass.Knight,
                0,
                0)
            {
                KnightOrder = 2,
            },
            character.Abilities,
            character.Spells);
        ordered.Progression.SetClassLevel(7, 8);

        new CharacterDerivedStatCalculator().Recalculate(ordered);

        // gdconsts.pas:1055-1056: progression 4 adds a first-level slot at
        // levels 6 and 7 and a second-level slot at level 8.
        Assert.Equal(2, ordered.SpellSlots.Get(0, 1));
        Assert.Equal(1, ordered.SpellSlots.Get(0, 2));
        Assert.True(ordered.Spells.Known[0]);
        Assert.True(ordered.Spells.Known[21]);
    }

    [Fact]
    public void BuildsMageSlotsAndDoublesFirstThreeFromSpecialItem()
    {
        var character = new Character(
            new(
                new(1),
                "Mage",
                Race.Human,
                CharacterClass.Mage,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        character.Progression.SetClassLevel(5, 8);
        character.AddItem(new(
            new(1),
            "Mage item",
            new(1),
            new StandardItemData(0, 0, 0x81))
        {
            Equipped = true,
        });

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(8, character.SpellSlots.Get(3, 1));
        Assert.Equal(6, character.SpellSlots.Get(3, 2));
        Assert.Equal(6, character.SpellSlots.Get(3, 3));
        Assert.Equal(2, character.SpellSlots.Get(3, 4));
        Assert.Equal(0, character.SpellSlots.Get(3, 5));
    }

    // classcal.pas:241-254 with gdconsts.pas:1043-1044 (progression 0):
    // Wisdom above 12/13 adds first-level, above 14/15 second-level, above 16
    // third-level and above 17 fourth-level slots, only where slots exist.
    [Theory]
    [InlineData(3, 12, 2, 1, 0, 0)]
    [InlineData(3, 13, 3, 1, 0, 0)]
    [InlineData(3, 14, 4, 1, 0, 0)]
    [InlineData(3, 15, 4, 2, 0, 0)]
    [InlineData(3, 16, 4, 3, 0, 0)]
    [InlineData(3, 18, 4, 3, 0, 0)]
    [InlineData(5, 16, 5, 5, 1, 0)]
    [InlineData(5, 17, 5, 5, 2, 0)]
    [InlineData(7, 17, 5, 5, 3, 1)]
    [InlineData(7, 18, 5, 5, 3, 2)]
    public void AppliesClericWisdomBonusesAtSourceThresholds(
        sbyte level,
        byte wisdom,
        byte first,
        byte second,
        byte third,
        byte fourth)
    {
        var character = CreateCharacter(CharacterClass.Cleric, level);
        character.Abilities[Ability.Wisdom] = new(wisdom, wisdom);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(first, character.SpellSlots.Get(0, 1));
        Assert.Equal(second, character.SpellSlots.Get(0, 2));
        Assert.Equal(third, character.SpellSlots.Get(0, 3));
        Assert.Equal(fourth, character.SpellSlots.Get(0, 4));
        Assert.Equal(0, character.SpellSlots.Get(0, 5));
    }

    // classcal.pas:108-117: the cleric knows knownSpellTable[1] spells only
    // for spell levels it has slots in (gdconsts.pas:1104-1105).
    [Fact]
    public void ClericKnowsSourceSpellListForEachLevelWithSlots()
    {
        var character = CreateCharacter(CharacterClass.Cleric, level: 3);
        character.Abilities[Ability.Wisdom] = new(10, 10);

        new CharacterDerivedStatCalculator().Recalculate(character);

        foreach (var spell in new[] { 1, 3, 5, 6, 8, 22, 23, 24, 25, 26, 27, 28 })
        {
            Assert.True(character.Spells.Known[spell - 1], $"spell {spell}");
        }

        foreach (var spell in new[] { 2, 4, 7, 37, 39, 41, 42, 43, 58, 67, 69, 70 })
        {
            Assert.False(character.Spells.Known[spell - 1], $"spell {spell}");
        }
    }

    // classcal.pas:119-137: order 1, or level 5 and below, adds nothing.
    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 5)]
    [InlineData(3, 5)]
    public void KnightWithoutClericProgressionGainsNoSlotsOrSpells(
        byte order,
        sbyte level)
    {
        var character = CreateCharacter(
            CharacterClass.Knight,
            level,
            knightOrder: order);

        new CharacterDerivedStatCalculator().Recalculate(character);

        for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
        {
            Assert.Equal(0, character.SpellSlots.Get(0, spellLevel));
        }

        Assert.DoesNotContain(true, character.Spells.Known);
    }

    // classcal.pas:122-125 with gdconsts.pas:1058-1059: an order other than
    // 1 or 2 uses progression 5 from level 6.
    [Theory]
    [InlineData(6, 1, 0)]
    [InlineData(7, 2, 0)]
    [InlineData(12, 2, 1)]
    public void KnightOfOtherOrdersUsesProgressionFive(
        sbyte level,
        byte first,
        byte second)
    {
        var character = CreateCharacter(
            CharacterClass.Knight,
            level,
            knightOrder: 3);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(first, character.SpellSlots.Get(0, 1));
        Assert.Equal(second, character.SpellSlots.Get(0, 2));
        Assert.True(character.Spells.Known[0]);
        Assert.Equal(second > 0, character.Spells.Known[21]);
    }

    // classcal.pas:126-135: the knight's check sees cleric slots already
    // built by the cleric branch (class 0 runs first), so a cleric/knight
    // knows the cleric spells of every level either class supplied.
    [Fact]
    public void KnightKnownSpellCheckIncludesClericSlots()
    {
        var character = CreateCharacter(
            CharacterClass.Cleric,
            level: 9,
            knightOrder: 2);
        character.Progression.SetClassLevel((int)CharacterClass.Knight, 6);
        character.Abilities[Ability.Wisdom] = new(10, 10);

        new CharacterDerivedStatCalculator().Recalculate(character);

        // Cleric 9 (progression 0): 3, 3, 3, 2, 0; knight 6 adds 1 to level 1.
        Assert.Equal(4, character.SpellSlots.Get(0, 1));
        Assert.Equal(3, character.SpellSlots.Get(0, 2));
        Assert.Equal(3, character.SpellSlots.Get(0, 3));
        Assert.Equal(2, character.SpellSlots.Get(0, 4));
        Assert.True(character.Spells.Known[66]);
    }

    // classcal.pas:138-151: progression 6 is all zero (gdconsts.pas:1060-1062),
    // so a ranger above 7 gains no slots but knows every druid spell 1-100.
    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    public void RangerAboveSevenKnowsEveryDruidSpell(sbyte level, bool knows)
    {
        var character = CreateCharacter(CharacterClass.Ranger, level);

        new CharacterDerivedStatCalculator().Recalculate(character);

        foreach (var definition in ChampionsOfKrynn.Core.Magic.KnownSpellDefinitions.All)
        {
            var expected = knows &&
                definition.Id.ChampionsNumber <= 100 &&
                definition.CastClass == 1;
            Assert.Equal(expected, character.Spells.Known[definition.Id.ChampionsNumber - 1]);
        }

        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                Assert.Equal(0, character.SpellSlots.Get(spellClass, spellLevel));
            }
        }
    }

    // classcal.pas:96: every slot is cleared, including ones no class sets.
    [Fact]
    public void ClearsStaleSlotsBeforeRebuilding()
    {
        var character = CreateCharacter(CharacterClass.Fighter, level: 3);
        character.SpellSlots.Set(1, 2, 9);
        character.SpellSlots.Set(3, 5, 4);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(0, character.SpellSlots.Get(1, 2));
        Assert.Equal(0, character.SpellSlots.Get(3, 5));
    }

    // classcal.pas:162-168: each equipped $81 item doubles slots 1-3 again.
    [Fact]
    public void EachEquippedSpecialItemDoublesMageSlotsAgain()
    {
        var character = CreateCharacter(
            CharacterClass.Mage,
            level: 8,
            robeOrder: 1);
        AddSpecialItem(character, new StandardItemData(0, 0, 0x81), equipped: true);
        AddSpecialItem(character, new StandardItemData(0, 0, 0x81), equipped: true);
        AddSpecialItem(character, new StandardItemData(0, 0, 0x81), equipped: false);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(16, character.SpellSlots.Get(3, 1));
        Assert.Equal(12, character.SpellSlots.Get(3, 2));
        Assert.Equal(12, character.SpellSlots.Get(3, 3));
        Assert.Equal(2, character.SpellSlots.Get(3, 4));
    }

    // classcal.pas:166: the Byte Inc wraps. Mage 12, robe order 1, has
    // 4, 3, 3 slots; six doublings give 256 (wraps to 0), 192, 192.
    [Fact]
    public void SpecialItemDoublingWrapsAsByte()
    {
        var character = CreateCharacter(
            CharacterClass.Mage,
            level: 12,
            robeOrder: 1);
        for (var index = 0; index < 6; index++)
        {
            AddSpecialItem(character, new StandardItemData(0, 0, 0x81), equipped: true);
        }

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(0, character.SpellSlots.Get(3, 1));
        Assert.Equal(192, character.SpellSlots.Get(3, 2));
        Assert.Equal(192, character.SpellSlots.Get(3, 3));
    }

    // classcal.pas:164 reads item^.special for every item; a scroll overlays
    // that byte with its third spell (types.pas:34-39), and a generated
    // item's third byte is the same field.
    [Fact]
    public void SpecialByteIsReadFromEveryItemVariant()
    {
        var character = CreateCharacter(CharacterClass.Mage, level: 1);
        AddSpecialItem(
            character,
            new ScrollData(
                new(new(0), false),
                new(new(0), false),
                new(new(SpellKind.BlessCleric), true)),
            equipped: true);
        AddSpecialItem(
            character,
            new RandomItemData(
                new(new(SpellKind.None), false),
                new(new(SpellKind.None), false),
                new(SpellId.FromChampions(1), true)),
            equipped: true);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(4, character.SpellSlots.Get(3, 1));
    }

    private static void AddSpecialItem(
        Character character,
        ItemVariant variant,
        bool equipped)
    {
        var id = (ushort)(character.Inventory.Count + 1);
        character.AddItem(new(new(id), "Special", new(1), variant)
        {
            Equipped = equipped,
        });
    }

    [Fact]
    public void SelectsBestClassSaveAndAppliesConstitutionBonuses()
    {
        var character = CreateCharacter(
            CharacterClass.Mage,
            level: 6);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Fighter,
            6);
        character.Identity.Deity = 0;
        character.Abilities[Ability.Constitution] = new(19, 19);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(12, character.SavingThrows.Get(0));
        Assert.Equal(11, character.SavingThrows.Get(1));
        Assert.Equal(9, character.SavingThrows.Get(2));
        Assert.Equal(13, character.SavingThrows.Get(3));
        Assert.Equal(10, character.SavingThrows.Get(4));
    }

    [Fact]
    public void AppliesDwarfAndEquippedSpecialSaveBonus()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 1,
            Race.HillDwarf);
        character.Abilities[Ability.Constitution] = new(18, 18);
        character.AddItem(new(
            new(1),
            "Save item",
            new(1),
            new StandardItemData(
                0,
                0,
                0x86))
        {
            Equipped = true,
        });

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(19, character.SavingThrows.Get(0));
    }

    [Fact]
    public void RecalculatesThiefSkillsWhenEarlierThiefBecomesActive()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 5);
        character.Progression.DualClassThreshold = 4;
        character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Thief,
            4);
        character.Abilities[Ability.Dexterity] = new(14, 14);

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(45, character.Runtime.ThiefSkills[0]);
    }

    [Fact]
    public void SourceHighestLevelOnlyRises()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 2);
        character.Progression.HighestLevel = 10;

        new CharacterDerivedStatCalculator().Recalculate(character);

        Assert.Equal(10, character.Progression.HighestLevel);
    }

    [Fact]
    public void RecalculatesKnightLevelBucketAcrossCurrentAndEarlierLevels()
    {
        // effhndlr.pas:2028-2031 combines active earlier Knight level
        // with current Knight level, subtracts one, divides by five, and adds one.
        for (var current = 0; current <= 12; current++)
        {
            for (var earlier = 0; earlier <= 12; earlier++)
            {
                foreach (var active in new[] { false, true })
                {
                    var character = CreateCharacter(
                        CharacterClass.Knight,
                        checked((sbyte)current));
                    character.Progression.SetEarlierClassLevel(
                        (int)CharacterClass.Knight,
                        checked((sbyte)earlier));
                    character.Progression.DualClassThreshold =
                        active ? (sbyte)(-1) : (sbyte)127;

                    CharacterDerivedStatCalculator.RecalculateLevelBucket(character);

                    var earlierContribution = active ? earlier : 0;
                    var combined = earlierContribution + current - 1;
                    var expected = checked((byte)((combined / 5) + 1));
                    Assert.Equal(expected, character.Progression.LevelBucket);
                }
            }
        }
    }

    [Fact]
    public void UnequipsUncursedItemWhoseClassMaskDoesNotMatch()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 1);
        var disallowed = CreateEquippedItem(2);
        var allowed = CreateEquippedItem(3);
        var cursed = CreateEquippedItem(4, cursed: true);
        character.AddItem(disallowed);
        character.AddItem(allowed);
        character.AddItem(cursed);
        var catalog = new ItemClassMaskCatalog(
        [
            new(disallowed.Type, 0x01),
            new(allowed.Type, 0x08),
            new(cursed.Type, 0x01),
        ]);

        new CharacterDerivedStatCalculator(catalog)
            .Recalculate(character);

        Assert.False(disallowed.Equipped);
        Assert.True(allowed.Equipped);
        Assert.True(cursed.Equipped);
    }

    [Fact]
    public void EquippedItemRequiresKnownBaseMask()
    {
        var character = CreateCharacter(
            CharacterClass.Fighter,
            level: 1);
        var item = CreateEquippedItem(2);
        character.AddItem(item);

        var error = Assert.Throws<InvalidOperationException>(
            () => new CharacterDerivedStatCalculator(
                new ItemClassMaskCatalog([])).Recalculate(character));

        Assert.Contains(item.Type.Value.ToString(), error.Message);
    }

    private static Character CreateCharacter(
        CharacterClass characterClass,
        sbyte level,
        Race race = Race.Human,
        byte knightOrder = 0,
        byte robeOrder = 0)
    {
        var character = new Character(
            new(
                new(1),
                "Derived",
                race,
                characterClass,
                0,
                0)
            {
                KnightOrder = knightOrder,
                RobeOrder = robeOrder,
            },
            new(),
            new());
        character.Progression.SetClassLevel(
            characterClass switch
            {
                CharacterClass.Cleric => 0,
                CharacterClass.Fighter => 2,
                CharacterClass.Mage => 5,
                CharacterClass.Knight => 7,
                _ => (int)characterClass,
            },
            level);
        character.Abilities[Ability.Dexterity] = new(14, 14);
        return character;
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

    private static Item CreateEquippedItem(
        byte type,
        bool cursed = false) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
            Cursed = cursed,
        };
}
