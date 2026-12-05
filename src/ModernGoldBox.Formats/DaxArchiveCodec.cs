namespace ModernGoldBox.Formats;

public sealed class DaxArchiveCodec
{
    public const int EntrySize = 9;

    public DaxArchive Read(ReadOnlySpan<byte> archive)
    {
        if (archive.Length < sizeof(ushort))
        {
            throw new EndOfStreamException(
                "A DAX archive requires a two-byte directory length.");
        }

        var directoryLength = new LittleEndianReader(
            archive[..sizeof(ushort)]).ReadUInt16();
        var dataStart = sizeof(ushort) + directoryLength;
        if (directoryLength == 0 ||
            directoryLength % EntrySize != 0 ||
            dataStart > archive.Length)
        {
            throw new InvalidDataException(
                "The DAX directory length is invalid or truncated.");
        }

        var entries = new List<DaxEntry>(directoryLength / EntrySize);
        var directory = new LittleEndianReader(
            archive.Slice(sizeof(ushort), directoryLength));
        while (directory.Remaining > 0)
        {
            var id = directory.ReadByte();
            var relativeOffset = directory.ReadUInt32();
            var decodedSize = directory.ReadUInt16();
            var storedSize = directory.ReadUInt16();
            var payloadOffset = checked((long)dataStart + relativeOffset);
            if (payloadOffset > archive.Length ||
                storedSize > archive.Length - payloadOffset)
            {
                throw new InvalidDataException(
                    $"DAX entry {id} lies outside the archive.");
            }

            var payload = archive.Slice(
                checked((int)payloadOffset),
                storedSize);
            entries.Add(new(
                id,
                relativeOffset,
                checked((int)payloadOffset),
                decodedSize,
                storedSize,
                Decompress(payload, decodedSize, id)));
        }

        return new(entries);
    }

    public DaxEntry GetEntry(DaxArchive archive, byte id)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return TryGetEntry(archive, id) ??
            throw new KeyNotFoundException($"DAX entry {id} was not found.");
    }

    public DaxEntry? TryGetEntry(DaxArchive archive, byte id)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Entries.FirstOrDefault(entry => entry.Id == id);
    }

    public DaxEntry ReadEntry(
        ReadOnlySpan<byte> archive,
        byte id,
        int maximumDecodedSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumDecodedSize);
        if (archive.Length < sizeof(ushort))
        {
            throw new EndOfStreamException(
                "A DAX archive requires a two-byte directory length.");
        }

        var directoryLength = new LittleEndianReader(
            archive[..sizeof(ushort)]).ReadUInt16();
        var dataStart = sizeof(ushort) + directoryLength;
        if (directoryLength == 0 ||
            directoryLength % EntrySize != 0 ||
            dataStart > archive.Length)
        {
            throw new InvalidDataException(
                "The DAX directory length is invalid or truncated.");
        }

        var directory = new LittleEndianReader(
            archive.Slice(sizeof(ushort), directoryLength));
        while (directory.Remaining > 0)
        {
            var entryId = directory.ReadByte();
            var relativeOffset = directory.ReadUInt32();
            var decodedSize = directory.ReadUInt16();
            var storedSize = directory.ReadUInt16();
            if (entryId != id)
            {
                continue;
            }
            if (decodedSize > maximumDecodedSize)
            {
                throw new InvalidDataException(
                    $"DAX entry {id} exceeds the allowed decoded size.");
            }

            var payloadOffset = checked((long)dataStart + relativeOffset);
            if (payloadOffset > archive.Length ||
                storedSize > archive.Length - payloadOffset)
            {
                throw new InvalidDataException(
                    $"DAX entry {id} lies outside the archive.");
            }

            var payload = archive.Slice(
                checked((int)payloadOffset),
                storedSize);
            return new(
                id,
                relativeOffset,
                checked((int)payloadOffset),
                decodedSize,
                storedSize,
                Decompress(payload, decodedSize, id));
        }

        throw new KeyNotFoundException($"DAX entry {id} was not found.");
    }

    private static byte[] Decompress(
        ReadOnlySpan<byte> stored,
        int decodedSize,
        byte id)
    {
        var output = new byte[decodedSize];
        var inputPosition = 0;
        var outputPosition = 0;
        while (outputPosition < output.Length)
        {
            if (inputPosition >= stored.Length)
            {
                throw new InvalidDataException(
                    $"DAX entry {id} ends before its decoded size.");
            }

            var control = stored[inputPosition++];
            if (control == 0x7F)
            {
                throw new InvalidDataException(
                    $"DAX entry {id} uses unsupported control byte 0x7F.");
            }

            if (control <= 0x7E)
            {
                var count = control + 1;
                EnsureRunFits(stored, inputPosition, count, id);
                EnsureOutputFits(output, outputPosition, count, id);
                stored.Slice(inputPosition, count).CopyTo(
                    output.AsSpan(outputPosition));
                inputPosition += count;
                outputPosition += count;
            }
            else
            {
                var count = 256 - control;
                EnsureRunFits(stored, inputPosition, 1, id);
                EnsureOutputFits(output, outputPosition, count, id);
                output.AsSpan(outputPosition, count).Fill(stored[inputPosition++]);
                outputPosition += count;
            }
        }

        if (inputPosition != stored.Length)
        {
            throw new InvalidDataException(
                $"DAX entry {id} has stored bytes after its decoded payload.");
        }

        return output;
    }

    private static void EnsureRunFits(
        ReadOnlySpan<byte> stored,
        int position,
        int count,
        byte id)
    {
        if (count > stored.Length - position)
        {
            throw new InvalidDataException(
                $"DAX entry {id} contains a truncated run.");
        }
    }

    private static void EnsureOutputFits(
        byte[] output,
        int position,
        int count,
        byte id)
    {
        if (count > output.Length - position)
        {
            throw new InvalidDataException(
                $"DAX entry {id} run exceeds its decoded size.");
        }
    }
}
