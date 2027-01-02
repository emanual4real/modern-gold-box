using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// User decision 2027-01-02 (docs/dev/decisions.md): the scribe list leaves out what the character cannot learn.
public sealed class PoolScribeListTests
{
    private const byte CureLightWounds = 3;
    private const byte MagicMissile = 15;

    [Fact]
    public void OnlyAnUnknownSpellWithASlotCanBeLearnedFromAScroll()
    {
        var mage = new PoolCharacter();
        mage.SpellSlots[1][0] = 1;

        Assert.True(PoolSpells.CanLearnFromScroll(mage, MagicMissile));
        Assert.False(PoolSpells.CanLearnFromScroll(mage, CureLightWounds));

        mage.KnownSpells[MagicMissile] = true;
        Assert.False(PoolSpells.CanLearnFromScroll(mage, MagicMissile));
    }
}
