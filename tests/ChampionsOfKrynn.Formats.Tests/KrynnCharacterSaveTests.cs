using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using System.Text;
using System.Text.Json.Nodes;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// The JSON character save. The original record is the oracle: a character
/// that goes through JSON must encode to the same record, item and effect
/// bytes as the character that went in (CharacterRecordMapper, the
/// mapping of the 409-byte TCharRecord).
/// </summary>
public sealed class KrynnCharacterSaveTests
{
    private readonly KrynnCharacterSaveMapper mapper = new();
    private readonly KrynnCharacterFileCodec codec = new();

    private Character RoundTrip(Character character) =>
        mapper.ToDomain(
            codec.Read(codec.Write(mapper.ToSave(character))),
            character.Identity.Id,
            index => new(index + 1));

    [Fact]
    public void ARoundTripEncodesToTheSameOriginalRecords()
    {
        var original = CreateRichCharacter();

        var loaded = RoundTrip(original);

        var expected = new CharacterSaveMapper().ToRecords(original);
        var actual = new CharacterSaveMapper().ToRecords(loaded);
        Assert.Equal(
            new CharacterRecordCodec().Write(expected.Character),
            new CharacterRecordCodec().Write(actual.Character));
        Assert.Equal(
            new ItemCollectionCodec().Write(expected.Items),
            new ItemCollectionCodec().Write(actual.Items));
        Assert.Equal(
            new EffectCollectionCodec().Write(expected.Effects),
            new EffectCollectionCodec().Write(actual.Effects));
    }

    [Fact]
    public void SavesSpellsAndEffectsByName()
    {
        var text = Encoding.UTF8.GetString(
            codec.Write(mapper.ToSave(CreateRichCharacter())));

        // CoK spell 2 is Curse and CoK effect 2 is Curse, but they are
        // different entries of the shared lists (unified-ids.md).
        Assert.Contains("\"spell\": \"Curse\"", text);
        Assert.Contains("\"id\": \"SlowPoisonHit\"", text);
        Assert.DoesNotContain("\"spell\": 2", text);
    }

    [Fact]
    public void ReadsAVersionOneFileWithNumbers()
    {
        var original = CreateRichCharacter();
        var current = JsonNode.Parse(codec.Write(mapper.ToSave(original)))!.AsObject();
        var version1 = JsonNode.Parse(current.ToJsonString())!.AsObject();
        version1["version"] = 1;
        var spells = version1["spells"]!.AsObject();
        foreach (var memorized in spells["memorized"]!.AsArray())
        {
            var spell = KrynnMagicNames.Spell(memorized!["spell"]!.GetValue<string>()).Kind;
            memorized["spell"] = ChampionsNumber(new SpellId(spell));
        }

        var known = spells["known"]!.AsArray();
        for (var index = 0; index < known.Count; index++)
        {
            var spell = KrynnMagicNames.Spell(known[index]!.GetValue<string>()).Kind;
            known[index] = ChampionsNumber(new SpellId(spell));
        }

        foreach (var effect in version1["effects"]!.AsArray())
        {
            var kind = (EffectKind)Enum.Parse(typeof(EffectKind), effect!["id"]!.GetValue<string>());
            effect["id"] = new EffectId(kind).ChampionsNumber;
        }

        foreach (var item in version1["items"]!.AsArray())
        {
            if (item!["variant"]!["scroll"] is JsonArray scroll)
            {
                foreach (var entry in scroll)
                {
                    var spell = KrynnMagicNames.Spell(entry!["spell"]!.GetValue<string>()).Kind;
                    entry!["spell"] = ChampionsNumber(new SpellId(spell));
                }
            }
        }

        var upgraded = codec.Read(Encoding.UTF8.GetBytes(version1.ToJsonString()));

        Assert.Equal(
            codec.Write(mapper.ToSave(original)),
            codec.Write(upgraded));
    }

    [Fact]
    public void RejectsAnUnknownSpellOrEffectName()
    {
        var save = mapper.ToSave(CreateRichCharacter());
        var badSpell = save with
        {
            Spells = save.Spells with { Memorized = [new(1, "NoSuchSpell", false)] },
        };
        var badEffect = save with
        {
            Effects = [new("7", 1, 1, 0)],
        };

        Assert.Throws<InvalidDataException>(() => codec.Write(badSpell));
        Assert.Throws<InvalidDataException>(() => codec.Write(badEffect));
    }

