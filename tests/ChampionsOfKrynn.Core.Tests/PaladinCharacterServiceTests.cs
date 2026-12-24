using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

// DECIDED (user, 2026-12-24): DKK's Lay on Hands for CoK (DKK viewchar.pas:1179-1235; CoK's source has stubs, viewchar.pas:1155-1191).
public sealed class PaladinCharacterServiceTests
{
    private static Character Create(CharacterClass characterClass, sbyte paladinLevel = 0, byte hitPoints = 10, byte maximum = 30)
    {
        var character = new Character(
            new(new(1), "Paladin", Race.Human, characterClass, 0, 0),
            new(),
            new());
        character.Progression.SetClassLevel(3, paladinLevel);
        character.MaximumHitPoints = maximum;
        character.CurrentHitPoints = hitPoints;
        return character;
    }

    [Fact]
    public void APaladinOutOfCombatWhoIsOkayCanHeal()
    {
        var paladin = Create(CharacterClass.Paladin, 5);

        Assert.True(PaladinCharacterService.CanHeal(paladin));
        Assert.False(PaladinCharacterService.CanHeal(paladin, inCombat: true));
    }

    [Fact]
    public void AFighterCannotHeal()
    {
        Assert.False(PaladinCharacterService.CanHeal(Create(CharacterClass.Fighter, 5)));
    }

    // DKK viewchar.pas:1224-1235: CanCure needs a cure ability, which CoK's record does not have.
    [Fact]
    public void CureIsNeverOffered()
    {
        Assert.False(PaladinCharacterService.CanCure(Create(CharacterClass.Paladin, 5)));
    }

    [Fact]
    public void LayOnHandsHealsTwiceTheLevelAndTiresThePaladinForADay()
    {
        var paladin = Create(CharacterClass.Paladin, 5, hitPoints: 30);
        var wounded = Create(CharacterClass.Fighter, hitPoints: 10);

        var healed = PaladinCharacterService.LayOnHands(paladin, wounded);

        Assert.True(healed);
        Assert.Equal(20, wounded.CurrentHitPoints);
        var tired = Assert.Single(paladin.Effects);
        Assert.Equal(KnownEffectIds.GenericNoOpOneHundredNine, tired.Id);
        Assert.Equal(1440, tired.Duration);
        Assert.False(PaladinCharacterService.CanHeal(paladin));
    }

    [Fact]
    public void ACreatureAtItsMaximumIsUnaffectedButTheDayIsStillSpent()
    {
        var paladin = Create(CharacterClass.Paladin, 5, hitPoints: 30);
        var whole = Create(CharacterClass.Fighter, hitPoints: 30);

        Assert.False(PaladinCharacterService.LayOnHands(paladin, whole));
        Assert.Single(paladin.Effects);
    }

    [Fact]
    public void TheHealingStopsAtTheMaximum()
    {
        var paladin = Create(CharacterClass.Paladin, 9, hitPoints: 30);
        var wounded = Create(CharacterClass.Fighter, hitPoints: 25);

        PaladinCharacterService.LayOnHands(paladin, wounded);

        Assert.Equal(30, wounded.CurrentHitPoints);
    }
}
