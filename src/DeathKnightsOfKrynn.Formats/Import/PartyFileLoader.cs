using DeathKnightsOfKrynn.Core.Characters;
using System.Text.Json;
using DeathKnightsOfKrynn.Formats.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Import;

/// <summary>
/// Reads a party from the port's JSON files: a slot save or a character file of
/// a game the host supplied an <see cref="IForeignPartyImporter"/> for (Champions
/// of Krynn), a Death Knights of Krynn character file, or a folder of character
/// files. Other games' records are converted.
/// </summary>
// The party limits of chargen.pas (DKK) add character (six player
// characters, eight members, three rangers, no duplicate) apply in file order;
// the characters they refuse are listed in ImportedParty.Refused.
public sealed class PartyFileLoader
{
    private const long MaximumFileBytes = 4 * 1024 * 1024;

    private readonly IReadOnlyList<IForeignPartyImporter> foreign;

    /// <param name="foreign">The importers for other games' files; none reads only Death Knights of Krynn's own.</param>
    public PartyFileLoader(IEnumerable<IForeignPartyImporter>? foreign = null) => this.foreign = foreign?.ToArray() ?? [];

    public ImportedParty Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Directory.Exists(path))
        {
            var files = Directory.EnumerateFiles(path, "*.json").Order(StringComparer.Ordinal);
            return Combine(files.Select(file => Read(file)));
        }
        return Combine([Read(path)]);
    }

    private ImportedParty Read(string file)
    {
        if (new FileInfo(file).Length > MaximumFileBytes)
        {
            throw new InvalidDataException($"{file} is too large.");
        }
        var data = File.ReadAllBytes(file);
        var (format, game) = Header(data);
        var importer = foreign.FirstOrDefault(candidate => candidate.GameId == game);
        if (importer is not null && format == SaveEnvelope.SaveFormat)
        {
            return importer.ImportSave(data);
        }
        if (importer is not null && format == SaveEnvelope.CharacterFormat)
        {
            return new([importer.ImportCharacter(data)], [], 0);
        }
        if (format == SaveEnvelope.CharacterFormat && game == DeathKnightsCharacterFileCodec.GameId)
        {
            return new([new(new DeathKnightsCharacterFileCodec().Read(data), [])], [], 0);
        }
        throw new InvalidDataException($"{file} is not a party, save or character file of either game.");
    }

    private static (string? Format, string? Game) Header(byte[] data)
    {
        try
        {
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            string? Text(string name) =>
                root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty(name, out var value) &&
                value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            return (Text("format"), Text("game"));
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static ImportedParty Combine(IEnumerable<ImportedParty> parts)
    {
        var all = parts.ToArray();
        var members = all.SelectMany(part => part.Members).ToArray();
        // chargen.pas (DKK) AddCharacterMenu 1206-1270: the party takes at most six player characters, eight members and three rangers.
        var (party, refused) = PartyLimits.Fill(members.Select(member => member.Character));
        var kept = new HashSet<DeathKnightsCharacter>(party, ReferenceEqualityComparer.Instance);
        return new(
            members.Where(member => kept.Contains(member.Character)).ToArray(),
            all.SelectMany(part => part.LeftBehind).ToArray(),
            all.Select(part => part.VaultFunds).FirstOrDefault(funds => funds != 0))
        {
            Refused = refused.Select(entry => (entry.Character.Identity.Name, entry.Reason)).ToArray(),
        };
    }
}
