using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Tests;

/// <summary>gametime.pas:CheckMemorizeDone and CheckScribeDone (CoK 364-426, DKK 334-402). A spell here is its own level.</summary>
public sealed class SpellFinishingTests
{
    private sealed class Scroll(params byte[] spells)
    {
        public byte[] Spells { get; } = spells;
    }

    private sealed class Caster : IPreparingCaster<byte, Scroll>
    {
        public List<(int Slot, byte Spell)> Pending { get; } = [];
        public List<Scroll> Scrolls { get; } = [];
        public List<string> Log { get; } = [];

        public IReadOnlyList<(int Slot, byte Spell)> PendingMemorized() => [.. Pending];

        public void Memorize(int slot) => Log.Add($"memorized slot {slot}");

        public IReadOnlyList<Scroll> ReadableScrolls() => [.. Scrolls];

        public bool TryGetScribing(Scroll scroll, int entry, out byte spell)
        {
            spell = entry < scroll.Spells.Length ? scroll.Spells[entry] : (byte)0;
            return spell != 0;
        }

        public Scroll? Scribe(Scroll scroll, byte spell)
        {
            Log.Add($"scribed {spell}");
            var index = Array.LastIndexOf(scroll.Spells, spell);
            scroll.Spells[index] = 0;
            return scroll.Spells.Any(s => s != 0) ? scroll : null;
        }

        public byte Level(byte spell) => spell;
    }

    [Fact]
    public void FinishesOneSpellAndReturnsTheNextLevel()
    {
        var caster = new Caster { Pending = { (2, 1), (5, 3) } };
        var done = false;

        Assert.Equal(3, SpellFinishing.Memorize(caster, false, true, ref done));
        Assert.True(done);
        Assert.Equal(["memorized slot 2"], caster.Log);
    }

    [Fact]
    public void OnlyMeasuresWhenOneIsAlreadyFinished()
    {
        var caster = new Caster { Pending = { (2, 4) }, Scrolls = { new Scroll(2) } };
        var done = true;

        Assert.Equal(4, SpellFinishing.Memorize(caster, false, true, ref done));
        Assert.Equal(2, SpellFinishing.Scribe(caster, false, ref done));
        Assert.Empty(caster.Log);
    }

    // DKK gametime.pas:340-344 and 374.
    [Fact]
    public void FixRestFinishesNothingAndADisabledCharacterMemorizesNothing()
    {
        var caster = new Caster { Pending = { (0, 1) }, Scrolls = { new Scroll(1) } };
        var done = false;

        Assert.Equal(0, SpellFinishing.Memorize(caster, true, true, ref done));
        Assert.Equal(0, SpellFinishing.Scribe(caster, true, ref done));
        Assert.Equal(0, SpellFinishing.Memorize(caster, false, false, ref done));
        Assert.False(done);
        Assert.Empty(caster.Log);
    }

    [Fact]
    public void ScribingGoesOnDownTheSameScrollAndPastAUsedUpOne()
    {
        var caster = new Caster { Scrolls = { new Scroll(1, 2) } };
        var done = false;
        Assert.Equal(2, SpellFinishing.Scribe(caster, false, ref done));

        caster = new Caster { Scrolls = { new Scroll(1), new Scroll(3) } };
        done = false;
        Assert.Equal(3, SpellFinishing.Scribe(caster, false, ref done));
        Assert.Equal(["scribed 1"], caster.Log);
    }
}
