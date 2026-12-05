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

using var game = new KrynnGame(gameFont, titlePictures);
game.Run();
