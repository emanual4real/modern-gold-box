using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.MonoGame;

const long maximumArchiveBytes = 1024 * 1024;

var fontArchiveIndex = Array.FindIndex(
    args,
    argument => string.Equals(
        argument,
        "--font-archive",
        StringComparison.OrdinalIgnoreCase));
byte[]? gameFont = null;
if (fontArchiveIndex >= 0)
{
    if (fontArchiveIndex + 1 >= args.Length ||
        args[fontArchiveIndex + 1].StartsWith("--"))
    {
        throw new ArgumentException(
            "--font-archive requires a path to 8X8D1.DAX.");
    }

    var path = Path.GetFullPath(args[fontArchiveIndex + 1]);
    try
    {
        var length = new FileInfo(path).Length;
        if (length > maximumArchiveBytes)
        {
            throw new InvalidDataException(
                $"Font archive exceeds the {maximumArchiveBytes}-byte limit.");
        }
        gameFont = new GameFontCodec().Read(File.ReadAllBytes(path));
        Console.WriteLine($"Loaded original game font from {path}.");
    }
    catch (Exception exception) when (
        exception is IOException or UnauthorizedAccessException or
            EndOfStreamException or InvalidDataException or FormatException or
            KeyNotFoundException or OverflowException or ArgumentException)
    {
        Console.Error.WriteLine(
            $"Could not load original game font from {path}: " +
            $"{exception.Message} Using the built-in fallback font.");
    }
}

var titleArchiveIndex = Array.FindIndex(
    args,
    argument => string.Equals(
        argument,
        "--title-archive",
        StringComparison.OrdinalIgnoreCase));
IReadOnlyList<DaxPicture>? titlePictures = null;
if (titleArchiveIndex >= 0)
{
    if (titleArchiveIndex + 1 >= args.Length ||
        args[titleArchiveIndex + 1].StartsWith("--"))
    {
        throw new ArgumentException(
            "--title-archive requires a path to TITLE.DAX.");
    }

    var path = Path.GetFullPath(args[titleArchiveIndex + 1]);
    try
    {
        var length = new FileInfo(path).Length;
        if (length > maximumArchiveBytes)
        {
            throw new InvalidDataException(
                $"Title archive exceeds the {maximumArchiveBytes}-byte limit.");
        }
        var archive = File.ReadAllBytes(path);
        var codec = new DaxPictureCodec();
        titlePictures =
        [
            codec.Read(archive, 1),
            codec.Read(archive, 2),
            codec.Read(archive, 3),
            codec.Read(archive, 4),
        ];
        Console.WriteLine($"Loaded original title screens from {path}.");
    }
    catch (Exception exception) when (
        exception is IOException or UnauthorizedAccessException or
            EndOfStreamException or InvalidDataException or FormatException or
            KeyNotFoundException or OverflowException or ArgumentException)
    {
        Console.Error.WriteLine(
            $"Could not load original title screens from {path}: " +
            $"{exception.Message} Using the text fallback.");
    }
}

MonoGameExplorationStart? explorationStart = null;
var geoArchiveIndex = Array.FindIndex(
    args,
    argument => string.Equals(
        argument,
        "--geo-archive",
        StringComparison.OrdinalIgnoreCase));
if (geoArchiveIndex >= 0)
{
    var pathValue = args.Length > geoArchiveIndex + 1
        ? args[geoArchiveIndex + 1]
        : throw new ArgumentException(
            "--geo-archive requires a path to GEO1.DAX, GEO2.DAX, or GEO3.DAX.");
    if (pathValue.StartsWith("--"))
    {
        throw new ArgumentException(
            "--geo-archive requires a path to a GEO DAX archive.");
    }

    var path = Path.GetFullPath(pathValue);
    var mapValue = OptionValue("--geo-map", "32");
    var xValue = OptionValue("--geo-x", "4");
    var yValue = OptionValue("--geo-y", "2");
    var facingValue = OptionValue("--geo-facing", "N");
    if (!byte.TryParse(
            mapValue,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var mapId) ||
        !int.TryParse(
            xValue,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var x) ||
        x is < 0 or > 15 ||
        !int.TryParse(
            yValue,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var y) ||
        y is < 0 or > 15)
    {
        throw new ArgumentException(
            "Geo map coordinates must be 0-15 and map ID must be 0-255.");
    }
    var facing = facingValue.Trim().ToUpperInvariant() switch
    {
        "N" => MapFacing.North,
        "E" => MapFacing.East,
        "S" => MapFacing.South,
        "W" => MapFacing.West,
        _ => throw new ArgumentException(
            "--geo-facing must be N, E, S, or W."),
    };

    try
    {
        var length = new FileInfo(path).Length;
        if (length > maximumArchiveBytes)
        {
            throw new InvalidDataException(
                $"GEO archive exceeds the {maximumArchiveBytes}-byte limit.");
        }
        var map = new DaxGeoMapCodec().Read(
            File.ReadAllBytes(path),
            mapId);
        explorationStart = new(
            map,
            x,
            y,
            facing,
            $"{Path.GetFileName(path)}:{mapId}");
        Console.WriteLine(
            $"Loaded original GEO map {mapId} from {path}.");
    }
    catch (Exception exception) when (
        exception is IOException or UnauthorizedAccessException or
            EndOfStreamException or InvalidDataException or FormatException or
            KeyNotFoundException or OverflowException or ArgumentException)
    {
        Console.Error.WriteLine(
            $"Could not load original GEO map from {path}: " +
            $"{exception.Message} Using the synthetic dungeon.");
    }
}

using var game = new KrynnGame(
    gameFont,
    titlePictures,
    explorationStart);
game.Run();

string OptionValue(string name, string defaultValue)
{
    var index = Array.FindIndex(
        args,
        argument => string.Equals(
            argument,
            name,
            StringComparison.OrdinalIgnoreCase));
    if (index < 0)
    {
        return defaultValue;
    }
    if (index + 1 >= args.Length ||
        args[index + 1].StartsWith("--"))
    {
        throw new ArgumentException($"{name} requires a value.");
    }
    return args[index + 1];
}
