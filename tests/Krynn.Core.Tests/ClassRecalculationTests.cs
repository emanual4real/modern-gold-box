using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;

namespace Krynn.Core.Tests;

public sealed class ClassRecalculationTests
{
    // A Kender's language penalty (-10) on a base of 0 (user decision 2026-12-26: 0 in both games).
    [Fact]
    public void AThiefSkillBelowZeroIsKeptAsZero()
        => Assert.Equal(0, ThiefSkillRules.Stored(ClassRecalculation.ThiefSkill(1, 7, Race.Kender, 12)));

    // Both robes gain the same (user decision 2026-12-26).
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void MageSlotsDoNotDependOnTheRobe(byte robe)
    {
        var (slots, _) = ClassRecalculation.SpellSlots([0, 0, 0, 0, 0, 6, 0, 0], 1, 0, robe, 10);

        Assert.Equal((4, 2, 2), (slots[3, 1], slots[3, 2], slots[3, 3]));
    }
}