    private static int ChampionsNumber(SpellId spell) => spell.ChampionsNumber;

    [Fact]
    public void KeepsEveryNamedValue()
    {
        var original = CreateRichCharacter();

        var loaded = RoundTrip(original);

        Assert.Equal("Rich Hero", loaded.Identity.Name);
        Assert.Equal(Race.Kender, loaded.Identity.Race);
        Assert.Equal(CharacterClass.ClericFighter, loaded.Identity.CharacterClass);
        Assert.Equal(CreatureStatus.Unconscious, loaded.Status);
        Assert.False(loaded.InPlay);
        Assert.Equal(23, loaded.CurrentHitPoints);
        Assert.Equal(41, loaded.MaximumHitPoints);
        Assert.Equal(new AbilityScore(12, 10), loaded.Abilities[Ability.Wisdom]);
        Assert.Equal(-4, loaded.Spells.SpellPreparation);
        Assert.Equal(new MemorizedSpell(new(SpellKind.BurningHands), true), loaded.Spells.Memorized[3]);
        Assert.Null(loaded.Spells.Memorized[4]);
        Assert.True(loaded.Spells.Known[106]);
        Assert.Equal(5, loaded.SpellSlots.Get(2, 3));
        Assert.Equal(original.Money, loaded.Money);
        Assert.Equal(-7, loaded.Progression.BaseArmorClass);
        Assert.Equal(123_456, loaded.Progression.Experience);
        Assert.Equal(original.Progression.ClassLevels, loaded.Progression.ClassLevels);
        Assert.Equal(original.Appearance.IconColors, loaded.Appearance.IconColors);
        Assert.Equal(original.SavingThrows.Values, loaded.SavingThrows.Values);
        Assert.Equal(original.Runtime.ThiefSkills, loaded.Runtime.ThiefSkills);
        Assert.Equal(original.Runtime.CurrentModifiers, loaded.Runtime.CurrentModifiers);
        Assert.Equal(original.Effects, loaded.Effects);
        Assert.Equal(2, loaded.Inventory.Count);
        Assert.Equal(new ItemId(1), loaded.Inventory[0].Id);
        Assert.Equal("Blade of Test", loaded.Inventory[0].Name);
        Assert.Equal(original.Inventory[0].Variant, loaded.Inventory[0].Variant);
        Assert.Equal(original.Inventory[1].Variant, loaded.Inventory[1].Variant);
        Assert.Equal(original.Inventory[1].FirstNameId, loaded.Inventory[1].FirstNameId);
    }

    [Fact]
    public void KeepsTheTwoSaveBonusesApartThatTheRecordMerged()
    {
        // The record held both at byte 380 and kept the saving-throw
        // bonus; the named fields keep each.
        var original = CreateRichCharacter();
        original.Runtime.SaveBonus = 3;
        original.SavingThrows.Bonus = -2;

        var loaded = RoundTrip(original);

        Assert.Equal(3, loaded.Runtime.SaveBonus);
        Assert.Equal(-2, loaded.SavingThrows.Bonus);
    }

    [Fact]
    public void UnsetValuesLoadAsTheRecordLoadedThem()
    {
        var original = CreateRichCharacter();
        original.Runtime.Attacks = null;
        original.Runtime.AdjustedThac0 = null;
        original.Runtime.FrontArmorClass = null;
        original.Runtime.RearArmorClass = null;
        original.Runtime.CurrentMovement = null;

        var loaded = RoundTrip(original);

        Assert.Equal((byte)0, loaded.Runtime.Attacks);
        Assert.Equal((byte)0, loaded.Runtime.AdjustedThac0);
        Assert.Equal(60, loaded.Runtime.FrontArmorClass);
        Assert.Equal(60, loaded.Runtime.RearArmorClass);
        Assert.Equal((byte)0, loaded.Runtime.CurrentMovement);
    }

