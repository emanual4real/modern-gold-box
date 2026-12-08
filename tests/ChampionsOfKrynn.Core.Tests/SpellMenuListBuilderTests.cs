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
        character.Spells.SetMemorized(0, new(1));
        character.Spells.SetMemorized(1, new(9), pending: true);
        character.Spells.SetMemorized(2, new(15));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal([1], selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void PendingMemorizationModeMasksPreparationState()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(1), pending: true);
        character.Spells.SetMemorized(1, new(2));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingMemorization, false);

        Assert.Equal([1], selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void MemorizedModeMergesDuplicatesAndPreservesSourceCounts()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(1));
        character.Spells.SetMemorized(1, new(3));
        character.Spells.SetMemorized(2, new(1));
        character.Spells.SetMemorized(3, new(1));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal([1, 3], selection.Spells.Select(spell => spell.Value));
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
        character.Spells.SetKnown(new(1), true);
        character.Spells.SetKnown(new(101), true);
        character.Spells.SetKnown(new(102), true);
        character.Spells.SetMemorized(0, new(1));
        character.Spells.SetMemorized(1, new(101), pending: true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.KnownNotMemorized, false);

        Assert.Contains(new(1), selection.Spells);
        Assert.DoesNotContain(new(101), selection.Spells);
        Assert.Contains(new(102), selection.Spells);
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
                new(new(15), false),
                new(new(15), false),
                new(new(21), true)))
        {
            UnidentifiedMask = 0x20,
        };
        var second = new Item(
            new(2),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(31), false),
                new(new(31), false),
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

        Assert.Equal([15, 21], current.Spells.Select(spell => spell.Value));
        Assert.Equal([15, 21, 31], all.Spells.Select(spell => spell.Value));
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
                new(new(15), false),
                new(new(21), true),
                new(new(31), true)))
        {
            UnidentifiedMask = 0x20,
        });

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingScribing, false);

        Assert.Equal([21, 31], selection.Spells.Select(spell => spell.Value));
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
                new(new(15), true),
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
                cast.Spells.Select(value => (int)value.Value));
            Assert.Equal(
                [spell],
                scribe.Spells.Select(value => (int)value.Value));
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
                new(new(15), false),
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

        Assert.Equal([15], selection.Spells.Select(spell => spell.Value));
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
                new(new(15), false),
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
                new(new(15), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);
        character.AddItem(second);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);

        Assert.Equal([15], selection.Spells.Select(spell => spell.Value));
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
                new(new(31), false),
                new(new(15), false),
                new(new(15), false)))
        {
            UnidentifiedMask = 0x20,
        };
        var second = new Item(
            new(2),
            "Second scroll",
            new(40),
            new ScrollData(
                new(new(31), false),
                new(new(15), false),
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
                entry => entry.Spell.Value));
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
                new(new(31), false),
                new(new(15), true),
                new(new(21), false)))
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
            row => Assert.Equal(new SpellId(31), row.Entry!.Spell),
            row =>
            {
                Assert.True(row.IsHeader);
                Assert.Equal("1st Level", row.LevelName);
            },
            row =>
            {
                Assert.True(row.Entry!.Pending);
                Assert.Equal(new SpellId(15), row.Entry.Spell);
            },
            row => Assert.Equal(new SpellId(21), row.Entry!.Spell));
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
                    new(new(1), false),
                    new(new(3), false),
                    new(new(5), false)))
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
        character.Spells.SetMemorized(0, new(19));
        character.Spells.SetMemorized(1, new(15));
        character.Spells.SetMemorized(2, new(29));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal(
            [19, 15, 29],
            selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void NonScrollModeUsesSourceInsertionOrderAcrossLevels()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        character.Spells.SetMemorized(0, new(34));
        character.Spells.SetMemorized(1, new(19));
        character.Spells.SetMemorized(2, new(15));
        character.Spells.SetMemorized(3, new(33));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized, false);

        Assert.Equal(
            [19, 15, 34, 33],
            selection.Spells.Select(spell => spell.Value));
        Assert.Equal(
            [19, 15, 34, 33],
            selection.Entries!.Select(entry => entry.Spell.Value));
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
                new StandardItemData(0, new(0), 0)));
        character.Spells.SetMemorized(0, new(9));
        var builder = new SpellMenuListBuilder();

        var camp = builder.Build(
            character,
            SpellMenuMode.Memorized,
            inCombat: false);
        var combat = builder.Build(
            character,
            SpellMenuMode.Memorized,
            inCombat: true);

        Assert.Equal([9], camp.Spells.Select(spell => spell.Value));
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
                new(new(15), false),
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
        character.Spells.SetKnown(new(15), true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Learn, false);

        Assert.DoesNotContain(new(15), selection.Spells);
        Assert.Contains(new(10), selection.Spells);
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
            [new(1), new(2)],
            [1]);
        var service = new SpellSelectionService();

        Assert.Equal(new(2), service.Select(selection, 1));
        Assert.Null(service.SelectById(selection, new(3)));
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
            [new(3)],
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
            Assert.Equal(new SpellId(3), result.Spell);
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
                new(new(3), false),
                new(new(3), false),
                new(new(0), false)));
        var entries = new[]
        {
            new SpellMenuEntry(new(3), scroll, 0),
            new SpellMenuEntry(new(3), scroll, 1),
        };
        var selection = new SpellMenuSelection(
            [new(3)],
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
