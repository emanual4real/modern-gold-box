using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModernGoldBox.Formats;

/// <summary>
/// Reads and writes the JSON files of the modern save format. The header
/// (<see cref="SaveHeader"/>) comes first and the game's own fields follow
/// it, so a reader can tell whose file it is before it reads anything else.
/// Each game defines its own payload and version.
/// </summary>
public static class SaveEnvelope
{
    /// <summary>Format name of a slot save (the world and the party).</summary>
    public const string SaveFormat = "modern-gold-box.save";

    /// <summary>Format name of a roster character file.</summary>
    public const string CharacterFormat = "modern-gold-box.character";

    /// <summary>The longest file the reader accepts, in bytes.</summary>
    public const int DefaultMaximumLength = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        MaxDepth = 32,
    };

    public static byte[] Write<TPayload>(
        SaveHeader header,
        TPayload payload,
        JsonSerializerOptions? options = null,
        int maximumLength = DefaultMaximumLength)
        where TPayload : notnull
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(payload);
        options ??= DefaultOptions;
        if (header.Version < 1 ||
            string.IsNullOrWhiteSpace(header.Format) ||
            string.IsNullOrWhiteSpace(header.Game))
        {
            throw new ArgumentException(
                "A save header needs a format, a game and a version of 1 or more.",
                nameof(header));
        }

        var fields = JsonSerializer.SerializeToNode(payload, options)
            as JsonObject ??
            throw new ArgumentException(
                "A save payload must serialize to a JSON object.",
                nameof(payload));
        var names = HeaderNames(options);
        foreach (var name in new[] { names.Format, names.Version, names.Game })
        {
            if (fields.ContainsKey(name))
            {
                throw new ArgumentException(
                    $"The payload may not define the header field '{name}'.",
                    nameof(payload));
            }
        }

        var (format, version, game) = HeaderNames(options);
        var file = new JsonObject
        {
            [format] = header.Format,
            [version] = header.Version,
            [game] = header.Game,
        };
        foreach (var (name, value) in fields.ToArray())
        {
            fields.Remove(name);
            file[name] = value;
        }

        var data = JsonSerializer.SerializeToUtf8Bytes(file, options);
        if (data.Length > maximumLength)
        {
            throw new InvalidDataException(
                "The save file exceeds its size limit.");
        }

        return data;
    }

    /// <summary>
    /// Reads a file written by <see cref="Write{TPayload}"/>. The file must
    /// be of the expected format and game, and of a version from 1 to
    /// <paramref name="currentVersion"/>; anything else is rejected before
    /// the game's fields are read. When <paramref name="upgrade"/> is given and
    /// the file is older than <paramref name="currentVersion"/>, it receives the
    /// file's version and its whole JSON object and returns the object as the
    /// current version writes it; the game's fields are read from that.
    /// </summary>
    public static (SaveHeader Header, TPayload Payload) Read<TPayload>(
        ReadOnlySpan<byte> data,
        string expectedFormat,
        string expectedGame,
        int currentVersion,
        JsonSerializerOptions? options = null,
        int maximumLength = DefaultMaximumLength,
        Func<int, JsonObject, JsonObject>? upgrade = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedFormat);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedGame);
        if (data.Length > maximumLength)
        {
            throw new InvalidDataException(
                "The save file exceeds its size limit.");
        }

        options ??= DefaultOptions;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(data.ToArray(), DocumentOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "The save file is not valid JSON.",
                exception);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(
                    "The save file is not a JSON object.");
            }

            var (formatName, versionName, gameName) = HeaderNames(options);
            var header = new SaveHeader(
                ReadString(document.RootElement, formatName),
                ReadVersion(document.RootElement, versionName),
                ReadString(document.RootElement, gameName));
            if (header.Format != expectedFormat)
            {
                throw new InvalidDataException(
                    $"The file format '{header.Format}' is not '{expectedFormat}'.");
            }

            if (header.Game != expectedGame)
            {
                throw new InvalidDataException(
                    $"The file belongs to the game '{header.Game}', not '{expectedGame}'.");
            }

            if (header.Version < 1 || header.Version > currentVersion)
            {
                throw new InvalidDataException(
                    $"Unsupported save version {header.Version}.");
            }

            TPayload? payload;
            try
            {
                if (upgrade is not null && header.Version < currentVersion)
                {
                    var root = JsonNode.Parse(
                        document.RootElement.GetRawText(),
                        documentOptions: DocumentOptions) as JsonObject ??
                        throw new InvalidDataException(
                            "The save file is not a JSON object.");
                    payload = upgrade(header.Version, root).Deserialize<TPayload>(options);
                }
                else
                {
                    payload = document.RootElement.Deserialize<TPayload>(options);
                }
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    "The save file's game fields are not valid.",
                    exception);
            }

            return (
                header,
                payload ?? throw new InvalidDataException(
                    "The save file has no game fields."));
        }
    }

    private static (string Format, string Version, string Game) HeaderNames(
        JsonSerializerOptions options)
    {
        string Name(string name) =>
            options.PropertyNamingPolicy?.ConvertName(name) ?? name;
        return (Name("Format"), Name("Version"), Name("Game"));
    }

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidDataException(
                $"The save header has no '{name}'.");

    private static int ReadVersion(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var version)
            ? version
            : throw new InvalidDataException(
                $"The save header has no '{name}'.");
}