    [Fact]
    public void FileStartsWithTheHeaderAndUsesNamedFields()
    {
        var data = codec.Write(mapper.ToSave(CreateRichCharacter()));

        var root = JsonNode.Parse(data)!.AsObject();
        Assert.Equal(
            ["format", "version", "game"],
            root.Select(pair => pair.Key).Take(3).ToArray());
        Assert.Equal("modern-gold-box.character", (string?)root["format"]);
        Assert.Equal("champions-of-krynn", (string?)root["game"]);
        Assert.Equal("Rich Hero", (string?)root["identity"]!["name"]);
        Assert.Equal("Kender", (string?)root["identity"]!["race"]);
        Assert.Equal("Unconscious", (string?)root["status"]);
        Assert.Equal("Wisdom", (string?)root["abilities"]![2]!["ability"]);
        Assert.NotNull(root["items"]![0]!["variant"]!["standard"]);
        Assert.NotNull(root["items"]![1]!["variant"]!["scroll"]);
    }

    [Fact]
    public void RejectsAFileOfAnotherFormatOrGame()
    {
        var text = Encoding.UTF8.GetString(
            codec.Write(mapper.ToSave(CreateRichCharacter())));

        Assert.Throws<InvalidDataException>(() => codec.Read(
            Encoding.UTF8.GetBytes(text.Replace(
                "modern-gold-box.character",
                "modern-gold-box.save"))));
        Assert.Throws<InvalidDataException>(() => codec.Read(
            Encoding.UTF8.GetBytes(text.Replace(
                "champions-of-krynn",
                "death-knights-of-krynn"))));
    }

    [Theory]
    [InlineData("race")]
    [InlineData("raceNumber")]
    [InlineData("status")]
    [InlineData("abilityOrder")]
    [InlineData("fiveAbilities")]
    [InlineData("longName")]
    [InlineData("bigCoin")]
    [InlineData("negativeCoin")]
    [InlineData("badSlot")]
    [InlineData("spellZero")]
    [InlineData("twoVariants")]
    [InlineData("noVariant")]
    [InlineData("twoScrollSpells")]
    [InlineData("shortClassLevels")]
    [InlineData("spellSlotShape")]
    [InlineData("itemType")]
    public void RejectsAnInvalidCharacter(string defect)
    {
        var save = mapper.ToSave(CreateRichCharacter());
        var bad = defect switch
        {
            "race" => save with { Identity = save.Identity with { Race = "Hobbit" } },
            "raceNumber" => save with { Identity = save.Identity with { Race = "6" } },
            "status" => save with { Status = "Asleep" },
            "abilityOrder" => save with { Abilities = save.Abilities.Reverse().ToArray() },
            "fiveAbilities" => save with { Abilities = save.Abilities.Take(5).ToArray() },
            "longName" => save with { Identity = save.Identity with { Name = new string('x', 16) } },
            "bigCoin" => save with { Money = save.Money with { Gems = 65_536 } },
            "negativeCoin" => save with { Money = save.Money with { Gems = -1 } },
            "badSlot" => save with { Spells = save.Spells with { Memorized = [new(58, "BlessCleric", false)] } },
            "spellZero" => save with { Spells = save.Spells with { Memorized = [new(1, "None", false)] } },
            "twoVariants" => save with { Items = [save.Items[0] with { Variant = new(new(1, 2, 3), [new("BlessCleric", false), new("Curse", false), new("CureLightWounds", false)]) }] },
            "noVariant" => save with { Items = [save.Items[0] with { Variant = new(null, null) }] },
            "twoScrollSpells" => save with { Items = [save.Items[1] with { Variant = new(null, [new("BlessCleric", false), new("Curse", false)]) }] },
            "shortClassLevels" => save with { Progression = save.Progression with { ClassLevels = [1, 2] } },
            "spellSlotShape" => save with { SpellSlots = save.SpellSlots.Take(3).ToArray() },
            _ => save with { Items = [save.Items[0] with { Type = 200 }] },
        };

        Assert.Throws<InvalidDataException>(() =>
            mapper.ToDomain(bad, new(1), index => new(index + 1)));
        Assert.Throws<InvalidDataException>(() => codec.Write(bad));
    }

