using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PaladinCharacterServiceTests
{
    [Fact]
    public void SourcePaladinActionsRemainUnavailableNoOps()
    {
        var character = new Character(
            new(
                new(1),
                "Paladin",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

        Assert.False(
            PaladinCharacterService.CanHeal(character));
        Assert.False(
            PaladinCharacterService.CanCure(character));
        PaladinCharacterService.LayOnHands(character);
        PaladinCharacterService.CureDisease(character);
        Assert.Empty(character.Effects);
    }
}
