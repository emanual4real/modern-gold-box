using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Exploration;

namespace PoolOfRadiance.Core.Tests;

public sealed class PartyExplorationTests
{
    private static PartyExploration Party(byte kind = 1) => new((_, _, _) => kind);

    // OVL11.PAS:91-93.
    [Fact]
    public void StartsAtTheDocksFacingWest()
    {
        var party = Party();

        Assert.Equal((15, 1, 6), (party.Column, party.Row, party.Facing));
    }

    // OVL14.PAS:HandleWildernessKeys: K adds 6, M adds 2, P adds 4, all modulo 8.
    [Fact]
    public void Turns()
    {
        var party = Party();

        party.TurnLeft();
        Assert.Equal(4, party.Facing);
        party.TurnRight();
        Assert.Equal(6, party.Facing);
        party.TurnAround();
        Assert.Equal(2, party.Facing);
    }

    // OVL14.PAS:MoveParty: AdvanceGameClock(1, 1), or (1, 2) while searching.
    [Fact]
    public void AStepTakesAMinuteOrTenWhileSearching()
    {
        var party = Party();

        Assert.Equal(StepResult.Moved, party.Forward());
        party.ToggleSearch();
        party.Forward();

        Assert.Equal(13, party.Column);
        Assert.Equal(1, party.Clock[GameClockUnit.Minute]);
        Assert.Equal(1, party.Clock[GameClockUnit.TenMinutes]);
    }

    // OVL14.PAS:DoWildernessMenu: only a kind 1 side lets the party through without a command.
    [Theory]
    [InlineData(0, StepResult.Wall)]
    [InlineData(2, StepResult.Locked)]
    [InlineData(3, StepResult.Locked)]
    public void WallsAndLockedDoorsStopTheParty(byte kind, StepResult expected)
    {
        var party = Party(kind);

        Assert.Equal(expected, party.Forward());
        Assert.Equal(15, party.Column);
        Assert.Equal(0, party.Clock[GameClockUnit.Minute]);
    }

    // OVL14.PAS:DoWildernessMenu: with no choice left the door counts as a wall.
    [Fact]
    public void ADoorNothingCanBeTriedOnBecomesAWall()
    {
        var party = Party(3);
        var members = new[] { Member(strength: 10) };
        Assert.False(party.TryDoor('B', members, new Dice(1)));

        Assert.Null(party.DoorMenu(members));
        Assert.Equal(StepResult.Wall, party.Forward());
    }

    // OVL14.PAS:DoBash: a forced door is open from both sides.
    [Fact]
    public void ABashedDoorIsOpenFromBothSides()
    {
        var party = Party(2);

        Assert.True(party.TryDoor('B', [Member(strength: 10)], new Dice(1)));

        Assert.Equal((1, 1), (party.DoorKind(15, 1, 6), party.DoorKind(14, 1, 2)));
        Assert.Equal(StepResult.Moved, party.Forward());
    }

    // OVL14.PAS:DoWildernessMenu and DoPick: Pick needs a thief, is tried once until a step, and opens no held door.
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void APickedLock(byte kind, bool opens)
    {
        var party = Party(kind);
        var thief = Member(strength: 10);
        thief.ClassLevels[(int)CharacterClass.Thief] = 1;
        thief.ThiefSkills[1] = 50;

        Assert.True(party.DoorMenu([thief])!.Value.Pick);
        Assert.Equal(opens, party.TryDoor('P', [thief], new Dice(1)));
        if (!opens)
        {
            Assert.False(party.DoorMenu([thief])!.Value.Pick);
        }
    }

    // DECIDED (user, 2026-12-29): Knock stays memorized after it opens a door.
    [Fact]
    public void KnockOpensAHeldDoorAndStaysMemorized()
    {
        var party = Party(3);
        var mage = Member(strength: 10);
        mage.MemorizedSpells[0] = new(31, false);

        Assert.True(party.DoorMenu([mage])!.Value.Knock);
        Assert.True(party.TryDoor('K', [mage], new Dice(1)));

        Assert.Equal(31, mage.MemorizedSpells[0].Spell);
        Assert.Equal(StepResult.Moved, party.Forward());
    }

    // DECIDED (user, 2026-12-29): CoK's door rules: Strength 19 forces a plain lock (explore.pas:BashDoor).
    [Fact]
    public void GreatStrengthForcesAPlainLock()
    {
        Assert.True(Party(2).TryDoor('B', [Member(strength: 19)], new Dice(1)));
    }

    // DECIDED (user, 2026-12-29): Knock is offered at either lock only when it is memorized.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void KnockIsNotOfferedWithoutTheSpell(byte kind)
    {
        var mage = Member(strength: 10);
        mage.ClassLevels[(int)CharacterClass.MagicUser] = 1;

        Assert.False(Party(kind).DoorMenu([mage])!.Value.Knock);
    }

    private sealed class Dice(int result) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => result;
    }

    private static PoolCharacter Member(byte strength)
    {
        var member = new PoolCharacter { Name = "ONE" };
        member.Abilities[(int)Ability.Strength] = strength;
        return member;
    }

    [Fact]
    public void AStepOffTheMapComesInAtTheOtherSide()
    {
        var party = Party();
        party.TurnAround();

        // OVL14.PAS:MoveParty (276-300).
        Assert.True(party.StepLeavesMap);
        Assert.Equal(StepResult.Moved, party.Forward());
        Assert.Equal(0, party.Column);
    }
}
