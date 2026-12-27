using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PartyAdditionPolicyTests
{
    [Fact]
    public void DuplicateUsesNameAndCreatureId()
    {
        var first = CreateCharacter(1, creatureId: 7);
        var duplicate = CreateCharacter(
            2,
            creatureId: 7,
            name: first.Identity.Name);

        Assert.Equal(
            PartyAdditionFailure.Duplicate,
            PartyAdditionPolicy.Check(new([first]), duplicate));
    }

    [Theory]
    [InlineData(7, PartyAdditionFailure.None)]
    [InlineData(8, PartyAdditionFailure.PartyLimit)]
    public void BoundsAnNpcByThePartySizeWord(
        ushort sizeWord,
        PartyAdditionFailure expected)
    {
        // chargen.pas:AddCharacterMenu, line 1218: an NPC joins while
        // zone1^.partySize is below 8, whatever the member count.
        var party = new Party([CreateCharacter(1)]) { SizeWord = sizeWord };

        Assert.Equal(
            expected,
            PartyAdditionPolicy.Check(party, CreateCharacter(2, npc: 0x80)));
    }

    [Fact]
    public void EnforcesSixPlayersButEightTotalMembers()
    {
        var party = new Party(
            Enumerable.Range(1, 6).Select(id =>
                CreateCharacter(id)));
        var npc = CreateCharacter(7, npc: 0x80);

        Assert.Equal(
            PartyAdditionFailure.PlayerLimit,
            PartyAdditionPolicy.Check(party, CreateCharacter(7)));
        Assert.Equal(
            PartyAdditionFailure.None,
            PartyAdditionPolicy.Check(party, npc));

        party.Add(CreateCharacter(7, npc: 0x80));
        party.Add(CreateCharacter(8, npc: 0x80));
        Assert.Equal(
            PartyAdditionFailure.PartyLimit,
            PartyAdditionPolicy.Check(
                party,
                CreateCharacter(9, npc: 0x80)));
    }

    [Fact]
    public void EnforcesRangerAndAlignmentCompatibility()
    {
        var rangers = new Party(
            Enumerable.Range(1, 3).Select(id =>
                CreateCharacter(id, classIndex: 4)));
        var paladinParty = new Party(
            [CreateCharacter(1, classIndex: 3)]);
        var evilParty = new Party(
            [CreateCharacter(1, alignment: -1)]);

        Assert.Equal(
            PartyAdditionFailure.RangerLimit,
            PartyAdditionPolicy.Check(
                rangers,
                CreateCharacter(4, classIndex: 4)));
        Assert.Equal(
            PartyAdditionFailure.PaladinWithEvil,
            PartyAdditionPolicy.Check(
                evilParty,
                CreateCharacter(2, classIndex: 3)));
        Assert.Equal(
            PartyAdditionFailure.EvilWithPaladin,
            PartyAdditionPolicy.Check(
                paladinParty,
                CreateCharacter(2, alignment: -1)));
    }

    private static Character CreateCharacter(
        int id,
        byte npc = 0,
        byte creatureId = 0,
        string? name = null,
        sbyte alignment = 0,
        int? classIndex = null)
    {
        var character = new Character(
            new(
                new(id),
                name ?? $"Character {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                alignment)
            {
                CreatureId = creatureId,
            },
            new(),
            new());
        character.Identity.SetNpc(npc);
        if (classIndex is not null)
        {
            character.Progression.SetClassLevel(
                classIndex.Value,
                1);
        }

        return character;
    }
}
