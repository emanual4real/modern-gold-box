using System.Buffers.Binary;
using System.Text;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Items;

namespace PoolOfRadiance.Formats.Characters;

/// <summary>
/// A monster of MON1CHA.DAX to MON8CHA.DAX as a character (POOLVARS.PAS, TCharacter), with its items and effects of
/// the MONxITM and MONxSPC blocks of the same number (OVL17.PAS:398-480, LoadMonster).
/// </summary>
// Unimplemented: the fields only a fight reads (the base damage dice, the creature type and the experience it is worth).
public static class PoolMonsterRecord
{
    public const int Length = 285;
    private const int EffectLength = 9;

    /// <exception cref="InvalidDataException">A block is not of its size, or a value is out of range.</exception>
    public static PoolCharacter Read(
        ReadOnlySpan<byte> record, ReadOnlySpan<byte> items, ReadOnlySpan<byte> effects, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (record.Length != Length || effects.Length % EffectLength != 0 || record[0] > 15)
        {
            throw new InvalidDataException($"A monster record is {Length} bytes, and an effect {EffectLength}.");
        }
        var monster = new PoolCharacter
        {
            Name = Encoding.ASCII.GetString(record.Slice(1, record[0])),
            ExceptionalStrength = record[0x16],
            RestHours = record[0x2C],
            ToHit = record[0x2D],
            Race = (Race)record[0x2E],
            Classes = (ClassCombination)record[0x2F],
            Age = BinaryPrimitives.ReadUInt16LittleEndian(record[0x30..]),
            MaximumHitPoints = record[0x32],
            CombatSize = record[0x6C],
            Movement = record[0x72],
            HighestLevel = record[0x73],
            Npc = record[0x84],
            HirelingShare = record[0x85],
            Sex = (Sex)record[0x9E],
            Alignment = (Alignment)record[0xA0],
            Attacks = record[0xA1],
            BaseDamageSides = record[0xA5],
            BaseArmorClass = record[0xA9],
            Experience = BinaryPrimitives.ReadInt32LittleEndian(record[0xAC..]),
            ItemBits = record[0xB0],
            RolledHitPoints = record[0xB1],
            IconHead = record[0xBD],
            IconBody = record[0xBE],
            CurrentHitPoints = record[0x11B],
        };
        if (!Enum.IsDefined(monster.Race) || monster.Race == Race.Monster || !Enum.IsDefined(monster.Classes) ||
            !Enum.IsDefined(monster.Sex) || !Enum.IsDefined(monster.Alignment) || monster.IconHead > 13 ||
            monster.IconBody > 31)
        {
            throw new InvalidDataException("A monster record has a value a party member cannot have.");
        }
        record.Slice(0x10, monster.Abilities.Length).CopyTo(monster.Abilities);
        record.Slice(0x6D, monster.SavingThrows.Length).CopyTo(monster.SavingThrows);
        record.Slice(0x77, monster.ThiefSkills.Length).CopyTo(monster.ThiefSkills);
        record.Slice(0x96, monster.ClassLevels.Length).CopyTo(monster.ClassLevels);
        record.Slice(0xB2, PoolCharacter.SpellLevels).CopyTo(monster.SpellSlots[0]);
        record.Slice(0xB5, PoolCharacter.SpellLevels).CopyTo(monster.SpellSlots[1]);
        for (var spell = 1; spell <= PoolCharacter.SpellCount; spell++)
        {
            monster.KnownSpells[spell] = record[0x32 + spell] != 0;
        }
        for (var slot = 0; slot < PoolCharacter.MemorizedSlotCount; slot++)
        {
            monster.MemorizedSpells[slot] = new((byte)(record[0x17 + slot] & 0x7F), (record[0x17 + slot] & 0x80) != 0);
        }
        for (var kind = 0; kind < monster.Coins.Length; kind++)
        {
            monster.Coins[kind] = BinaryPrimitives.ReadUInt16LittleEndian(record[(0x88 + (2 * kind))..]);
        }
        monster.Items.AddRange(PoolItemBlock.Read(items, table));
        for (var at = 0; at < effects.Length; at += EffectLength)
        {
            monster.Effects.Add(new Effect(
                effects[at], BinaryPrimitives.ReadUInt16LittleEndian(effects[(at + 1)..]), effects[at + 3], effects[at + 4]));
        }
        return monster;
    }
}
