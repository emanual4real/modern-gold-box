using ModernGoldBox.Formats;
using System.Text.Json;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Characters;
using PoolOfRadiance.Core;

namespace ModernGoldBox.Desktop;

/// <summary>A game the application knows about.</summary>
public sealed record GameEntry(
    string Id,
    string ShortName,
    string Title,
    bool Playable,
    string? ContentDirectory = null);

/// <summary>The known games and where their content is configured to be.</summary>
public static class GameCatalog
{
    public static readonly GameEntry ChampionsOfKrynn = new(
        KrynnSaveFileCodec.GameId, "cok", "Champions of Krynn", Playable: true);

    public static readonly GameEntry DeathKnightsOfKrynn = new(
        DeathKnightsCharacterFileCodec.GameId, "dkk", "Death Knights of Krynn", Playable: true);

    public static readonly GameEntry PoolOfRadiance = new(
        PoolOfRadianceModule.GameId, "por", "Pool of Radiance", Playable: false);

    public static readonly IReadOnlyList<GameEntry> All = [ChampionsOfKrynn, DeathKnightsOfKrynn, PoolOfRadiance];

    /// <summary>The game named by id or short name.</summary>
    public static GameEntry Find(string name) =>
        All.FirstOrDefault(game =>
            game.Id.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            game.ShortName.Equals(name, StringComparison.OrdinalIgnoreCase)) ??
        throw new ArgumentException(
            $"Unknown game '{name}'. Use one of: {string.Join(", ", All.Select(game => game.ShortName))}.");

    /// <summary>
    /// The games whose content directory exists. Champions of Krynn is listed
    /// when none does, since it can run from command-line paths or without content.
    /// </summary>
    public static IReadOnlyList<GameEntry> Configured(string? settingsPath, IReadOnlyList<string>? commandLine = null)
    {
        var configured = new List<GameEntry>();
        if (settingsPath is not null && File.Exists(settingsPath))
        {
            // The environment's file (appsettings.Development.json) is laid over the settings file.
            using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(settingsPath, commandLine ?? []));
            var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
            if (document.RootElement.TryGetProperty("gameContent", out var content) &&
                content.ValueKind == JsonValueKind.Object)
            {
                foreach (var game in All)
                {
                    if (content.TryGetProperty(game.Id, out var value) &&
                        value.GetString() is { Length: > 0 } relative &&
                        Path.GetFullPath(relative, baseDirectory) is var directory &&
                        Directory.Exists(directory))
                    {
                        configured.Add(game with { ContentDirectory = directory });
                    }
                }
            }
        }
        return configured.Count > 0 ? configured : [ChampionsOfKrynn];
    }
}
