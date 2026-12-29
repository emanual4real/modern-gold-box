using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL15.PAS:500-609 and SpellTable's byte +$A.
public sealed class PoolEffectListTests
{
    private static Effect With(byte id) => new(id, 0, 0, 0);

    [Fact]
    public void EachMembersNamedEffectsAreListed()
    {
        var first = new PoolCharacter { Name = "ONE" };
        // Bless, Friends (effect 14), the Mummy's disease, and a dwarf's bonus the list does not show.
        first.Effects.AddRange([With(1), With(14), With((byte)EffectKind.MummyDiseaseNoHealing), With((byte)EffectKind.DwarfThac0)]);
        var second = new PoolCharacter { Name = "TWO" };

        Assert.Equal(
            [" ", "ONE", " Bless", " Friends", " Dreaded Mummy Disease", " ", "TWO", EffectListRows.NoEffects, " "],
            PoolEffectList.Rows([first, second]).Select(row => row.Text));
    }
}
