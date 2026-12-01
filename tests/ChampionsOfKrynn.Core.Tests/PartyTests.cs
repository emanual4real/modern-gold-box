using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PartyTests
{
    [Fact]
    public void MoveUpWrapsFirstMemberToEnd()
    {
        var party = CreateParty();
        party.Select(new(1));

        Assert.True(party.MoveCurrentUp());

        Assert.Equal([2, 3, 1], party.Members.Select(member => member.Identity.Id.Value));
    }

    [Fact]
    public void MoveDownWrapsLastMemberToFront()
    {
        var party = CreateParty();
        party.Select(new(3));

        Assert.True(party.MoveCurrentDown());

        Assert.Equal([3, 1, 2], party.Members.Select(member => member.Identity.Id.Value));
    }

    [Fact]
    public void DropSelectsNeighborInsteadOfLeavingInvalidCurrent()
    {
        var party = CreateParty();
        party.Select(new(2));

        Assert.True(party.RemoveCurrent());

        Assert.Equal([1, 3], party.Members.Select(member => member.Identity.Id.Value));
        Assert.Equal(3, party.Current!.Identity.Id.Value);
    }

    [Fact]
    public void LastMemberCannotBeDropped()
    {
        var party = new Party([CreateCharacter(1)]);

        Assert.False(party.RemoveCurrent());
        Assert.Single(party.Members);
    }

    private static Party CreateParty() => new([CreateCharacter(1), CreateCharacter(2), CreateCharacter(3)]);

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
