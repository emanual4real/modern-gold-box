using Krynn.Core.Characters;
using System.Buffers.Binary;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterRecordDto
{
    private readonly byte[] data;

    internal CharacterRecordDto(byte[] data)
    {
        this.data = data;
    }

    public PascalString15 Name => PascalString15.Parse(data.AsSpan(0, PascalString15.SerializedLength));
    public sbyte ExceptionalStrength => unchecked((sbyte)data[28]);
    public sbyte BaseExceptionalStrength => unchecked((sbyte)data[29]);
    public ReadOnlyMemory<byte> Memorized => data.AsMemory(30, 58);
    public sbyte SpellPreparation => unchecked((sbyte)data[88]);
    public byte BaseThac0 => data[89];
    public sbyte Race => unchecked((sbyte)data[90]);
    public sbyte CharacterClass => unchecked((sbyte)data[91]);
    public byte KnightOrder => data[92];
    public sbyte Deity => unchecked((sbyte)data[93]);
    public byte RobeOrder => data[94];
    public byte LevelBucket => data[95];
    public ushort Age => ReadUInt16(96);
    public byte MaximumHitPoints => data[98];
    public ReadOnlyMemory<byte> KnownSpells => data.AsMemory(99, 107);
    public byte IconDimensions => data[207];
    public byte AttackLevel => data[206];
    public byte MovementBase => data[213];
    public sbyte HighestLevel => unchecked((sbyte)data[214]);
    public sbyte DualClassThreshold => unchecked((sbyte)data[215]);
    public byte DrainedLevels => data[216];
    public byte DrainedHitPoints => data[217];
    public sbyte LevelUndead => unchecked((sbyte)data[218]);
    public ReadOnlyMemory<byte> ThiefSkills => data.AsMemory(219, 8);
    public ReadOnlyMemory<byte> EffectsPointer => data.AsMemory(227, 4);
    public byte Npc => data[231];
    public byte Modified => data[232];
    public ReadOnlyMemory<byte> ModifiedTail => data.AsMemory(233, 2);
    public ReadOnlyMemory<byte> Coins => data.AsMemory(235, 14);
    public ReadOnlyMemory<byte> ClassLevels => data.AsMemory(249, 8);
    public ReadOnlyMemory<byte> SecondClassLevels => data.AsMemory(257, 8);
    public sbyte Gender => unchecked((sbyte)data[265]);
    public sbyte Alignment => unchecked((sbyte)data[266]);
    public byte CreatureId => data[277];
    public byte BaseArmorClass => data[275];
    public byte UsesStrength => data[276];
    public byte RolledHitPoints => data[283];
    public int Experience => ReadInt32(278);
    public ushort ExperienceAward => ReadUInt16(304);
    public byte ExperienceBonusPerHitPoint => data[306];
    public ReadOnlyMemory<byte> ExperienceBonusTail => data.AsMemory(307, 2);
    public byte IconHead => data[309];
    public byte IconBody => data[310];
    public byte OrderNumber => data[311];
    public byte IconSize => data[312];
    public ReadOnlyMemory<byte> IconColors => data.AsMemory(313, 6);
    public byte CharacterType => data[319];
    public byte TargetFlagsTail => data[321];
    public ReadOnlyMemory<byte> ItemsPointer => data.AsMemory(323, 4);
    public ReadOnlyMemory<byte> EquippedPointers => data.AsMemory(327, 52);
    public ReadOnlyMemory<byte> NextPointer => data.AsMemory(383, 4);
    public ReadOnlyMemory<byte> CombatPointer => data.AsMemory(387, 4);
    public byte Status => data[392];
    public byte InPlay => data[393];
    public sbyte Hostile => unchecked((sbyte)data[394]);
    public byte QuickFight => data[395];
    public byte AdjustedThac0 => data[396];
    public byte FrontArmorClass => data[397];
    public byte RearArmorClass => data[398];
    public byte CurrentHitPoints => data[407];
    public byte CurrentMovement => data[408];

    public ReadOnlyMemory<byte> RawData => data;

    public ReadOnlyMemory<byte> Stats => data.AsMemory(16, 12);

    public byte ReadByte(int offset)
    {
        EnsureRange(offset, sizeof(byte));
        return data[offset];
    }

    public ushort ReadUInt16(int offset)
    {
        EnsureRange(offset, sizeof(ushort));
        return BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset, sizeof(ushort)));
    }

    public int ReadInt32(int offset)
    {
        EnsureRange(offset, sizeof(int));
        return BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset, sizeof(int)));
    }

    public ReadOnlyMemory<byte> ReadBytes(int offset, int length)
    {
        EnsureRange(offset, length);
        return data.AsMemory(offset, length);
    }

    internal byte[] CopyRawData() => data.ToArray();
    internal CharacterRecordDto CreateCopy() => new(data.ToArray());

    internal void WriteByte(int offset, byte value)
    {
        EnsureRange(offset, sizeof(byte));
        data[offset] = value;
    }

    internal void WriteUInt16(int offset, ushort value)
    {
        EnsureRange(offset, sizeof(ushort));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset, sizeof(ushort)), value);
    }

    internal void WriteBytes(int offset, ReadOnlySpan<byte> value)
    {
        EnsureRange(offset, value.Length);
        value.CopyTo(data.AsSpan(offset, value.Length));
    }

    internal void WriteName(PascalString15 name)
    {
        ArgumentNullException.ThrowIfNull(name);
        name.WriteTo(data.AsSpan(0, PascalString15.SerializedLength));
    }

    private void EnsureRange(int offset, int length)
    {
        if (offset < 0 || length < 0 || offset > data.Length - length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "The requested byte range is outside TCharRecord.");
        }
    }
}
