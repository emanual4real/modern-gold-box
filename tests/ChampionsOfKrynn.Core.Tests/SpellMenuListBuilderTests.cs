using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellMenuListBuilderTests
{
    [Fact]
    public void LevelZeroHeaderIsSpecial()
    {
        Assert.Equal(
            "Special",
            SpellMenuRow.Header(0).LevelName);
    }

    [Fact]
    public void MemorizedModeFiltersPendingAndUncastableByCastClass()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(1, new(SpellKind.BurningHands), pending: true);
        character.Spells.SetMemorized(2, new(SpellKind.MagicMissile));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal([1], selection.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Fact]
    public void PendingMemorizationModeMasksPreparationState()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), pending: true);
        character.Spells.SetMemorized(1, new(SpellKind.Curse));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingMemorization, false);

        Assert.Equal([1], selection.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Fact]
    public void MemorizedModeMergesDuplicatesAndPreservesSourceCounts()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(1, new(SpellKind.CureLightWounds));
        character.Spells.SetMemorized(2, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(3, new(SpellKind.BlessCleric));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal([1, 3], selection.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Equal([3, 1], selection.Counts);
        Assert.Equal(3, selection.GetCount(0));
        Assert.Equal(1, selection.GetCount(1));
    }

    [Fact]
    public void KnownNotMemorizedModeUsesSourceSpellKnownSemantics()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        character.Spells.SetKnown(new(KrynnSpells.ProtectionFromEvilRadiusGift), true);
        character.Spells.SetKnown(new(KrynnSpells.SilenceRadiusGift), true);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(1, new(KrynnSpells.ProtectionFromEvilRadiusGift), pending: true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.KnownNotMemorized, false);

        Assert.Contains(new(SpellKind.BlessCleric), selection.Spells);
        Assert.DoesNotContain(new(KrynnSpells.ProtectionFromEvilRadiusGift), selection.Spells);
        Assert.Contains(new(KrynnSpells.SilenceRadiusGift), selection.Spells);
    }

    [Fact]
    public void CurrentAndAllScrollModesPreserveDistinctSpellIds()
    {
        var character = CreateCharacter(1);
        var first = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(SpellKind.MagicMissile), false),
                new(new(SpellKind.Sleep), true)))
        {
            UnidentifiedMask = 0x20,
        };
        var second = new Item(
            new(2),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.Knock), false),
                new(new(SpellKind.Knock), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);
        character.AddItem(second);

        var current = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.CurrentScroll, false, first);
        var all = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);

        Assert.Equal([15, 21], current.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Equal([15, 21, 31], all.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Fact]
    public void PendingScribingModeIncludesOnlyPendingScrollEntries()
    {
        var character = CreateCharacter(1);
        character.AddItem(new(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(SpellKind.Sleep), true),
                new(new(SpellKind.Knock), true)))
        {
            UnidentifiedMask = 0x20,
        });

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingScribing, false);

        Assert.Equal([21, 31], selection.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Theory]
    [InlineData((byte)1, (byte)0x20, 15)]
    [InlineData((byte)1, (byte)0x10, null)]
    [InlineData((byte)2, (byte)0x10, 15)]
    [InlineData((byte)2, (byte)0x20, null)]
    [InlineData((byte)0, (byte)0x30, null)]
    [InlineData((byte)3, (byte)0x30, null)]
    public void AllScrollModesFilterByRobeOrder(
        byte robeOrder,
        byte mask,
        int? expectedSpell)
    {
        var character = CreateCharacter(robeOrder);
        character.AddItem(new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), true),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = mask,
        });
        var builder = new SpellMenuListBuilder();

        var cast = builder.Build(
            character,
            SpellMenuMode.AllScrolls,
            false);
        var scribe = builder.Build(
            character,
            SpellMenuMode.PendingScribing,
            false);

        if (expectedSpell is { } spell)
        {
            Assert.Equal(
                [spell],
                cast.Spells.Select(value => (int)value.ChampionsNumber));
            Assert.Equal(
                [spell],
                scribe.Spells.Select(value => (int)value.ChampionsNumber));
        }
        else
        {
            Assert.Empty(cast.Spells);
            Assert.Empty(scribe.Spells);
        }
    }

    [Fact]
    public void CurrentScrollModeDoesNotFilterByRobeOrder()
    {
        var character = CreateCharacter(1);
        character.AddItem(new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x10,
        });

        var selection = new SpellMenuListBuilder()
            .Build(
                character,
                SpellMenuMode.CurrentScroll,
                false,
                character.Inventory[0]);

        Assert.Equal([15], selection.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Fact]
    public void ScrollEntriesPreserveItemAndSlotIdentity()
    {
        var character = CreateCharacter(1);
        var first = new Item(
            new(1),
            "First scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        var second = new Item(
            new(2),
            "Second scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);
        character.AddItem(second);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);

        Assert.Equal([15], selection.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Collection(
            selection.Entries!,
            entry =>
            {
                Assert.Same(first, entry.SourceItem);
                Assert.Equal((byte)0, entry.SourceSlot);
            },
            entry =>
            {
                Assert.Same(second, entry.SourceItem);
                Assert.Equal((byte)0, entry.SourceSlot);
            });
    }

    [Fact]
    public void ScrollModesPreserveInventorySlotAndDuplicateOrder()
    {
        var character = CreateCharacter(1);
        var first = new Item(
            new(1),
            "First scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.Knock), false),
                new(new(SpellKind.MagicMissile), false),
                new(new(SpellKind.MagicMissile), false)))
        {
            UnidentifiedMask = 0x20,
        };
        var second = new Item(
            new(2),
            "Second scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.Knock), false),
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);
        character.AddItem(second);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);
        var entries = Assert.IsAssignableFrom<IReadOnlyList<SpellMenuEntry>>(
            selection.Entries);

        Assert.Equal(
            [31, 15, 15, 31, 15],
            entries.Select(
                entry => entry.Spell.ChampionsNumber));
        Assert.Same(first, entries[0].SourceItem);
        Assert.Equal((byte)0, entries[0].SourceSlot);
        Assert.Same(first, entries[1].SourceItem);
        Assert.Equal((byte)1, entries[1].SourceSlot);
        Assert.Same(second, entries[3].SourceItem);
        Assert.Equal((byte)0, entries[3].SourceSlot);
        Assert.Equal(
            [2, 1, 2, 1],
            selection.LevelBreaks);
        Assert.Equal([1, 1], selection.Counts);
    }

    [Fact]
    public void ScrollRowsExposeHeadersPendingMarkersAndPointerMapping()
    {
        var character = CreateCharacter(1);
        var first = new Item(
            new(1),
            "First scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.Knock), false),
                new(new(SpellKind.MagicMissile), true),
                new(new(SpellKind.Sleep), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);

        Assert.Collection(
            selection.Rows!,
            row =>
            {
                Assert.True(row.IsHeader);
                Assert.Equal("2nd Level", row.LevelName);
            },
            row => Assert.Equal(new SpellId(SpellKind.Knock), row.Entry!.Spell),
            row =>
            {
                Assert.True(row.IsHeader);
                Assert.Equal("1st Level", row.LevelName);
            },
            row =>
            {
                Assert.True(row.Entry!.Pending);
                Assert.Equal(new SpellId(SpellKind.MagicMissile), row.Entry.Spell);
            },
            row => Assert.Equal(new SpellId(SpellKind.Sleep), row.Entry!.Spell));
        Assert.Equal(
            [first, first, first],
            selection.ScrollPointers);
        Assert.Equal(
            [0, 1, 2],
            selection.Entries!.Select(
                entry => (int)entry.SourceSlot!.Value));
    }

    [Fact]
    public void AllScrollModeRejectsMoreThanFortyNinePointerMappings()
    {
        var character = CreateCharacter(1);
        for (var itemId = 1; itemId <= 17; itemId++)
        {
            character.AddItem(new Item(
                new(itemId),
                $"Scroll {itemId}",
                new(40),
                new ScrollData(
                    new(new(SpellKind.BlessCleric), false),
                    new(new(SpellKind.CureLightWounds), false),
                    new(new(SpellKind.DetectMagicCleric), false)))
            {
                UnidentifiedMask = 0x20,
            });
        }

        var exception = Assert.Throws<InvalidOperationException>(
            () => new SpellMenuListBuilder()
                .Build(
                    character,
                    SpellMenuMode.AllScrolls,
                    false));

        Assert.Contains("49", exception.Message);
    }

    [Fact]
    public void NonScrollModePreservesStableSourceOrderWithinLevel()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        character.Spells.SetMemorized(0, new(SpellKind.Shield));
        character.Spells.SetMemorized(1, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(2, new(SpellKind.DetectInvisibility));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal(
            [19, 15, 29],
            selection.Spells.Select(spell => spell.ChampionsNumber));
    }

    [Fact]
    public void NonScrollModeUsesSourceInsertionOrderAcrossLevels()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        character.Spells.SetMemorized(0, new(SpellKind.StinkingCloud));
        character.Spells.SetMemorized(1, new(SpellKind.Shield));
        character.Spells.SetMemorized(2, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(3, new(SpellKind.RayOfEnfeeblement));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal(
            [19, 15, 34, 33],
            selection.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Equal(
            [19, 15, 34, 33],
            selection.Entries!.Select(entry => entry.Spell.ChampionsNumber));
    }

    [Fact]
    public void CombatContextRejectsArmoredHumanMageSpell()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        character.Runtime.SetEquipped(
            2,
            new(
                new(1),
                "Armor",
                new(1),
                new StandardItemData(0, 0, 0)));
        character.Spells.SetMemorized(0, new(SpellKind.BurningHands));
        var builder = new SpellMenuListBuilder();

        var camp = builder.Build(
            character,
            SpellMenuMode.Memorized,
            inCombat: false);
        var combat = builder.Build(
            character,
            SpellMenuMode.Memorized,
            inCombat: true);

        Assert.Equal([9], camp.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Empty(combat.Spells);
    }

    [Fact]
    public void CurrentScrollRequiresExplicitInventoryIdentity()
    {
        var character = CreateCharacter();
        character.AddItem(new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false))));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.CurrentScroll, false);

        Assert.Empty(selection.Spells);
        Assert.Empty(selection.Entries!);
    }

    [Fact]
    public void LearnModeUsesRobeSlotTableAndKnownFilter()
    {
        var character = CreateCharacter();
        character = new(
            new(
                character.Identity.Id,
                character.Identity.Name,
                character.Identity.Race,
                character.Identity.CharacterClass,
                character.Identity.Gender,
                character.Identity.Alignment)
            {
                RobeOrder = 1,
            },
            character.Abilities,
            character.Spells);
        character.SpellSlots.Set(3, 1, 1);
        character.Spells.SetKnown(new(SpellKind.MagicMissile), true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Learn, false);

        Assert.DoesNotContain(new(SpellKind.MagicMissile), selection.Spells);
        Assert.Contains(new(SpellKind.CharmPersonMage), selection.Spells);
    }

    [Theory]
    [InlineData(SpellMenuMode.Memorized)]
    [InlineData(SpellMenuMode.KnownNotMemorized)]
    [InlineData(SpellMenuMode.CurrentScroll)]
    [InlineData(SpellMenuMode.AllScrolls)]
    [InlineData(SpellMenuMode.PendingMemorization)]
    [InlineData(SpellMenuMode.PendingScribing)]
    public void EveryMenuModeReturnsASelectionForAnEmptyCharacter(
        SpellMenuMode mode)
    {
        var selection = new SpellMenuListBuilder()
            .Build(CreateCharacter(), mode, false);

        Assert.NotNull(selection);
        Assert.Empty(selection.Spells);
    }

    [Fact]
    public void SelectionServiceRejectsOutOfRangeAndUnknownIds()
    {
        var selection = new SpellMenuSelection(
            [new(SpellKind.BlessCleric), new(SpellKind.Curse)],
            [1]);
        var service = new SpellSelectionService();

        Assert.Equal(new(SpellKind.Curse), service.Select(selection, 1));
        Assert.Null(service.SelectById(selection, new(SpellKind.CureLightWounds)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.Select(selection, 2));
    }

    [Theory]
    [InlineData(SpellSelectionMode.Display, false, 0, false)]
    [InlineData(SpellSelectionMode.Cast, false, 0, true)]
    [InlineData(SpellSelectionMode.Learn, false, 0, true)]
    [InlineData(SpellSelectionMode.Memorize, false, 0, false)]
    [InlineData(SpellSelectionMode.Memorize, true, 0, true)]
    [InlineData(SpellSelectionMode.Scribe, false, 0, false)]
    [InlineData(SpellSelectionMode.Scribe, false, -1, true)]
    public void SelectionMenuUsesSourceConfiguration(
        SpellSelectionMode mode,
        bool bonusFlag,
        int index,
        bool redraw)
    {
        var menu = new SpellSelectionService()
            .CreateMenu(mode, index, bonusFlag);

        Assert.Equal(mode, menu.Mode);
        Assert.Equal(redraw, menu.Redraw);
        Assert.Equal(index < 0 ? 0 : index, menu.Index);
        Assert.Equal(mode == SpellSelectionMode.Learn, !menu.AddExit);
        Assert.Equal(
            mode == SpellSelectionMode.Memorize ? 15 : 22,
            menu.BottomRow);
        Assert.Equal(
            mode == SpellSelectionMode.Display ? "" : "Choose Spell: ",
            menu.Prompt);
        Assert.Equal(
            mode == SpellSelectionMode.Display ? "" : mode.ToString(),
            menu.Title);
    }

    [Theory]
    [InlineData(SpellSelectionKey.None)]
    [InlineData(SpellSelectionKey.Exit)]
    [InlineData(SpellSelectionKey.Enter)]
    [InlineData(SpellSelectionKey.Cast)]
    [InlineData(SpellSelectionKey.Learn)]
    [InlineData(SpellSelectionKey.Memorize)]
    [InlineData(SpellSelectionKey.Scribe)]
    public void SelectionServiceCompletesOnEverySourceKey(
        SpellSelectionKey key)
    {
        var selection = new SpellMenuSelection(
            [new(SpellKind.CureLightWounds)],
            [1]);
        var result = new SpellSelectionService()
            .Resolve(
                selection,
                SpellSelectionMode.Cast,
                0,
                key);

        Assert.Equal(key, result.Key);
        if (key is SpellSelectionKey.None or SpellSelectionKey.Exit)
        {
            Assert.True(result.Canceled);
            Assert.Null(result.Spell);
        }
        else
        {
            Assert.False(result.Canceled);
            Assert.Equal(new SpellId(SpellKind.CureLightWounds), result.Spell);
        }
    }

    [Fact]
    public void ScribeSelectionUsesOccurrenceIndexForScrollPointer()
    {
        var scroll = new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), false),
                new(new(SpellKind.CureLightWounds), false),
                new(new(0), false)));
        var entries = new[]
        {
            new SpellMenuEntry(new(SpellKind.CureLightWounds), scroll, 0),
            new SpellMenuEntry(new(SpellKind.CureLightWounds), scroll, 1),
        };
        var selection = new SpellMenuSelection(
            [new(SpellKind.CureLightWounds)],
            [1],
            entries);

        var result = new SpellSelectionService()
            .Resolve(
                selection,
                SpellSelectionMode.Scribe,
                1,
                SpellSelectionKey.Enter);

        Assert.Equal(entries[1], result.Entry);
        Assert.Equal((byte)1, result.Entry!.SourceSlot);
    }

    private static Character CreateCharacter(byte robeOrder = 0) =>
        new(
            new(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0)
            {
                RobeOrder = robeOrder,
            },
            new(),
            new());
}
