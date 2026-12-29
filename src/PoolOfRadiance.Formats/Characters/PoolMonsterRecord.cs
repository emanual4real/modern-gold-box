using PoolOfRadiance.Core.Magic;
using System.Buffers.Binary;
using System.Text;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Formats;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Items;

namespace PoolOfRadiance.Formats.Characters;

/// <summary>
/// A monster of MON1CHA.DAX to MON8CHA.DAX as a character (POOLVARS.PAS, TCharacter), with its items and effects of
/// the MONxITM and MONxSPC blocks of the same number (OVL17.PAS:398-480, LoadMonster).
/// </summary>
public static class PoolMonsterRecord
{
    public const int Length = 285;

    /// <exception cref="InvalidDataException">A block is not of its size, or a value is out of range.</exception>
    public static PoolCharacter Read(
        ReadOnlySpan<byte> record, ReadOnlySpan<byte> items, ReadOnlySpan<byte> effects, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (record.Length != Length || record[0] > 15)
        {
            throw new InvalidDataException($"A monster record is {Length} bytes.");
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
            UndeadRank = unchecked((sbyte)record[0x76]),
            Movement = record[0x72],
            HighestLevel = record[0x73],
            Npc = record[0x84],
            HirelingShare = record[0x85],
            Sex = (Sex)record[0x9E],
            Alignment = (Alignment)record[0xA0],
            CreatureType = record[0x9F],
            Attacks = record[0xA1],
            SecondaryAttacks = record[0xA2],
            BaseDamageRolls = record[0xA3],
            SecondaryDamageRolls = record[0xA4],
            BaseDamageSides = record[0xA5],
            SecondaryDamageSides = record[0xA6],
            BaseDamageModifier = unchecked((sbyte)record[0xA7]),
            SecondaryDamageModifier = unchecked((sbyte)record[0xA8]),
            BaseArmorClass = record[0xA9],
            Experience = BinaryPrimitives.ReadInt32LittleEndian(record[0xAC..]),
            ItemBits = record[0xB0],
            RolledHitPoints = record[0xB1],
            UsesStrength = record[0xAA] != 0,
            ExperienceValue = BinaryPrimitives.ReadUInt16LittleEndian(record[0xB8..]),
            ExperiencePerHitPoint = record[0xBA],
            IconSize = record[0xC0],
            Side = record[0x10E],
            IconHead = record[0xBD],
            IconBody = record[0xBE],
            CurrentHitPoints = record[0x11B],
        };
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
        // The record numbers its effects Pool of Radiance's way; the character keeps the shared numbers.
        monster.Effects.AddRange(EffectRecord.ReadList(effects)
            .Select(effect => new Effect((byte)PoolMagicIds.ToEffectKind(effect.Id), effect.Duration, effect.Strength, effect.OnRemove))
            .Where(effect => effect.Id != (byte)EffectKind.None));
        return monster;
    }
}
