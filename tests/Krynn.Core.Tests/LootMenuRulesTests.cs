using Krynn.Core.Combat;
using Krynn.Core.Treasure;
using ModernGoldBox.Core.Characters;
using Xunit;

namespace Krynn.Core.Tests;

public sealed class LootMenuRulesTests
{
    // postcbt.pas (CoK 467-486, DKK 421-446).
    [Theory]
    [InlineData(true, true, true, "View Take Pool Share Detect Exit")]
    [InlineData(true, false, true, "View Take Pool Share Exit")]
    [InlineData(false, true, true, "View Take Pool Detect Exit")]
    [InlineData(false, true, false, "View Take Pool Exit")]
    [InlineData(false, false, true, "View Pool Exit")]
    public void TheMenuOffersWhatThereIsToDo(bool money, bool items, bool canDetect, string menu) =>
        Assert.Equal(
            menu,
            string.Join(' ', Enum.GetValues<LootChoice>().Where(choice => LootMenuRules.Offers(choice, money, items, canDetect))));

    // postcbt.pas (CoK 455-465, DKK 412-420): the first slot holding one of the four numbers, for a character in play. A pending
    // spell has bit $80 set, so it is not one of them.
    [Fact]
    public void DetectTakesTheFirstMemorizedDetectMagicThatIsNotPending()
    {
        (byte, bool)[] memorized = [(15, false), (11, true), (77, false), (5, false)];

        Assert.Equal((byte)77, LootMenuRules.DetectSpell(memorized, inPlay: true));
        Assert.Null(LootMenuRules.DetectSpell(memorized, inPlay: false));
        Assert.Null(LootMenuRules.DetectSpell([(11, true)], inPlay: true));
    }

    // postcbt.pas (CoK 523-556, DKK 486-518).
    [Fact]
    public void RemovedCreaturesAreCounted()
    {
        Assert.Equal(
            (2, true, true),
            AfterCombatRules.CountRemoved(
                [(CreatureStatus.Dead, false), (CreatureStatus.Running, true), (CreatureStatus.Unconscious, false)]));
        Assert.Equal((1, false, false), AfterCombatRules.CountRemoved([(CreatureStatus.Okay, true), (CreatureStatus.Dead, false)]));
        Assert.Equal((0, false, false), AfterCombatRules.CountRemoved([]));
    }
}