    private static Character CreateRichCharacter()
    {
        var identity = new CharacterIdentity(
            new(1),
            "Rich Hero",
            Race.Kender,
            CharacterClass.ClericFighter,
            1,
            4)
        {
            KnightOrder = 2,
            Deity = 3,
            RobeOrder = 1,
            Age = 77,
            CreatureId = 12,
            CharacterType = 5,
        };
        identity.SetNpc(0x85);
        var abilities = new AbilityScores();
        for (var index = 0; index < 6; index++)
        {
            abilities[(Ability)index] = new((byte)(10 + index), (byte)(8 + index));
        }

        var spells = new SpellbookState { SpellPreparation = -4 };
        spells.SetMemorized(0, new(SpellKind.Curse));
        spells.SetMemorized(3, new(SpellKind.BurningHands), pending: true);
        spells.SetKnown(new(SpellKind.BlessCleric), true);
        spells.SetKnown(new(KrynnSpells.BurningHandsGift), true);
        var character = new Character(identity, abilities, spells)
        {
            Money = new(11, 22, 33, 44, 55, 66, 77),
            Status = CreatureStatus.Unconscious,
            InPlay = false,
            CurrentHitPoints = 23,
            MaximumHitPoints = 41,
            Progression = new CharacterProgression
            {
                ExceptionalStrength = 50,
                BaseExceptionalStrength = 40,
                LevelBucket = 3,
                BaseThac0 = 17,
                HighestLevel = 9,
                DualClassThreshold = 4,
                DrainedLevels = 1,
                DrainedHitPoints = 6,
                MovementBase = 12,
                BaseArmorClass = -7,
                UsesStrength = true,
                RolledHitPoints = 19,
                Experience = 123_456,
                ExperienceAward = 321,
                ExperienceBonusPerHitPoint = 8,
            },
            Appearance = new CharacterAppearance
            {
                IconDimensions = 2,
                IconHead = 4,
                IconBody = 5,
                IconSize = 3,
                PartyOrder = 6,
            },
        };
        for (var index = 0; index < 8; index++)
        {
            character.Progression.SetClassLevel(index, (sbyte)(index + 1));
            character.Progression.SetEarlierClassLevel(index, (sbyte)(9 - index));
            character.Runtime.SetThiefSkill(index, (byte)(20 + index));
        }

        for (var index = 0; index < 6; index++)
        {
            character.Appearance.SetIconColor(index, (byte)(index + 1));
        }

        for (var index = 0; index < 5; index++)
        {
            character.SavingThrows.Set(index, (byte)(14 - index));
        }

        character.SavingThrows.Bonus = 2;
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte level = 1; level <= 5; level++)
            {
                character.SpellSlots.Set(spellClass, level, (byte)(spellClass + level));
            }
        }

        var runtime = character.Runtime;
        runtime.LevelUndead = -2;
        runtime.AttackLevel = 6;
        runtime.Modified = 1;
        runtime.Attacks = 3;
        runtime.SecondaryAttacks = 2;
        runtime.ClassMask = 0x18;
        runtime.HandsEquipped = 2;
        runtime.SaveBonus = 2;
        runtime.Encumbrance = 345;
        runtime.MagicResistance = 15;
        runtime.TargetFlags = 0x21;
        runtime.ItemCount = 2;
        runtime.Hostile = -1;
        runtime.QuickFight = 1;
        runtime.AdjustedThac0 = 14;
        runtime.FrontArmorClass = 3;
        runtime.RearArmorClass = 5;
        runtime.CurrentMovement = 9;
        for (var index = 0; index < 2; index++)
        {
            runtime.SetUnarmedProfile(index, (byte)(1 + index), (byte)(4 + index), (sbyte)(index - 1));
            runtime.SetCurrentProfile(index, (byte)(2 + index), (byte)(3 + index), (byte)(8 + index), (sbyte)(2 - index));
        }

        character.AddItem(new Item(
            new(1),
            "Blade of Test",
            new(21),
            new StandardItemData(5, 7, 0x83),
            11,
            12,
            13)
        {
            Plus = 2,
            SaveBonus = -1,
            Equipped = true,
            UnidentifiedMask = 0x05,
            Cursed = true,
            Weight = 40,
            Quantity = 3,
            Value = 1_500,
        });
        character.AddItem(new Item(
            new(2),
            "Test scroll",
            new(ItemRecordMapper.MageScrollItemType),
            new ScrollData(
                new(new(SpellKind.DetectMagicCleric), false),
                new(new(SpellKind.ProtectionFromEvil), true),
                new(new(0), false)),
            101,
            0,
            0)
        {
            Weight = 1,
            Quantity = 1,
            Value = 90,
        });
        character.AddEffect(new ActiveEffect(KnownEffectIds.PoisonDamage, 60, 4, 2));
        character.AddEffect(new ActiveEffect(new(EffectKind.Effect19), 5, 1, 0));
        return character;
    }
}
