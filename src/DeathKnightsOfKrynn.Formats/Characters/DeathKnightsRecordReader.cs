using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using System.Text;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Formats.Characters;

/// <summary>
/// Reads the original game's records into the model: the 216-byte character
/// record (types.pas:TCharacter, lines 132-210), its 220-byte spell block, and
/// the 9-byte effect and 63-byte item records that follow it in a monster's
/// archives (saveload.pas:LoadCreatureData, lines 556-632). Pascal packs its
/// records, so the offsets are the running sum of the field sizes; the five
/// pointer fields (effects, items, next, combat, spells) hold nothing useful
/// on disk and are skipped.
/// </summary>
public static class DeathKnightsRecordReader
{
    public const int CharacterLength = 216;
    public const int SpellBlockLength = 220;
    public const int EffectLength = 9;
    public const int ItemLength = 63;

    // types.pas (DKK), line 53 of magic.pas: ItemReadable. Item types 39 and
    // 40 are the cleric and mage scrolls, whose three bytes are spell ids.
    private const byte ClericScroll = 39;
    private const byte MageScroll = 40;

    // charhlp.pas:PrintArmorClass, lines 616-625: armor class 0 is stored as 60.
    private const int ArmorClassOffset = 60;

    /// <summary>
    /// A character from its records. <paramref name="spells"/>, <paramref name="effects"/>
    /// and <paramref name="items"/> are empty when the creature has none.
    /// </summary>
    /// <exception cref="InvalidDataException">A record is too short, or a list is not whole records.</exception>
    public static DeathKnightsCharacter ReadCharacter(
        byte[] character,
        byte[] spells,
        byte[] effects,
        byte[] items)
    {
        if (character.Length < CharacterLength)
        {
            throw new InvalidDataException($"A character record is {CharacterLength} bytes.");
        }
        if (spells.Length != 0 && spells.Length < SpellBlockLength)
        {
            throw new InvalidDataException($"A spell block is {SpellBlockLength} bytes.");
        }
        if (effects.Length % EffectLength != 0 || items.Length % ItemLength != 0)
        {
            throw new InvalidDataException("An effect list or an item list ends in a part of a record.");
        }

        var c = character;
        var name = ReadName(c);
        var itemList = new List<Item>();
        for (var at = 0; at < items.Length; at += ItemLength)
        {
            itemList.Add(ReadItem(items.Part(at, ItemLength)));
        }
        var effectList = new List<Effect>();
        for (var at = 0; at < effects.Length; at += EffectLength)
        {
            var e = effects.Part(at, EffectLength);
            effectList.Add(new Effect(e[0], Word(e, 1), e[3], e[4]));
        }

        return new DeathKnightsCharacter(
            new Identity(
                name,
                (Race)(sbyte)c[32],
                (CharacterClass)c[33],
                (sbyte)c[85],
                (sbyte)c[86],
                c[34],
                (sbyte)c[35],
                c[36],
                c[37],
                Word(c, 38),
                c[62],
                c[97],
                c[122],
                c[123]),
            (CreatureStatus)c[199],
            c[200] != 0,
            Enumerable.Range(0, 6).Select(i => new AbilityScore(c[16 + 2 * i], c[17 + 2 * i])).ToArray(),
            c[28],
            c[29],
            new HitPoints(c[214], c[40], c[108], c[106], c[111]),
            new Progression(
                SBytes(c.Part(69, 8)),
                SBytes(c.Part(77, 8)),
                (sbyte)c[48],
                Long(c, 98),
                Long(c, 102),
                Word(c, 109),
                c[198]),
            new Money(Word(c, 63), Word(c, 65), Word(c, 67)),
            (sbyte)c[30],
            spells.Length == 0 ? null : ReadSpellBlock(spells),
            new CombatStats(
                c[31],
                c[203],
                ArmorClassOffset - c[95],
                ArmorClassOffset - c[204],
                ArmorClassOffset - c[205],
                c[47],
                c[215],
                c[87],
                c[88],
                Profiles(c, attacks: null, rolls: 89, dice: 91, modifiers: 93),
                Profiles(c, attacks: 206, rolls: 208, dice: 210, modifiers: 212),
                c.Part(42, 5).ToArray(),
                (sbyte)c[182],
                c.Part(50, 8).ToArray(),
                (sbyte)c[49],
                c[107],
                c[181],
                c[96] != 0,
                c[193],
                (sbyte)c[201],
                c[202]),
            new Appearance(
                c[41],
                c[112],
                c[113],
                c[115],
                c[114],
                c.Part(116, 6).ToArray()),
            Word(c, 183),
            c[124],
            itemList,
            effectList);
    }

