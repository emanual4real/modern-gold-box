using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LockedDoorPolicyTests
{
    [Fact]
    public void RequiresThiefForPickAndAvailableKnockForCast()
    {
        var mage = CreateCharacter(1, CharacterClass.Mage);
        mage.Spells.SetMemorized(0, new(SpellKind.Knock));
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
        mage.Spells.SetMemorized(0, new(SpellKind.Knock), pending: true);

        var options = LockedDoorPolicy.GetOptions(
            new([mage]),
            barrierType: 2,
            bashAllowed: false,
            pickAllowed: false,
            knockAllowed: true);

        Assert.False(options.Knock);
    }

    [Theory]
    // explore.pas:ResolveMovement, lines 482-490: 'Bash', ' Pick',
    // ' Knock', then ' Exit'.
    [InlineData(true, true, true, "Bash Pick Knock Exit")]
    [InlineData(true, false, false, "Bash Exit")]
    [InlineData(false, true, false, " Pick Exit")]
    [InlineData(false, false, true, " Knock Exit")]
    [InlineData(true, false, true, "Bash Knock Exit")]
    [InlineData(false, true, true, " Pick Knock Exit")]
    [InlineData(false, false, false, " Exit")]
    public void MenuTextListsTheOpenChoicesThenExit(
        bool bash,
        bool pick,
        bool knock,
        string expected)
    {
        Assert.Equal(
            expected,
            LockedDoorPolicy.MenuText(new(bash, pick, knock)));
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
