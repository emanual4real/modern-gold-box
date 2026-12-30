using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class LootDetectSpellsTests
{
    // postcbt.pas:430-433: the four Detect Magic spells (cleric, mage, druid, gift) by id; a wrong id cast Magic Missile (15) from the loot screen.
    [Fact]
    public void TheLootScreensDetectMagicIdsAreNamedDetectMagic()
    {
        foreach (var id in ModernGoldBox.Core.Treasure.LootMenuRules.DetectMagicSpells)
        {
            Assert.Equal("Detect Magic", SpellNames.Get(id));
        }
    }
}
