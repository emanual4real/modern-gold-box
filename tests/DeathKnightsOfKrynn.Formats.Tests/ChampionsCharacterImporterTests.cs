using System.Text;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Characters;
using DeathKnightsOfKrynn.Formats.Import;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class ChampionsCharacterImporterTests
{
    private readonly ChampionsCharacterImporter importer = new();

    // saveload.pas (DKK), lines 446-470.
    [Fact]
    public void MovesTheRecordFieldsAsTheSourceDoes()
    {
        var imported = importer.ImportCharacter(Source()).Character;

        Assert.Equal("Tas", imported.Identity.Name);
        Assert.Equal(3, imported.Identity.CureAbility);
        Assert.Equal(31, imported.HitPoints.BaseMaximum);
        Assert.Equal(9, imported.HitPoints.Rolled);
        Assert.Equal(new Money(5, 6, 7), imported.Money);
        Assert.Equal(new MemorizedSpell(57, 3, true), Assert.Single(imported.Spells!.Memorized));
        Assert.Equal([3, 107], imported.Spells.Known);
        Assert.Equal([1, 2, 3, 4, 5, 0, 0, 0], imported.Spells.Slots[0]);
        Assert.Equal(new Effect(9, 10, 2, 1), Assert.Single(imported.Effects));
    }

    // saveload.pas (DKK), lines 473-520.
    [Fact]
    public void AppliesAgeCapAndItemListAndReportsThem()
    {
        var result = importer.ImportCharacter(Source(age: 200, items: [Item(42), Item(43)]));

        Assert.Equal(70, result.Character.Identity.Age);
        Assert.Equal(43, Assert.Single(result.Character.Items).Type);
        Assert.Contains("Age changed from 200 to 70.", result.Changes);
        Assert.Contains("Item dropped: Item 42.", result.Changes);
    }

    // saveload.pas (DKK), lines 461-463.
    [Fact]
    public void AFighterGetsNoSpellBlock()
    {
        var result = importer.ImportCharacter(Source(characterClass: "Fighter"));

        Assert.Null(result.Character.Spells);
    }

    // saveload.pas (DKK), line 163 onwards: npc above $7F is not listed.
    [Fact]
    public void ARosterNpcIsRefused()
    {
        Assert.Throws<InvalidDataException>(() => importer.ImportCharacter(Source(npc: 0x80)));
    }

    // User decision, 2026-12-21: NPCs stay behind, as saveload.pas (DKK),
    // lines 785-801, means them to. $B3 is a player character
    // (includes/c_npc.pas). Lines 766-770: the funds word at zone 0 $266.
    [Fact]
    public void APartyImportLeavesNpcsBehindAndReadsTheFunds()
    {
        var zone0 = new byte[2048];
        zone0[0x266] = 0x34;
        zone0[0x267] = 0x12;
        var save = new KrynnSaveFile(
            new(1, new(0, 0, 0, 0, 0), 0, [], 0, true, true, [], zone0, [], []),
            new(1, 0, 0,
            [
                new(1, Source(name: "Player")),
                new(2, Source(name: "Guest", npc: 0x80)),
                new(3, Source(name: "Charmed", npc: 0xB3)),
            ]));

        var party = importer.ImportParty(save);

        Assert.Equal(0x1234, party.VaultFunds);
        Assert.Equal(["Guest"], party.LeftBehind);
        Assert.Equal(["Player", "Charmed"], party.Members.Select(m => m.Character.Identity.Name));
        Assert.All(party.Members, m => Assert.Equal(0, m.Character.Identity.Npc));
    }

    [Fact]
    public void TheCharacterFileRoundTripsAndRefusesAnotherGame()
    {
        var codec = new DeathKnightsCharacterFileCodec();
        var character = importer.ImportCharacter(Source(items: [Item(43)])).Character;

        var data = codec.Write(character);

        Assert.Equal(data, codec.Write(codec.Read(data)));
        var other = Encoding.UTF8.GetString(data)
            .Replace("death-knights-of-krynn", "champions-of-krynn");
        Assert.Throws<InvalidDataException>(() => codec.Read(Encoding.UTF8.GetBytes(other)));
    }

    [Fact]
    public void AFileWithoutAFieldIsRefused()
    {
        var data = """
            {"format":"modern-gold-box.character","version":1,"game":"death-knights-of-krynn"}
            """;

        Assert.Throws<InvalidDataException>(() =>
            new DeathKnightsCharacterFileCodec().Read(Encoding.UTF8.GetBytes(data)));
    }

    private static KrynnItemSave Item(byte type) =>
        new($"Item {type}", type, 1, 0, false, 0, false, 10, 1, 100, 1, 2, 3, new(new(4, 5, 6), null));

    internal static KrynnCharacterSave Source(
        string characterClass = "Cleric",
        ushort age = 30,
        byte npc = 0,
        KrynnItemSave[]? items = null,
        string name = "Tas") =>
        new(
            new(name, "Kender", characterClass, 0, 0, 0, 0, 0, age, npc, 1, 0),
            "Okay",
            true,
            20,
            25,
            new[] { "Strength", "Intelligence", "Wisdom", "Dexterity", "Constitution", "Charisma" }
                .Select(name => new KrynnAbilitySave(name, 12, 12))
                .ToArray(),
            new(0, [new(57, 3, true)], [3, 107]),
            Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[] { 1, 2, 3, 4, 5 }).ToArray(),
            new(0, 0, 0, 0, 5, 6, 7),
            new(0, 0, 3, 40, 3, 0, 0, 0, 12, 10, true, 31, 1000, 15, 9, new sbyte[8], new sbyte[8]),
            new(1, 0, 0, 1, 0, new byte[6]),
            new(new byte[5], 0),
            new(
                0, 0, 0, 2, 0,
                [new(1, 2, 0), new(0, 0, 0)],
                [new(1, 1, 2, 0), new(0, 0, 0, 0)],
                1, 0, 0, 0, 0, 0, 0, 0, 0, 40, 10, 8, 12, new byte[8]),
            items ?? [],
            [new(9, 10, 2, 1)]);
}
