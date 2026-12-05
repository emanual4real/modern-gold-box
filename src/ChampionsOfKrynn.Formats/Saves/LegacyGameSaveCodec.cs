using System.Buffers.Binary;

namespace ChampionsOfKrynn.Formats.Saves;

public sealed class LegacyGameSaveCodec
{
    public const int PayloadLength = 5469;

    public byte[] Write(LegacyGameSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        Validate(save);
        for (var index = 0; index < save.CharacterCount; index++)
        {
            _ = save.GetCharacterName(index);
        }

        var data = new byte[PayloadLength];
        var position = 0;
        data[position++] = save.CurrentDisk;
        WriteBytes(data, ref position, save.Zone0);
        WriteBytes(data, ref position, save.Zone1);
        WriteBytes(data, ref position, save.Zone2);
        data[position++] = unchecked((byte)save.MapState.X);
        data[position++] = unchecked((byte)save.MapState.Y);
        data[position++] = save.MapState.Facing;
        data[position++] = save.MapState.WallAhead;
        data[position++] = save.MapState.Event;
        data[position++] = save.PreviousLocationType;
        data[position++] = save.InterfaceState;
        foreach (var slot in save.WallSlots)
        {
            BinaryPrimitives.WriteInt16LittleEndian(
                data.AsSpan(position, sizeof(short)),
                slot.Id);
            position += sizeof(short);
            BinaryPrimitives.WriteInt16LittleEndian(
                data.AsSpan(position, sizeof(short)),
                slot.Slot);
            position += sizeof(short);
        }
        data[position++] = save.CharacterCount;
        WriteBytes(data, ref position, save.CharacterNameTable);
        if (position != data.Length)
        {
            throw new InvalidOperationException(
                "The legacy save writer produced an invalid payload length.");
        }

        return data;
    }

    public LegacyGameSave Read(ReadOnlySpan<byte> data)
    {
        if (data.Length != PayloadLength)
        {
            throw new InvalidDataException(
                $"Legacy game save payload must be exactly {PayloadLength} bytes; " +
                $"received {data.Length}.");
        }

        var position = 0;
        var currentDisk = data[position++];
        var zone0 = ReadBytes(
            data,
            ref position,
            LegacyGameSave.Zone0Length);
        var zone1 = ReadBytes(
            data,
            ref position,
            LegacyGameSave.Zone1Length);
        var zone2 = ReadBytes(
            data,
            ref position,
            LegacyGameSave.Zone2Length);
        var mapState = new LegacySaveMapState(
            unchecked((sbyte)data[position++]),
            unchecked((sbyte)data[position++]),
            data[position++],
            data[position++],
            data[position++]);
        var previousLocationType = data[position++];
        var interfaceState = data[position++];
        var wallSlots = new LegacySaveWallSlot[
            LegacyGameSave.WallSlotCount];
        for (var index = 0; index < wallSlots.Length; index++)
        {
            var id = BinaryPrimitives.ReadInt16LittleEndian(
                data.Slice(position, sizeof(short)));
            position += sizeof(short);
            var slot = BinaryPrimitives.ReadInt16LittleEndian(
                data.Slice(position, sizeof(short)));
            position += sizeof(short);
            wallSlots[index] = new(id, slot);
        }
        var characterCount = data[position++];
        if (characterCount > LegacyGameSave.CharacterNameCount)
        {
            throw new InvalidDataException(
                $"Legacy game save party count {characterCount} exceeds " +
                $"{LegacyGameSave.CharacterNameCount}.");
        }
        var characterNames = ReadBytes(
            data,
            ref position,
            LegacyGameSave.CharacterNameTableLength);
        var save = new LegacyGameSave(
            currentDisk,
            zone0,
            zone1,
            zone2,
            mapState,
            previousLocationType,
            interfaceState,
            wallSlots,
            characterCount,
            characterNames);
        for (var index = 0; index < characterCount; index++)
        {
            _ = save.GetCharacterName(index);
        }

        return save;
    }

    private static void Validate(LegacyGameSave save)
    {
        if (save.Zone0.Length != LegacyGameSave.Zone0Length)
        {
            throw new ArgumentException(
                $"Zone 0 must be {LegacyGameSave.Zone0Length} bytes.",
                nameof(save));
        }
        if (save.Zone1.Length != LegacyGameSave.Zone1Length)
        {
            throw new ArgumentException(
                $"Zone 1 must be {LegacyGameSave.Zone1Length} bytes.",
                nameof(save));
        }
        if (save.Zone2.Length != LegacyGameSave.Zone2Length)
        {
            throw new ArgumentException(
                $"Zone 2 must be {LegacyGameSave.Zone2Length} bytes.",
                nameof(save));
        }
        if (save.MapState is null)
        {
            throw new ArgumentException("Map state is required.", nameof(save));
        }
        if (save.WallSlots.Count != LegacyGameSave.WallSlotCount)
        {
            throw new ArgumentException(
                $"Exactly {LegacyGameSave.WallSlotCount} wall slots are required.",
                nameof(save));
        }
        if (save.CharacterCount > LegacyGameSave.CharacterNameCount)
        {
            throw new ArgumentException(
                $"Party count cannot exceed {LegacyGameSave.CharacterNameCount}.",
                nameof(save));
        }
        if (save.CharacterNameTable.Length !=
            LegacyGameSave.CharacterNameTableLength)
        {
            throw new ArgumentException(
                $"Character name table must be " +
                $"{LegacyGameSave.CharacterNameTableLength} bytes.",
                nameof(save));
        }
    }

    private static byte[] ReadBytes(
        ReadOnlySpan<byte> data,
        ref int position,
        int length)
    {
        var value = data.Slice(position, length).ToArray();
        position += length;
        return value;
    }

    private static void WriteBytes(
        byte[] data,
        ref int position,
        ReadOnlySpan<byte> value)
    {
        value.CopyTo(data.AsSpan(position));
        position += value.Length;
    }
}
