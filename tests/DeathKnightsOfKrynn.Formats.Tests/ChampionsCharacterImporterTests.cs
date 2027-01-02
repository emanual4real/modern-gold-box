using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Import;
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
        AssertValue.Equal(new Money(5, 6, 7), imported.Money);
        AssertValue.Equal(new MemorizedSpell(57, 3, true), Assert.Single(imported.Spells!.Memorized));
        Assert.Equal([3, 107], KnownSpells(imported.Spells));
        Assert.Equal([1, 2, 3, 4, 5, 0, 0, 0], imported.Spells.Slots[0]);
        AssertValue.Equal(new Effect(1, 10, 2, 1), Assert.Single(imported.Effects));
    }

    // PORT DEFECT (user decision, 2026-12-22): saveload.pas (DKK), lines
    // 466-470 and 523-546 copy spell and effect ids unchanged. The port
    // translates through the shared list, so a spell keeps its meaning.
    [Fact]
    public void SpellsKeepTheirMeaningThroughTheSharedList()
    {
        var source = Source();
        source = source with
        {
            Spells = new(
                0,
                [new(0, "Restoration", false), new(1, "CureLightWounds", true)],
                ["Restoration", "CureLightWounds", "Curse"]),
        };

        var result = importer.ImportCharacter(source);

        // CoK's Restoration is spell 56 there and 17 in DKK, where 56 is
        // Death Spell; CoK's Curse (2) has no DKK number (DKK's 2 is
        // Barkskin).
        Assert.Equal([3, 17], KnownSpells(result.Character.Spells!));
        AssertValue.Equal(
            [new MemorizedSpell(0, 17, false), new MemorizedSpell(1, 3, true)],
            result.Character.Spells.Memorized);
        Assert.Contains("Spell dropped: Curse is not in the new game.", result.Changes);
    }

    [Fact]
    public void EffectsKeepTheirMeaningAndCoKOnlyOnesAreDropped()
    {
        var source = Source() with
        {
            Effects =
            [
                new("Bless", 5, 1, 0),
                new("Curse", 6, 1, 0),
                new("ProtectionFromGood", 7, 1, 0),
                new("Feebleminded", 8, 1, 0),
            ],
        };

        var result = importer.ImportCharacter(source);

        // CoK's Curse is effect 2 there; DKK's 2 is stun on hit, so it is
        // not copied. CoK's Feeblemind (68) is the shared Feebleminded,
        // which is DKK's 61.
        AssertValue.Equal(
            [new Effect(1, 5, 1, 0), new Effect(61, 8, 1, 0)],
            result.Character.Effects);
        Assert.Contains("Effect dropped: Curse is not in the new game.", result.Changes);
        Assert.Equal(2, result.Changes.Count(change => change.StartsWith("Effect dropped")));
    }

    [Fact]
    public void ADroppedScrollSpellLeavesAnEmptySlot()
    {
        var scroll = new KrynnItemSave(
            "Scroll", 43, 1, 0, false, 0, false, 10, 1, 100, 1, 2, 3,
            new(null, [new("Curse", true), new("Restoration", true), new("CureLightWounds", false)]));

        var result = importer.ImportCharacter(Source(items: [scroll]));

        AssertValue.Equal(
            [new ScrollSpell(0, false), new ScrollSpell(17, true), new ScrollSpell(3, false)],
            Assert.Single(result.Character.Items).ScrollSpells);
        Assert.Contains("Spell dropped: Curse is not in the new game.", result.Changes);
    }

    // saveload.pas (DKK), lines 473-520.
    // docs/dev/krynn/dkk/unified-ids.md: CoK's Restoration (56) is 17; its ring of fire resistance (effect 61) and unnamed item spell
    // 60 are not in DKK. viewchar.pas (DKK) 590-597 and 776-778 say which list the byte is from.
    [Theory]
    [InlineData(56, 0, 17, 0, false)] // a usable item casting Restoration
    [InlineData(56 | 0x80, 0, 17 | 0x80, 0, false)]
    [InlineData(60, 0, 0, 0, true)] // a spell DKK does not have
    [InlineData(48, 0x80, 70, 0x80, false)] // a worn item: the burning effect
    [InlineData(61, 0x80, 0, 0, true)] // a worn item: the ring of fire resistance
    [InlineData(2, 0x85, 2, 0x85, false)] // a strength value, not a number to translate
    [InlineData(0x21, 0x84, 0x21, 0x84, false)] // an alignment mask
    public void TranslatesAnItemsPower(int effect, int special, int expectedEffect, int expectedSpecial, bool lost)
    {
        var item = Item(43) with { Variant = new(new(4, (byte)effect, (byte)special), null) };

        var result = importer.ImportCharacter(Source(items: [item]));

        var imported = Assert.Single(result.Character.Items);
        Assert.Equal((expectedEffect, expectedSpecial), ((int)imported.Effect, (int)imported.Special));
        Assert.Equal(lost, result.Changes.Contains("Item 43 loses its power, which is not in the new game."));
    }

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
            new(0, [new(57, "CureLightWounds", true)], ["CureLightWounds", "BurningHandsGift"]),
            Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[] { 1, 2, 3, 4, 5 }).ToArray(),
            new(0, 0, 0, 0, 5, 6, 7),
            new(0, 0, 3, 40, 3, 0, 0, 12, 10, true, 31, 1000, 15, 9, new sbyte[8]),
            new(1, 0, 0, 1, 0, new byte[6]),
            new(new byte[5], 0),
            new(
                0, 0, 0, 2, 0,
                [new(1, 2, 0), new(0, 0, 0)],
                [new(1, 1, 2, 0), new(0, 0, 0, 0)],
                1, 0, 0, 0, 0, 0, 0, 0, 0, 40, 10, 8, 12, new byte[8]),
            items ?? [],
            [new("Bless", 10, 2, 1)]);

    private static int[] KnownSpells(SpellBlock block) =>
        [.. block.Known.Select((flag, index) => flag != 0 ? index + 1 : 0).Where(spell => spell != 0)];
}
