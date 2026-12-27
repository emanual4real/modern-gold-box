using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class TempleSessionTests
{
    [Fact]
    public void ComposesRepeatedCuresAndSharedMoney()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(600);
        character.Runtime.Encumbrance = 600;
        character.AddEffect(new(
            KnownEffectIds.Blind,
            0,
            1,
            0));
        var session = new TempleSession(
            new Party([character]),
            new FixedRandom(1),
            MoneyRules.CoinsInSteel(100));

        var cure = session.Treat(
            character,
            TempleServiceKind.CureBlindness,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, cure.Outcome);
        Assert.False(character.HasEffect(KnownEffectIds.Blind));
        Assert.Equal(
            100,
            MoneyRules.CoinValueInSteel(character.Money));

        session.PoolMoney();
        Assert.Equal(
            200,
            MoneyRules.CoinValueInSteel(session.Pool));
        session.ShareMoney();
        Assert.Equal(
            200,
            MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(
            0,
            MoneyRules.CoinValueInSteel(session.Pool));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Temple visitor",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
