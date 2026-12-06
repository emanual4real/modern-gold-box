using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class YellTauntServiceTests
{
    [Fact]
    public void TauntsEligibleOpposingCharactersAfterFailedSave()
    {
        var yeller = CreateCharacter("Yeller", 1, 10);
        var target = CreateCharacter("Target", 2, 10);
        var sameSide = CreateCharacter("Ally", 1, 10);
        var party = new Party([target, sameSide]);
        target.SavingThrows.Set(4, 10);
        var service = new YellTauntService(
            new SavingThrowService(
                new FixedRandom(5)));

        var result = service.Execute(party, yeller);

        Assert.Same(target, Assert.Single(result.Affected));
        Assert.True(target.HasEffect(KnownEffectIds.Taunted));
        Assert.False(sameSide.HasEffect(KnownEffectIds.Taunted));
        Assert.Equal(
            "Target wants to kill Yeller",
            Assert.Single(result.Messages));
    }

    private static Character CreateCharacter(
        string name,
        sbyte hostile,
        byte intelligence)
    {
        var character = new Character(
            new(
                new((int)(hostile + 1)),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
        };
        character.Runtime.Hostile = hostile;
        character.Abilities[Ability.Intelligence] =
            new(intelligence, intelligence);
        return character;
    }

    private sealed class FixedRandom(int value) :
        IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
