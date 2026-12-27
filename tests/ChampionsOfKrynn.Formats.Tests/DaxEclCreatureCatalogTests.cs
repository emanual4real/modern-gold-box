using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxEclCreatureCatalogTests
{
    [Fact]
    public void CreatesFreshMappedCreaturesFromDaxEntries()
    {
        var mapper = new CharacterSaveMapper();
        var records = mapper.ToRecords(CreateCharacter());
        var characterPayload = new CharacterRecordCodec().Write(
            records.Character);
        var catalog = new DaxEclCreatureCatalog(
            CreateArchive(7, characterPayload),
            CreateArchive(
                7,
                new EffectCollectionCodec().Write(records.Effects)),
            CreateArchive(
                7,
                new ItemCollectionCodec().Write(records.Items)),
            (_, index) => new(200 + index));

        var first = catalog.Create(7, 0);
        var second = catalog.Create(7, 1);

        Assert.NotSame(first, second);
        Assert.NotEqual(first.Identity.Id, second.Identity.Id);
        Assert.Equal("Synthetic mob", first.Identity.Name);
        Assert.Equal(7, first.Identity.CreatureId);
        Assert.Equal(25, first.CurrentHitPoints);
        Assert.Single(first.Inventory);
        Assert.Single(first.Effects);
    }

    [Fact]
    public void MissingOptionalEntriesProduceEmptyCollections()
    {
        var records = new CharacterSaveMapper().ToRecords(
            CreateCharacter());
        var catalog = new DaxEclCreatureCatalog(
            CreateArchive(
                7,
                new CharacterRecordCodec().Write(records.Character)),
            ReadOnlyMemory<byte>.Empty,
            ReadOnlyMemory<byte>.Empty);

        var creature = catalog.Create(7, 0);

        Assert.Empty(creature.Inventory);
        Assert.Empty(creature.Effects);
    }

    [Fact]
    public void RejectsShortMonsterCharacterEntry()
    {
        var catalog = new DaxEclCreatureCatalog(
            CreateArchive(7, new byte[408]),
            ReadOnlyMemory<byte>.Empty,
            ReadOnlyMemory<byte>.Empty);

        var error = Assert.Throws<InvalidDataException>(
            () => catalog.Create(7, 0));

        Assert.Contains("409", error.Message);
    }

    [Fact]
    public void MonsterItemDecoderIgnoresOpaqueNameBytes()
    {
        var raw = new byte[ItemRecordCodec.SerializedLength];
        raw[0] = 0xFF;
        raw[46] = KnownItemTypes.Hoopak.Value;
        raw[57] = 1;
        var codec = new MonsterItemCollectionCodec();

        var record = Assert.Single(codec.Read(raw));

        Assert.Equal("Monster item 1", record.Name.Value);
        Assert.Equal(KnownItemTypes.Hoopak, record.ItemType);
        Assert.Equal(1, record.Quantity);
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Synthetic mob",
                Race.Monster,
                CharacterClass.Fighter,
                0,
                0)
            {
                CreatureId = 7,
            },
            new(),
            new())
        {
            CurrentHitPoints = 25,
            MaximumHitPoints = 30,
            Progression = new()
            {
                BaseThac0 = 15,
                BaseArmorClass = 5,
                MovementBase = 18,
            },
        };
        character.AddItem(new(
            new(1),
            "Synthetic axe",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0)));
        character.AddEffect(new(
            new(EffectKind.Snakes),
            5,
            1,
            0));
        return character;
    }

    private static byte[] CreateArchive(byte id, byte[] decoded)
    {
        var stored = new List<byte>();
        for (var offset = 0; offset < decoded.Length;)
        {
            var count = Math.Min(127, decoded.Length - offset);
            stored.Add((byte)(count - 1));
            stored.AddRange(decoded.AsSpan(offset, count).ToArray());
            offset += count;
        }

        var data = new byte[11 + stored.Count];
        var writer = new LittleEndianWriter(data);
        writer.WriteUInt16(DaxArchiveCodec.EntrySize);
        writer.WriteByte(id);
        writer.WriteUInt32(0);
        writer.WriteUInt16((ushort)decoded.Length);
        writer.WriteUInt16((ushort)stored.Count);
        stored.CopyTo(data, 11);
        return data;
    }
}
