using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Characters;

namespace DeathKnightsOfKrynn.Formats.Items;

/// <summary>gameinit.pas:LoadItems (27-): the item templates of ITEM0.DAX entry 1 (types.pas:TItemTemplate, 17 bytes each, at most 127).</summary>
public static class ItemTemplateReader
{
    public const int RecordSize = 17;
    public const int MaximumTemplates = 127;
    private const int ItemTypeOffset = 46;
    private const int ItemSize = 63;
    private const byte NoItem = 255;

    /// <summary>The templates by kind, index 1 up; a kind that is 255 (none) or past the entry is null, as are all that follow it.</summary>
    public static Item?[] Read(ReadOnlySpan<byte> entry)
    {
        var templates = new Item?[MaximumTemplates + 1];
        var index = 1;
        for (var offset = 0; offset + RecordSize <= entry.Length && index <= MaximumTemplates; offset += RecordSize, index++)
        {
            if (entry[offset] == NoItem)
            {
                continue;
            }
            // TItemTemplate is TItem from itemType on (types.pas:279).
            var record = new byte[ItemSize];
            entry.Slice(offset, RecordSize).CopyTo(record.AsSpan(ItemTypeOffset));
            templates[index] = DeathKnightsRecordReader.ReadItem(record);
        }
        return templates;
    }
}
