using System.Security.Cryptography;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

if (args.Length != 1)
{
    Console.Error.WriteLine(
        "Usage: dotnet run --project tools/ModernGoldBox.Validation -- <game-data-directory>");
    return 2;
}

var directory = Path.GetFullPath(args[0]);
if (!Directory.Exists(directory))
{
    Console.Error.WriteLine($"Validation directory not found: {directory}");
    return 2;
}

var daxCodec = new DaxArchiveCodec();
var eclCodec = new EclScriptCodec();
var geoCodec = new GeoMapCodec();
var characterCodec = new CharacterRecordCodec();
var characterMapper = new CharacterRecordMapper();
var itemCodec = new MonsterItemCollectionCodec();
var effectCodec = new EffectCollectionCodec();
var failures = 0;
var files = Directory.EnumerateFiles(directory)
    .Where(path =>
        Path.GetExtension(path).Equals(
            ".DAX",
            StringComparison.OrdinalIgnoreCase))
    .Where(path =>
    {
        var name = Path.GetFileName(path);
        return name.StartsWith("ECL", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("GEO", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("MON", StringComparison.OrdinalIgnoreCase);
    })
    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
    .ToArray();

foreach (var path in files)
{
    try
    {
        var bytes = await File.ReadAllBytesAsync(path);
        var archive = daxCodec.Read(bytes);
        var name = Path.GetFileName(path);
        var validEntries = 0;
        var invalidEntries = 0;
        var diagnostics = new List<string>();
        foreach (var entry in archive.Entries)
        {
            try
            {
                ValidateEntry(
                    name,
                    entry,
                    eclCodec,
                    geoCodec,
                    characterCodec,
                    characterMapper,
                    itemCodec,
                    effectCodec);
                validEntries++;
            }
            catch (Exception exception) when (
                exception is InvalidDataException or EndOfStreamException or FormatException)
            {
                invalidEntries++;
                if (diagnostics.Count < 6)
                {
                    diagnostics.Add(
                        $"id={entry.Id},decoded={entry.DecodedSize}," +
                        $"{exception.GetType().Name}:{exception.Message}");
                    if (name.StartsWith("ECL", StringComparison.OrdinalIgnoreCase) &&
                        entry.Data.Length >= 22)
                    {
                        diagnostics[^1] += ":" +
                            $"headerKinds={string.Join(',', Enumerable.Range(0, 5).Select(index => entry.Data[3 + index * 4]))}";
                    }

                    if (name.Contains("ITM.", StringComparison.OrdinalIgnoreCase))
                    {
                        diagnostics[^1] += ":" +
                            $"nameLengths={string.Join(',', Enumerable.Range(0, entry.Data.Length / 63).Select(index => entry.Data[index * 63]))}";
                    }
                }
            }
        }

        if (invalidEntries > 0)
        {
            failures++;
        }

        Console.WriteLine(
            $"{name}: sha256={Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()} " +
            $"entries={archive.Entries.Count} valid={validEntries} invalid={invalidEntries}");
        if (diagnostics.Count > 0)
        {
            Console.WriteLine(
                $"  diagnostics={string.Join("; ", diagnostics)}");
        }
    }
    catch (Exception exception) when (
        exception is IOException or InvalidDataException or EndOfStreamException)
    {
        failures++;
        Console.WriteLine(
            $"{Path.GetFileName(path)}: archive-error={exception.GetType().Name}");
    }
}

Console.WriteLine(
    $"validated={files.Length} failed-archives={failures}");
return failures == 0 ? 0 : 1;

static void ValidateEntry(
    string fileName,
    DaxEntry entry,
    EclScriptCodec eclCodec,
    GeoMapCodec geoCodec,
    CharacterRecordCodec characterCodec,
    CharacterRecordMapper characterMapper,
    MonsterItemCollectionCodec itemCodec,
    EffectCollectionCodec effectCodec)
{
    if (fileName.StartsWith("ECL", StringComparison.OrdinalIgnoreCase))
    {
        var script = eclCodec.Read(entry.Data);
        foreach (var address in script.EntryPoints.Distinct())
        {
            _ = eclCodec.Decode(script, address, _ => 0);
        }

        return;
    }

    if (fileName.StartsWith("GEO", StringComparison.OrdinalIgnoreCase))
    {
        if (entry.Data.Length != DaxGeoMapCodec.DaxPayloadLength)
        {
            throw new InvalidDataException("Invalid GEO payload length.");
        }

        _ = geoCodec.Read(entry.Data.AsSpan(2));
        return;
    }

    if (fileName.Contains("CHA.", StringComparison.OrdinalIgnoreCase))
    {
        var record = characterCodec.Read(entry.Data);
        if (entry.Data.Length != CharacterRecordCodec.SerializedLength)
        {
            throw new InvalidDataException("Invalid monster character length.");
        }

        _ = characterMapper.ToDomain(record, new(entry.Id));
        return;
    }

    if (fileName.Contains("ITM.", StringComparison.OrdinalIgnoreCase))
    {
        _ = itemCodec.Read(entry.Data);
        return;
    }

    if (fileName.Contains("SPC.", StringComparison.OrdinalIgnoreCase))
    {
        _ = effectCodec.Read(entry.Data);
    }
}
