using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LockedDoorPolicyTests
{
    [Fact]
    public void RequiresThiefForPickAndAvailableKnockForCast()
    {
        var mage = CreateCharacter(1, CharacterClass.Mage);
        mage.Spells.SetMemorized(0, new(31));
        var party = new Party([mage]);

        var options = LockedDoorPolicy.GetOptions(
            party,
            barrierType: 2,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true);

        Assert.True(options.Bash);
        Assert.False(options.Pick);
        Assert.True(options.Knock);
    }

    [Fact]
    public void ActiveFormerThiefUnlocksPickOption()
    {
        var character = CreateCharacter(1, CharacterClass.Fighter);
        character.Progression.SetClassLevel(2, 5);
        character.Progression.SetEarlierClassLevel(6, 2);
        character.Progression.DualClassThreshold = 4;

        var options = LockedDoorPolicy.GetOptions(
            new([character]),
            barrierType: 3,
            bashAllowed: false,
            pickAllowed: true,
            knockAllowed: false);

        Assert.True(options.Pick);
    }

    [Fact]
    public void PendingKnockDoesNotEnableOption()
    {
        var mage = CreateCharacter(1, CharacterClass.Mage);
        mage.Spells.SetMemorized(0, new(31), pending: true);

        var options = LockedDoorPolicy.GetOptions(
            new([mage]),
            barrierType: 2,
            bashAllowed: false,
            pickAllowed: false,
            knockAllowed: true);

        Assert.False(options.Knock);
    }

    private static Character CreateCharacter(
        int id,
        CharacterClass characterClass) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Member {id}",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());
}
