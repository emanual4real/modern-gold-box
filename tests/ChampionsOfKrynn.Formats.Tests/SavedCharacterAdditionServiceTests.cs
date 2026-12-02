using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.App;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class SavedCharacterAdditionServiceTests
{
    [Fact]
    public void AddsSavedCharacterWithNewIdAndSelectsIt()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var existing = CreateCharacter(1, "Existing");
            var saved = CreateCharacter(99, "Saved", creatureId: 7);
            saved.AddItem(new(
                new(8),
                "Saved item",
                KnownItemTypes.Hoopak,
                new StandardItemData(0, new(0), 0)));
            new CharacterSaveWriter().Write(
                saved,
                Path.Combine(directory, "saved"));
            var party = new Party([existing]);

            var result = CreateService().AddToParty(
                party,
                directory,
                "saved");

            Assert.Equal(PartyAdditionFailure.None, result);
            Assert.Equal(2, party.Members.Count);
            Assert.Same(party.Members[1], party.Current);
            Assert.Equal("Saved", party.Current!.Identity.Name);
            Assert.Equal(2, party.Current.Identity.Id.Value);
            Assert.Equal(1, Assert.Single(party.Current.Inventory).Id.Value);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsDuplicateWithoutChangingParty()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var existing = CreateCharacter(1, "Same", creatureId: 7);
            new CharacterSaveWriter().Write(
                CreateCharacter(99, "Same", creatureId: 7),
                Path.Combine(directory, "duplicate"));
            var party = new Party([existing]);

            var result = CreateService().AddToParty(
                party,
                directory,
                "duplicate");

            Assert.Equal(PartyAdditionFailure.Duplicate, result);
            Assert.Same(existing, Assert.Single(party.Members));
            Assert.Same(existing, party.Current);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RecalculatesNpcClassStatsWhenAdded()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var saved = CreateCharacter(
                99,
                "Saved ally",
                creatureId: 7,
                npc: 0x80);
            saved.Progression.SetClassLevel(
                (int)CharacterClass.Fighter,
                1);
            new CharacterSaveWriter().Write(
                saved,
                Path.Combine(directory, "ally"));
            var party = new Party([CreateCharacter(1, "Existing")]);

            var result = CreateService().AddToParty(
                party,
                directory,
                "ally");

            Assert.Equal(PartyAdditionFailure.None, result);
            Assert.Equal(0x08, party.Current!.Runtime.ClassMask);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void EnforcesThePartyModelCapacity()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            new CharacterSaveWriter().Write(
                CreateCharacter(99, "Saved"),
                Path.Combine(directory, "saved"));
            var members = Enumerable.Range(1, 8)
                .Select(id => CreateCharacter(
                    id,
                    $"Member {id}",
                    npc: id > 5 ? (byte)0x80 : (byte)0))
                .ToArray();
            var party = new Party(members);

            var result = CreateService().AddToParty(
                party,
                directory,
                "saved");

            Assert.Equal(PartyAdditionFailure.PartyLimit, result);
            Assert.Equal(8, party.Members.Count);
            Assert.Same(members[0], party.Current);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SavedCharacterAdditionService CreateService() =>
        new(new CharacterSaveReader(), new CharacterDerivedStatCalculator());

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"cok-add-character-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static Character CreateCharacter(
        int id,
        string name,
        byte creatureId = 0,
        byte npc = 0)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0)
            {
                CreatureId = creatureId,
            },
            new(),
            new());
        character.Identity.SetNpc(npc);
        return character;
    }
}
