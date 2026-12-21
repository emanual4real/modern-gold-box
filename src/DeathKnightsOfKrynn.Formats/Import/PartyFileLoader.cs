using System.Text.Json;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Import;

/// <summary>
/// Reads a party from the port's JSON files: a Champions of Krynn slot save, a
/// Champions of Krynn or Death Knights of Krynn character file, or a folder of
/// character files. Champions of Krynn's records are converted.
/// </summary>
// Unimplemented: the party limits of chargen.pas (DKK) add character (six
// player characters, eight members, three rangers, no duplicate); the party
// takes every file it is given. See import.md.
public sealed class PartyFileLoader
{
    private const long MaximumFileBytes = 4 * 1024 * 1024;

    private readonly ChampionsCharacterImporter importer = new();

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
        if (format == SaveEnvelope.SaveFormat && game == KrynnSaveFileCodec.GameId)
        {
            return importer.ImportParty(new KrynnSaveFileCodec().Read(data));
        }
        if (format == SaveEnvelope.CharacterFormat && game == KrynnSaveFileCodec.GameId)
        {
            var imported = importer.ImportCharacter(new KrynnCharacterFileCodec().Read(data));
            return new([imported], [], 0);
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
        return new(
            all.SelectMany(part => part.Members).ToArray(),
            all.SelectMany(part => part.LeftBehind).ToArray(),
            all.Select(part => part.VaultFunds).FirstOrDefault(funds => funds != 0));
    }
}
