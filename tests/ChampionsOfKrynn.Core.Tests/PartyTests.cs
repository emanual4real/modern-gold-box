using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PartyTests
{
    [Fact]
    public void SelectPreviousAndNextWrapWithoutReordering()
    {
        var party = CreateParty();

        Assert.True(party.SelectPrevious());
        Assert.Equal(3, party.Current!.Identity.Id.Value);
        Assert.True(party.SelectNext());
        Assert.Equal(1, party.Current!.Identity.Id.Value);
        Assert.Equal(
            [1, 2, 3],
            party.Members.Select(member => member.Identity.Id.Value));
    }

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

    [Fact]
    public void RemoveCreatureAllowsEmptyPartyAndSelectsPredecessor()
    {
        var party = CreateParty();
        party.Select(new(3));

        Assert.True(party.RemoveCurrentCreature());
        Assert.Equal(2, party.Current!.Identity.Id.Value);

        party.RemoveCurrentCreature();
        Assert.Equal(1, party.Current!.Identity.Id.Value);

        party.RemoveCurrentCreature();
        Assert.Empty(party.Members);
        Assert.Null(party.Current);
    }

    [Fact]
    public void RemoveCreatureAtHeadSelectsNextMember()
    {
        var party = CreateParty();

        party.RemoveCurrentCreature();

        Assert.Equal(2, party.Current!.Identity.Id.Value);
    }

    [Fact]
    public void SelectsByLegacyIndexAndDestroysMatchingItems()
    {
        var first = CreateCharacter(1);
        first.AddItem(new(
            new(1),
            "First item",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        var second = CreateCharacter(2);
        var party = new Party([first, second]);

        Assert.True(party.TrySelectIndex(1));
        Assert.Same(second, party.Current);
        Assert.True(party.HasItem(KnownItemTypes.Hoopak));
        Assert.Equal(1, party.DestroyItems(KnownItemTypes.Hoopak));
        Assert.Empty(first.Inventory);
    }

    [Fact]
    public void ComputesSourceBiasedStrengthAndRangerPresence()
    {
        var ranger = CreateCharacter(1, CharacterClass.ClericRanger);
        ranger.CurrentHitPoints = 20;
        ranger.Runtime.FrontArmorClass = -5;
        ranger.Runtime.AdjustedThac0 = 44;
        ranger.Progression.SetClassLevel(0, 3);
        ranger.Progression.SetClassLevel(5, 2);
        ranger.Progression.SetEarlierClassLevel(0, 1);
        var party = new Party([ranger]);

        Assert.True(party.HasRanger());
        Assert.Equal(10, party.Strength());
    }

    [Fact]
    public void AwardsExperienceDividedByClassCount()
    {
        var character = CreateCharacter(1);
        character.Progression.SetClassLevel(0, 2);
        character.Progression.SetClassLevel(5, 1);
        var party = new Party([character]);

        party.AwardExperience(100, partyWide: false);

        Assert.Equal(50, character.Progression.Experience);
    }

    [Fact]
    public void HasClassCountsActiveFormerClassOnly()
    {
        var character = CreateCharacter(1);
        character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Thief,
            3);
        character.Progression.SetClassLevel(2, 5);
        character.Progression.DualClassThreshold = 4;
        var party = new Party([character]);

        Assert.True(party.HasClass((int)CharacterClass.Thief));
        character.Progression.SetClassLevel(2, 4);
        Assert.False(party.HasClass((int)CharacterClass.Thief));
    }

    [Fact]
    public void MovementExtremesDoubleHasteAndHalveSlow()
    {
        // eclmenu.pas:MoveExtremes, lines 1101-1120.
        var party = CreateParty();
        party.Members[0].Runtime.CurrentMovement = 12;
        party.Members[1].Runtime.CurrentMovement = 9;
        party.Members[1].AddEffect(new(KnownEffectIds.Hasted, 0, 1, 0));
        party.Members[2].Runtime.CurrentMovement = 9;
        party.Members[2].AddEffect(new(KnownEffectIds.Slowed, 0, 1, 0));

        Assert.Equal(((byte)18, (byte)4), party.MovementExtremes());
    }

    [Fact]
    public void MovementExtremesPreferHasteAndSeedFromFirstUnadjusted()
    {
        // Lines 1108-1109 seed both extremes with the first member's
        // movement before Haste (line 1112) is applied; Haste wins over Slow.
        var party = new Party([CreateCharacter(1)]);
        party.Members[0].Runtime.CurrentMovement = 6;
        party.Members[0].AddEffect(new(KnownEffectIds.Hasted, 0, 1, 0));
        party.Members[0].AddEffect(new(KnownEffectIds.Slowed, 0, 1, 0));

        Assert.Equal(((byte)12, (byte)6), party.MovementExtremes());
    }

    [Fact]
    public void SizeWordCountsAddsAndRemovals()
    {
        // saveload.pas:LoadGame, lines 676-683, and AddCharToParty, line
        // 620: a loaded party's word is its member count, and each add
        // raises it. chargen.pas:RemoveCreature, lines 1256 and 1264, and
        // camp.pas:CampDropMenu, line 848, lower it.
        var party = CreateParty();
        Assert.Equal(3, party.SizeWord);

        party.Add(CreateCharacter(4));
        Assert.Equal(4, party.SizeWord);

        party.RemoveCurrentCreature();
        Assert.Equal(3, party.SizeWord);

        party.RemoveCurrentCreature(suppressSizeDecrement: true);
        Assert.Equal(3, party.SizeWord);

        party.RemoveCurrent();
        Assert.Equal(2, party.SizeWord);
    }

    [Fact]
    public void SizeWordIsACounterThatWraps()
    {
        // postcbt.pas, lines 234, 244 and 545 lower it once per removed
        // member, from whatever it holds; Word arithmetic wraps at 0.
        var party = CreateParty();
        party.SizeWord = 1;

        party.RemoveWhere(_ => true);

        Assert.Equal(0xFFFE, party.SizeWord);
    }

    private static Party CreateParty() => new([CreateCharacter(1), CreateCharacter(2), CreateCharacter(3)]);

    private static Character CreateCharacter(
        int id,
        CharacterClass characterClass = CharacterClass.Fighter) =>
        new(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, characterClass, 0, 0),
            new(),
            new());
}
