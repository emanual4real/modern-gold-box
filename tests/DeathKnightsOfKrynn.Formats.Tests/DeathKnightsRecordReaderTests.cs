using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Characters;
using ModernGoldBox.Formats;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Offsets are the running sum of the field sizes of types.pas:TCharacter
// (lines 132-210), TSpellBlock (111-118), TEffect (121-129) and TItem (87-104)
// in Turbo Pascal's packed layout; the whole record is 216 bytes, the size of
// every entry of MON1CHA.DAX.
public sealed class DeathKnightsRecordReaderTests
{
    [Fact]
    public void ReadsTheFieldsOfACharacterRecord()
    {
        var record = new byte[216];
        Text(record, 0, 15, "DREAD WOLF");
        record[16] = 12; record[17] = 13;           // stats[0].base, current
        record[30] = 0xFE;                          // spellPrep -2
        record[31] = 57;                            // thac0Base
        record[32] = 7;                             // race Monster
        record[33] = 13;                            // class FighterMage
        record[38] = 0x34; record[39] = 0x12;       // age
        record[40] = 88;                            // maxHitPoints
        record[63] = 0xE8; record[64] = 0x03;       // coins steel 1000
        record[69 + 2] = 12;                        // classLevels[Fighter]
        record[95] = 55;                            // baseArmorClass -> AC 5
        record[98] = 0x58; record[99] = 0x11;       // experience 4440
        record[109] = 0x94; record[110] = 0x11;     // xpAward 4500
        record[199] = 0;                            // status Okay
        record[200] = 1;                            // enabled
        record[201] = 1;                            // side ENEMY
        record[204] = 62;                           // armorClass -2
        record[214] = 70;                           // hitPoints

        var character = DeathKnightsRecordReader.ReadCharacter(record, [], [], []);

        Assert.Equal("DREAD WOLF", character.Identity.Name);
        Assert.Equal(Race.Monster, character.Identity.Race);
        Assert.Equal(CharacterClass.FighterMage, character.Identity.CharacterClass);
        Assert.Equal(0x1234, character.Identity.Age);
        AssertValue.Equal(new AbilityScore(12, 13), character.Abilities[0]);
        Assert.Equal(-2, character.SpellPreparation);
        Assert.Equal(57, character.Combat.BaseThac0);
        Assert.Equal(88, character.HitPoints.Maximum);
        Assert.Equal(70, character.HitPoints.Current);
        Assert.Equal(1000, character.Money.Steel);
        Assert.Equal(12, character.Progression.ClassLevels[(int)CharacterClass.Fighter]);
        Assert.Equal(5, character.Combat.BaseArmorClass);
        Assert.Equal(-2, character.Combat.FrontArmorClass);
        Assert.Equal(0x1158, character.Progression.Experience);
        Assert.Equal(0x1194, character.Progression.ExperienceAward);
        Assert.True(character.Enabled);
        Assert.Equal(1, character.Combat.Side);
        Assert.Null(character.Spells);
        Assert.Empty(character.Items);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void ANameLongerThanItsFieldIsCut()
    {
        var record = new byte[216];
        record[0] = 200;

        var character = DeathKnightsRecordReader.ReadCharacter(record, [], [], []);

        Assert.Equal(15, character.Identity.Name.Length);
    }

    [Fact]
    public void ReadsASpellBlock()
    {
        var block = new byte[220];
        block[3] = 12;                 // memorized slot 3: spell 12
        block[9] = 0x80 | 5;           // slot 9: spell 5, waiting for a rest
        block[74 + 0] = 1;             // known[1]
        block[74 + 113] = 1;           // known[114]
        block[74 + 114 + 1 * 8 + 2] = 4;   // slots[1, 3]

        var spells = DeathKnightsRecordReader.ReadSpellBlock(block);

        AssertValue.Equal([new MemorizedSpell(3, 12, false), new MemorizedSpell(9, 5, true)], spells.Memorized);
        Assert.Equal(114, spells.Known.Count);
        Assert.Equal([1, 114], spells.Known.Select((flag, index) => flag != 0 ? index + 1 : 0).Where(spell => spell != 0));
        Assert.Equal(4, spells.Slots[1][2]);
        Assert.Equal(4, spells.Slots.Count);
    }

    [Fact]
    public void ReadsEffectsInFileOrder()
    {
        byte[] effects =
        [
            9, 0x2C, 0x01, 3, 1, 0, 0, 0, 0,
            20, 0, 0, 1, 0, 0, 0, 0, 0,
        ];

        var character = DeathKnightsRecordReader.ReadCharacter(new byte[216], [], effects, []);

        AssertValue.Equal([new Effect(9, 300, 3, 1), new Effect(20, 0, 1, 0)], character.Effects);
    }

    [Fact]
    public void ReadsAnItemAndAScroll()
    {
        var weapon = new byte[63];
        Text(weapon, 0, 40, "SWORD");
        weapon[46] = 36;                              // itemType
        weapon[47] = 0; weapon[48] = 47; weapon[49] = 36;
        weapon[50] = 2;                               // plus
        weapon[52] = 1;                               // equipped
        weapon[54] = 1;                               // cursed
        weapon[55] = 0xC2; weapon[56] = 0x01;         // weight 450
        weapon[58] = 0x88; weapon[59] = 0x13;         // value 5000
        weapon[60] = 3; weapon[61] = 4; weapon[62] = 5;
        var scroll = new byte[63];
        scroll[46] = 39;
        scroll[60] = 7; scroll[61] = 0x80 | 9; scroll[62] = 0;

        var character = DeathKnightsRecordReader.ReadCharacter(new byte[216], [], [], [.. weapon, .. scroll]);

        var sword = character.Items[0];
        Assert.Equal("SWORD", sword.Name);
        Assert.Equal(36, sword.Type);
        Assert.Equal(new byte[] { 0, 47, 36 }, sword.NameIds);
        Assert.Equal(2, sword.Plus);
        Assert.True(sword.Equipped);
        Assert.True(sword.Cursed);
        Assert.Equal(450, sword.Weight);
        Assert.Equal(5000, sword.Value);
        Assert.Equal((3, 4, 5), (sword.Charges, sword.Effect, sword.Special));
        Assert.Null(sword.ScrollSpells);
        AssertValue.Equal(
            [new ScrollSpell(7, false), new ScrollSpell(9, true), new ScrollSpell(0, false)],
            character.Items[1].ScrollSpells);
    }

    [Theory]
    [InlineData(215, 0, 0, 0)]
    [InlineData(216, 219, 0, 0)]
    [InlineData(216, 0, 8, 0)]
    [InlineData(216, 0, 0, 62)]
    public void RejectsRecordsThatAreTooShortOrEndInHalfARecord(int character, int spells, int effects, int items)
    {
        Assert.Throws<InvalidDataException>(() => DeathKnightsRecordReader.ReadCharacter(
            new byte[character], spells == 0 ? [] : new byte[spells], new byte[effects], new byte[items]));
    }

    [Fact]
    public void ALibraryJoinsTheFourArchivesOfAMonster()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["MON1CHA.DAX"] = Archive(7, Name("WRAITH")),
            ["MON1WIZ.DAX"] = Archive(7, new byte[220]),
            ["MON1SPC.DAX"] = Archive(7, new byte[9]),
            ["MON1ITM.DAX"] = Archive(1, new byte[63]),
        };
        var library = new MonsterLibrary(name => files[name]);

