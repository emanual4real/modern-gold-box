using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combatai.pas (DKK) PickCastableSpell 148-217: SortCastableSpells 156-188 from memorized slot 1 (the first slot is
// skipped), priority highest first, NextDistinctSpell 190-203, and the first spell RateSpell rates above 0.
public sealed class SpellPickerTests
{
    // Two combat spells of different priority, found in the table.
    private static (byte High, byte Low) TwoSpells()
    {
        var spells = Enumerable.Range(1, SpellTable.Count).Select(i => (byte)i)
            .Where(i => SpellTable.Get(i) is { CombatOk: not 0 }).ToArray();
        var high = spells.MaxBy(i => SpellTable.Get(i)!.Value.AiPriority);
        var low = spells.First(i => SpellTable.Get(i)!.Value.AiPriority < SpellTable.Get(high)!.Value.AiPriority);
        return (high, low);
    }

    private static SpellBlock Block(params byte[] slots) => new(
        slots.Select((spell, slot) => new MemorizedSpell(slot, (byte)(spell & 0x7F), spell > 0x7F)).Where(m => m.Spell > 0).ToArray(),
        new byte[SpellBlock.SpellCount],
        new IReadOnlyList<byte>[] { new byte[8], new byte[8], new byte[8], new byte[8] });

    [Fact]
    public void TheHighestPriorityComesFirstWhateverItsSlot()
    {
        var (high, low) = TwoSpells();

        Assert.Equal(high, SpellPicker.Pick(Block(0, low, high), _ => true));
    }

    [Fact]
    public void ASpellThatIsNotRatedGivesWayToTheNext()
    {
        var (high, low) = TwoSpells();

        Assert.Equal(low, SpellPicker.Pick(Block(0, low, high), spell => spell == low));
        Assert.Equal(0, SpellPicker.Pick(Block(0, low, high), _ => false));
    }

    // SOURCE DEFECT, combatai.pas:166: the sort starts at slot 1.
    [Fact]
    public void TheFirstMemorizedSlotIsNeverPicked()
    {
        var (high, _) = TwoSpells();

        Assert.Equal(0, SpellPicker.Pick(Block(high), _ => true));
    }

    [Fact]
    public void ASpellStillBeingMemorizedIsNotPicked()
    {
        var (high, low) = TwoSpells();

        Assert.Equal(low, SpellPicker.Pick(Block(0, (byte)(high | 0x80), low), _ => true));
    }

    [Fact]
    public void ARepeatedSpellIsRatedOnce()
    {
        var (high, low) = TwoSpells();
        var asked = new List<byte>();

        _ = SpellPicker.Pick(Block(0, high, high, low), spell => { asked.Add(spell); return false; });

        Assert.Equal([high, low], asked);
    }
}
