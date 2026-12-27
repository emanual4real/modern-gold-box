using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ExplorationMenuPolicyTests
{
    [Fact]
    public void OnlyOkayCharacterCanCastFromMenu()
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Mage,
                0,
                0),
            new(),
            new());

        Assert.True(ExplorationMenuPolicy.CanCast(character));
        character.Status = CreatureStatus.Unconscious;
        Assert.False(ExplorationMenuPolicy.CanCast(character));
    }
}
