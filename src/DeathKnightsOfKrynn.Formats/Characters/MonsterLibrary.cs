using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Characters;

/// <summary>
/// The monsters of a game disk: <c>MON1CHA</c> holds the character record,
/// <c>MON1WIZ</c> the spell block, <c>MON1SPC</c> the effects and <c>MON1ITM</c>
/// the items, each entry numbered by the monster's id
/// (saveload.pas:LoadCreatureData, lines 556-632). DKK always reads archive 1.
/// </summary>
public sealed class MonsterLibrary
{
    private const int MaximumEntryLength = 0x10000;
    private const string Archive = "MON1";

    private readonly Func<string, byte[]> readFile;
    private readonly DaxArchiveCodec dax = new();
    private readonly Dictionary<string, DaxArchive> archives = [];

    /// <param name="readFile">Reads a file of the game folder, such as <c>MON1CHA.DAX</c>.</param>
    public MonsterLibrary(Func<string, byte[]> readFile) =>
        this.readFile = readFile ?? throw new ArgumentNullException(nameof(readFile));

    /// <summary>The monster with an id; its effects and items are lists in file order.</summary>
    /// <exception cref="KeyNotFoundException">There is no such monster (the source stops the game).</exception>
    public DeathKnightsCharacter Load(byte id)
    {
        var record = Entry("CHA", id) ??
            throw new KeyNotFoundException($"Monster {id} was not found.");
        return DeathKnightsRecordReader.ReadCharacter(
            record,
            Entry("WIZ", id) ?? [],
            Entry("SPC", id) ?? [],
            Entry("ITM", id) ?? []);
    }

    private byte[]? Entry(string kind, byte id)
    {
        var file = $"{Archive}{kind}.DAX";
        if (!archives.TryGetValue(file, out var archive))
        {
            archive = dax.Read(readFile(file));
            archives[file] = archive;
        }
        return dax.TryGetEntry(archive, id)?.Data.ToArray();
    }
}