        var wraith = library.Load(7);

        Assert.Equal("WRAITH", wraith.Identity.Name);
        Assert.NotNull(wraith.Spells);
        Assert.Single(wraith.Effects);
        Assert.Empty(wraith.Items);
        Assert.Throws<KeyNotFoundException>(() => library.Load(8));
    }

    private static byte[] Name(string name)
    {
        var record = new byte[216];
        Text(record, 0, 15, name);
        return record;
    }

    private static void Text(byte[] bytes, int at, int capacity, string text)
    {
        bytes[at] = (byte)Math.Min(text.Length, capacity);
        for (var i = 0; i < text.Length && i < capacity; i++)
        {
            bytes[at + 1 + i] = (byte)text[i];
        }
    }

    // One entry stored with no compression: a directory (id, offset, sizes) then the data.
    private static byte[] Archive(byte id, byte[] data)
    {
        var rle = new List<byte>();
        foreach (var chunk in data.Chunk(127))
        {
            rle.Add((byte)(chunk.Length - 1));
            rle.AddRange(chunk);
        }
        return
        [
            9, 0,
            id, 0, 0, 0, 0,
            (byte)data.Length, (byte)(data.Length >> 8),
            (byte)rle.Count, (byte)(rle.Count >> 8),
            .. rle,
        ];
    }
}
