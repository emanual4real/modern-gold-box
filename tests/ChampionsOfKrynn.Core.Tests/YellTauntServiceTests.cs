using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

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

    [Theory]
    [InlineData(2, false)]
    [InlineData(0, true)]
    public void ProtectionFromEvilSaveReadsYellerAlignment(
        sbyte yellerAlignment,
        bool taunted)
    {
        // fxengine.pas:239 rolls while curChar is the yeller
        // (combat.pas:204, 269); EffProtEvil (effhndlr.pas:809-815) adds 2
        // when that creature is evil.
        var yeller = new Character(
            new(new(9), "Yeller", Race.Human, CharacterClass.Fighter, 0,
                yellerAlignment),
            new(),
            new());
        yeller.Runtime.Hostile = 1;
        var target = CreateCharacter("Target", 2, 10);
        target.SavingThrows.Set(4, 12);
        target.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        var service = new YellTauntService(
            new SavingThrowService(new FixedRandom(10)));

        var result = service.Execute([target], yeller);

        Assert.Equal(taunted, result.Affected.Count == 1);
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