    /// <summary>A spell block (types.pas:TSpellBlock, lines 111-118).</summary>
    public static SpellBlock ReadSpellBlock(byte[] block)
    {
        var memorized = new List<MemorizedSpell>();
        for (var slot = 0; slot < SpellBlock.MemorizedSlotCount; slot++)
        {
            if (block[slot] != 0)
            {
                memorized.Add(new MemorizedSpell(slot, (byte)(block[slot] & 0x7F), block[slot] > 0x7F));
            }
        }

        // known[1..114] is 1 once the spell is in the book: 114 flags, spell n at index n - 1, which is what the spell rules read.
        var known = new byte[SpellBlock.SpellCount];
        for (var spell = 1; spell <= SpellBlock.SpellCount; spell++)
        {
            known[spell - 1] = block[SpellBlock.MemorizedSlotCount + spell - 1] != 0 ? (byte)1 : (byte)0;
        }

        // slots[0..3, 1..8], row by row.
        var slotsAt = SpellBlock.MemorizedSlotCount + SpellBlock.SpellCount;
        var slots = Enumerable.Range(0, SpellBlock.SpellClassCount)
            .Select(row => (IReadOnlyList<byte>)block.Part(slotsAt + row * SpellBlock.SpellLevelCount,
                SpellBlock.SpellLevelCount).ToArray())
            .ToArray();
        return new SpellBlock(memorized, known, slots);
    }

    /// <summary>An item (types.pas:TItem, lines 87-104).</summary>
    public static Item ReadItem(byte[] item)
    {
        var type = item[46];
        var scroll = type is ClericScroll or MageScroll;
        return new Item(
            ReadPascalString(item, 40),
            type,
            item.Part(47, 3).ToArray(),
            (sbyte)item[50],
            (sbyte)item[51],
            item[52] != 0,
            item[53],
            item[54] != 0,
            Word(item, 55),
            item[57],
            Word(item, 58),
            item[60],
            item[61],
            item[62],
            scroll
                ? Enumerable.Range(60, 3)
                    .Select(i => new ScrollSpell((byte)(item[i] & 0x7F), item[i] > 0x7F))
                    .ToArray()
                : null);
    }

    private static string ReadName(byte[] record) => ReadPascalString(record, 15);

    // A String[n]: a length byte, then up to n characters. A longer length is
    // read as n, which is as far as the field goes.
    private static string ReadPascalString(byte[] bytes, int capacity) =>
        Encoding.Latin1.GetString(bytes.Part(1, Math.Min(bytes[0], capacity)));

    private static AttackProfile[] Profiles(
        byte[] c, int? attacks, int rolls, int dice, int modifiers) =>
        Enumerable.Range(0, 2)
            .Select(i => new AttackProfile(
                attacks is { } at ? c[at + i] : (byte)0, c[rolls + i], c[dice + i], (sbyte)c[modifiers + i]))
            .ToArray();

    private static sbyte[] SBytes(byte[] bytes)
    {
        var values = new sbyte[bytes.Length];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = (sbyte)bytes[i];
        }
        return values;
    }

    private static byte[] Part(this byte[] bytes, int at, int length) => bytes[at..(at + length)];

    private static ushort Word(byte[] bytes, int at) => (ushort)(bytes[at] | bytes[at + 1] << 8);

    private static int Long(byte[] bytes, int at) =>
        bytes[at] | bytes[at + 1] << 8 | bytes[at + 2] << 16 | bytes[at + 3] << 24;
}
