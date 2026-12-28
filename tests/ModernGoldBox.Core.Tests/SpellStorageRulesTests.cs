using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Tests;

// camp.pas: ResetMemorize, ResetScribe, CampSpellPrepTime and the marking in the Memorize and Scribe menus (every game).
public sealed class SpellStorageRulesTests
{
    private sealed class Scroll(params byte[] spells) : IStoredScroll
    {
        public StoredSpell[] Spells { get; } = [.. spells.Select(spell => new StoredSpell(spell, false))];

        public int Count => Spells.Length;

        public StoredSpell this[int index] => Spells[index];

        public void SetPending(int index, bool pending) => Spells[index] = Spells[index] with { Pending = pending };
    }

    private sealed class Preparer : ISpellPreparer
    {
        public StoredSpell[] Slots { get; } = new StoredSpell[4];

        public List<Scroll> Scrolls { get; } = [];

        public int MemorizedSlots => Slots.Length;

        public bool InPlay { get; set; } = true;

        public short PreparationHours { get; set; }

        public StoredSpell Memorized(int slot) => Slots[slot];

        public void SetMemorized(int slot, StoredSpell spell) => Slots[slot] = spell;

        public IReadOnlyList<IStoredScroll> ReadableScrolls() => Scrolls;
    }

    [Fact]
    public void AddingSortsAndStopsWhenFull()
    {
        var preparer = new Preparer();
        preparer.Slots[0] = new(9, false);
        Assert.True(SpellStorageRules.TryAddPending(preparer, 3));
        Assert.Equal([default, default, new(3, true), new(9, false)], preparer.Slots);
        Assert.True(SpellStorageRules.TryAddPending(preparer, 1));
        Assert.True(SpellStorageRules.TryAddPending(preparer, 2));
        Assert.False(SpellStorageRules.TryAddPending(preparer, 4));
    }

    [Fact]
    public void ResettingDropsPendingSpellsAndScrollMarks()
    {
        var preparer = new Preparer { PreparationHours = 4 };
        preparer.Slots[0] = new(1, true);
        preparer.Slots[1] = new(2, false);
        preparer.Scrolls.Add(new(5));
        preparer.Scrolls[0].SetPending(0, true);

        SpellStorageRules.ResetMemorize(preparer);
        SpellStorageRules.ResetScribe(preparer);

        Assert.Equal([default, new(2, false), default, default], preparer.Slots);
        Assert.Equal(0, preparer.PreparationHours);
        Assert.False(preparer.Scrolls[0][0].Pending);
    }

    [Fact]
    public void ScribingMarksOneUnmarkedCopyAtATime()
    {
        var preparer = new Preparer();
        preparer.Scrolls.Add(new(7, 5));
        preparer.Scrolls.Add(new(5));

        Assert.False(SpellStorageRules.IsScribing(preparer, 5));
        Assert.True(SpellStorageRules.TryMarkScribing(preparer, 5));
        Assert.True(preparer.Scrolls[0][1].Pending);
        Assert.False(preparer.Scrolls[1][0].Pending);
        Assert.True(SpellStorageRules.IsScribing(preparer, 5));
        Assert.False(SpellStorageRules.TryMarkScribing(preparer, 9));
    }

    // Four hours when anything waits and six above level 2, plus 15 minutes a level; a downed member's memorizing adds nothing.
    [Theory]
    [InlineData(true, 6 * 60 + 4 * 15, 6)]
    [InlineData(false, 4 * 60 + 15, 4)]
    public void PreparationTimeLeavesOutADownedMembersMemorizing(bool inPlay, int minutes, int hours)
    {
        var preparer = new Preparer { InPlay = inPlay };
        preparer.Slots[0] = new(3, true);
        preparer.Scrolls.Add(new(1));
        preparer.Scrolls[0].SetPending(0, true);

        Assert.Equal(minutes, SpellStorageRules.PreparationMinutes(preparer, spell => spell));
        Assert.Equal(hours, preparer.PreparationHours);
    }
}
