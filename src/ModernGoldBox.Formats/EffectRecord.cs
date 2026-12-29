using System.Buffers.Binary;
using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Formats;

/// <summary>
/// The 9-byte effect record of Death Knights of Krynn (types.pas, TEffect) and Pool of Radiance (POOLVARS.PAS, TAffect):
/// the number, the minutes left, a value, whether removing it runs its handler, and a link the port skips.
/// </summary>
public static class EffectRecord
{
    public const int Length = 9;

    /// <summary>The effects of a list of records, in their order.</summary>
    /// <exception cref="InvalidDataException">The list ends in a part of a record.</exception>
    public static IReadOnlyList<Effect> ReadList(ReadOnlySpan<byte> records)
    {
        if (records.Length % Length != 0)
        {
            throw new InvalidDataException($"An effect record takes {Length} bytes; found {records.Length} in a list.");
        }

        var effects = new List<Effect>(records.Length / Length);
        for (var at = 0; at < records.Length; at += Length)
        {
            var record = records.Slice(at, Length);
            effects.Add(new Effect(record[0], BinaryPrimitives.ReadUInt16LittleEndian(record[1..]), record[3], record[4]));
        }
        return effects;
    }
}
