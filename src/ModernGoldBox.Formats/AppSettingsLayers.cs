using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModernGoldBox.Formats;

/// <summary>
/// The settings file with its environment's file laid over it, as .NET configuration does: appsettings.json, then
/// appsettings.Development.json beside it. Objects are merged key by key; any other value in the second file replaces the
/// first's.
/// </summary>
public static class AppSettingsLayers
{
    private static readonly JsonDocumentOptions Options = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>
    /// The environment name: <c>--environment</c> on the command line, else DOTNET_ENVIRONMENT, else ASPNETCORE_ENVIRONMENT, else
    /// Development in a Debug build and Production in a Release build.
    /// </summary>
    public static string Environment(IReadOnlyList<string> commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        var index = -1;
        for (var position = 0; position < commandLine.Count; position++)
        {
            if (string.Equals(commandLine[position], "--environment", StringComparison.OrdinalIgnoreCase))
            {
                index = position;
            }
        }

        if (index >= 0 && index + 1 < commandLine.Count && !string.IsNullOrWhiteSpace(commandLine[index + 1]))
        {
            return commandLine[index + 1].Trim();
        }

        foreach (var name in new[] { "DOTNET_ENVIRONMENT", "ASPNETCORE_ENVIRONMENT" })
        {
            if (System.Environment.GetEnvironmentVariable(name) is { Length: > 0 } value && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

#if DEBUG
        return "Development";
#else
        return "Production";
#endif
    }

    /// <summary>The file laid over <paramref name="path"/> for the environment: appsettings.json gives appsettings.Development.json.</summary>
    public static string OverlayPath(string path, string environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);
        var directory = Path.GetDirectoryName(path);
        var name = Path.GetFileNameWithoutExtension(path) + "." + environment + Path.GetExtension(path);
        return directory is { Length: > 0 } ? Path.Combine(directory, name) : name;
    }

    /// <summary>
    /// The settings JSON: the file at <paramref name="path"/> with the environment's file laid over it when that file exists. Comments and
    /// trailing commas are accepted in both and removed from the result.
    /// </summary>
    public static string ReadMergedJson(string path, string environment)
    {
        var merged = Parse(File.ReadAllText(path), path);
        var overlayPath = OverlayPath(path, environment);
        if (!string.Equals(Path.GetFullPath(overlayPath), Path.GetFullPath(path), StringComparison.Ordinal) && File.Exists(overlayPath))
        {
            merged = Merge(merged, Parse(File.ReadAllText(overlayPath), overlayPath));
        }

        return merged.ToJsonString();
    }

    /// <summary><see cref="ReadMergedJson"/> for the command line's environment.</summary>
    public static string ReadMergedJson(string path, IReadOnlyList<string> commandLine) =>
        ReadMergedJson(path, Environment(commandLine));

    private static JsonNode Parse(string text, string path) =>
        JsonNode.Parse(text, documentOptions: Options) ??
        throw new InvalidDataException($"Configuration file is empty: {path}");

    private static JsonNode Merge(JsonNode baseNode, JsonNode overlay)
    {
        if (baseNode is not JsonObject baseObject || overlay is not JsonObject overlayObject)
        {
            return overlay;
        }

        foreach (var (key, value) in overlayObject.ToArray())
        {
            overlayObject.Remove(key);
            if (baseObject[key] is JsonObject existing && value is JsonObject nested)
            {
                Merge(existing, nested);
            }
            else
            {
                baseObject[key] = value;
            }
        }

        return baseObject;
    }
}
