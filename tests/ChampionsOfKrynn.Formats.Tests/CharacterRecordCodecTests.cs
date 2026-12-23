using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CharacterRecordCodecTests
{
    [Fact]
    public void ReadExposesFieldsAtSourceOffsets()
    {
        var data = CreateSample();
        var record = new CharacterRecordCodec().Read(data);

        Assert.Equal("Test character", record.Name.Value);
        Assert.Equal((sbyte)6, record.Race);
        Assert.Equal((sbyte)2, record.CharacterClass);
        Assert.Equal((ushort)25, record.Age);
        Assert.Equal(40, record.MaximumHitPoints);
        Assert.Equal(1, record.KnightOrder);
        Assert.Equal(23, record.CurrentHitPoints);
        Assert.Equal(123456, record.Experience);
        Assert.Equal(data[30], record.Memorized.Span[0]);
    }

    [Fact]
    public void RoundTripPreservesAllFourHundredNineBytes()
    {
        var data = CreateSample();
        var codec = new CharacterRecordCodec();

        var record = codec.Read(data);

        Assert.Equal(data, codec.Write(record));
    }

    [Fact]
    public void ReadRejectsTruncatedRecord()
    {
        var data = new byte[408];

        var error = Assert.Throws<EndOfStreamException>(() => new CharacterRecordCodec().Read(data));

        Assert.Contains("409 bytes", error.Message);
    }

    [Fact]
    public void ReadRejectsInvalidPascalNameLength()
    {
        var data = new byte[409];
        data[0] = 16;

        Assert.Throws<FormatException>(() => new CharacterRecordCodec().Read(data));
    }

    [Fact]
    public void ByteRangeAccessIsBounded()
    {
        var record = new CharacterRecordCodec().Read(CreateSample());

        Assert.Throws<ArgumentOutOfRangeException>(() => record.ReadBytes(408, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => record.ReadUInt16(408));
    }

    [Fact]
    public void MapperCreatesCharacterDomainState()
    {
        var record = new CharacterRecordCodec().Read(CreateSample());

        var character = new CharacterRecordMapper().ToDomain(record, new(9));

        Assert.Equal(9, character.Identity.Id.Value);
        Assert.Equal("Test character", character.Identity.Name);
        Assert.Equal(Race.Human, character.Identity.Race);
        Assert.Equal(CharacterClass.Fighter, character.Identity.CharacterClass);
        Assert.Equal(23, character.CurrentHitPoints);
        Assert.Equal(40, character.MaximumHitPoints);
        Assert.True(character.InPlay);
        Assert.Equal(1, character.Identity.KnightOrder);
        Assert.Equal(7, character.Progression.ClassLevels[2]);
        Assert.Equal(3, character.Appearance.IconHead);
        Assert.Equal(new MemorizedSpell(new(SpellKind.BlessCleric), true), character.Spells.Memorized[0]);
    }

    [Fact]
    public void MapperRoundTripPreservesUnmappedBytes()
    {
        var data = CreateSample();
        var codec = new CharacterRecordCodec();
        var mapper = new CharacterRecordMapper();
        var original = codec.Read(data);
        var character = mapper.ToDomain(original, new(1));

        var remapped = mapper.ToRecord(character, original);

        Assert.Equal(data, codec.Write(remapped));
    }

    [Fact]
    public void MapperRejectsMoneyOutsideLegacyWordRange()
    {
        var character = new Character(
            new(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            Money = new(ushort.MaxValue + 1L, 0, 0, 0, 0, 0, 0),
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new CharacterRecordMapper().ToRecord(character));
    }

    [Fact]
    public void MapperRoundTripsRuntimeCombatState()
    {
        var character = new Character(
            new(
                new(1),
                "Runtime state",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new()
            {
                BaseThac0 = 18,
                MovementBase = 12,
                BaseArmorClass = 10,
                DualClassThreshold = 4,
            },
        };
        character.Progression.SetClassLevel(0, 5);
        character.Progression.SetEarlierClassLevel(1, 3);
        character.Runtime.LevelUndead = 2;
        character.Runtime.SetThiefSkill(3, 80);
        character.Runtime.SetUnarmedProfile(0, 2, 8, -1);
        character.Runtime.SetCurrentProfile(1, 3, 1, 10, 2);
        character.Runtime.AdjustedThac0 = 17;
        character.Runtime.Attacks = 0;
        character.Runtime.FrontArmorClass = 0;
        character.Runtime.RearArmorClass = -5;
        character.Runtime.CurrentMovement = 9;
        character.Runtime.Encumbrance = 300;
        character.Runtime.AttackLevel = 4;
        character.Progression.ExceptionalStrength = 75;
        character.Progression.LevelBucket = 2;
        character.SpellSlots.Set(1, 3, 2);
        var mapper = new CharacterRecordMapper();

        var encoded = mapper.ToRecord(character);
        Assert.Equal(50, encoded.BaseArmorClass);
        Assert.Equal(60, encoded.FrontArmorClass);
        Assert.Equal(65, encoded.RearArmorClass);
        var codec = new CharacterRecordCodec();
        var loaded = mapper.ToDomain(
            codec.Read(codec.Write(encoded)),
            new(2));

        Assert.True(loaded.Progression.EarlierClassActive);
        Assert.Equal(3, loaded.Progression.EarlierClassLevels[1]);
        Assert.Equal(2, loaded.Runtime.LevelUndead);
        Assert.Equal(80, loaded.Runtime.ThiefSkills[3]);
        Assert.Equal(-1, loaded.Runtime.UnarmedModifiers[0]);
        Assert.Equal(3, loaded.Runtime.CurrentAttacks[1]);
        Assert.Equal(10, loaded.Runtime.CurrentDice[1]);
        Assert.Equal(10, loaded.Progression.BaseArmorClass);
        Assert.Equal(0, loaded.Runtime.FrontArmorClass);
        Assert.Equal(-5, loaded.Runtime.RearArmorClass);
        Assert.Equal(300, loaded.Runtime.Encumbrance);
        Assert.Equal(4, loaded.Runtime.AttackLevel);
        Assert.Equal<byte?>(0, loaded.Runtime.Attacks);
        Assert.Equal(75, loaded.Progression.ExceptionalStrength);
        Assert.Equal(2, loaded.Progression.LevelBucket);
        Assert.Equal(2, loaded.SpellSlots.Get(1, 3));
    }

    [Theory]
    [InlineData(1, CharacterClass.Druid)]
    [InlineData(11, CharacterClass.ClericMage)]
    [InlineData(12, CharacterClass.ClericThief)]
    [InlineData(13, CharacterClass.FighterMage)]
    public void MapsAllDocumentedClassValues(
        byte raw,
        CharacterClass expected)
    {
        var data = CreateSample();
        data[91] = raw;

        var character = new CharacterRecordMapper().ToDomain(
            new CharacterRecordCodec().Read(data),
            new(1));

        Assert.Equal(expected, character.Identity.CharacterClass);
    }

    [Fact]
    public void MapperRoundTripsOutOfPlayState()
    {
        var data = CreateSample();
        data[393] = 0;
        var codec = new CharacterRecordCodec();
        var mapper = new CharacterRecordMapper();

        var character = mapper.ToDomain(
            codec.Read(data),
            new(1));

        Assert.False(character.InPlay);
        Assert.Equal(0, mapper.ToRecord(character).InPlay);
    }

    private static byte[] CreateSample()
    {
        var data = new byte[CharacterRecordCodec.SerializedLength];
        PascalString15.Create("Test character").WriteTo(data);
        data[90] = 6;
        data[91] = 2;
        data[92] = 1;
        data[93] = 4;
        data[94] = 2;
        data[96] = 25;
        data[98] = 40;
        data[30] = 0x81;
        data[207] = 2;
        data[213] = 12;
        data[214] = 5;
        data[215] = 3;
        data[216] = 1;
        data[217] = 4;
        data[231] = 0x83;
        data[249] = 1;
        data[250] = 3;
        data[251] = 7;
        data[265] = 0;
        data[266] = 1;
        data[275] = 50;
        data[276] = 1;
        data[277] = 12;
        data[283] = 6;
        data[304] = 0x20;
        data[305] = 0x03;
        data[306] = 4;
        data[309] = 3;
        data[310] = 2;
        data[311] = 4;
        data[312] = 1;
        data[319] = 8;
        data[392] = 0;
        data[393] = 1;
        data[278] = 0x40;
        data[279] = 0xE2;
        data[280] = 0x01;
        data[281] = 0;
        data[407] = 23;
        for (var offset = 0; offset < data.Length; offset++)
        {
            if (offset is > 15 and < 409 and not 30 and not 90 and not 91 and not 92 and not 96
                and not 93 and not 94 and not 98 and not 207 and not 213 and not 214 and not 215
                and not 216 and not 217 and not 231 and not 249 and not 250 and not 251 and not 265
                and not 266 and not 275 and not 276 and not 277 and not 278 and not 279 and not 280
                and not 281 and not 283 and not 304 and not 305 and not 306 and not 309 and not 310
                and not 311 and not 312 and not 319 and not 392 and not 393 and not 407
                and not (>= 99 and <= 205))
            {
                data[offset] = (byte)(offset & 0xFF);
            }
        }

        data[96] = 25;
        data[97] = 0;
        return data;
    }
}
