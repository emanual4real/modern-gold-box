using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EffectCureServiceTests
{
    [Fact]
    public void ReportsCureOnlyWhenEffectExists()
    {
        var character = new Character(
            new(
                new(1),
                "Healer",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());
        character.AddEffect(new(
            KnownEffectIds.Poisoned,
            1,
            1,
            0));
        var service = new EffectCureService();

        var first =
            service.Cure(
                character,
                KnownEffectIds.Poisoned);
        var second =
            service.Cure(
                character,
                KnownEffectIds.Poisoned);

        Assert.True(first.Cured);
        Assert.Equal("Healer is cured", first.Message);
        Assert.False(second.Cured);
        Assert.Null(second.Message);
    }
}
