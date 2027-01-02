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
        PoolOfRadianceModule.GameId, "por", "Pool of Radiance", Playable: true);

    public static readonly IReadOnlyList<GameEntry> All = [ChampionsOfKrynn, DeathKnightsOfKrynn, PoolOfRadiance];

    /// <summary>The game named by id or short name.</summary>
    public static GameEntry Find(string name) =>
        All.FirstOrDefault(game =>
            game.Id.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            game.ShortName.Equals(name, StringComparison.OrdinalIgnoreCase)) ??
        throw new ArgumentException(
            $"Unknown game '{name}'. Use one of: {string.Join(", ", All.Select(game => game.ShortName))}.");

    /// <summary>
    /// The games whose content is installed. Champions of Krynn is listed
    /// when none is, since it can run from command-line paths or without content.
    /// </summary>
    public static IReadOnlyList<GameEntry> Configured(string? settingsPath, IReadOnlyList<string>? commandLine = null)
    {
        var installed = Installed(settingsPath, commandLine);
        return installed.Count > 0 ? installed : [ChampionsOfKrynn];
    }

    /// <summary>The games whose configured content directory holds game files (.DAX).</summary>
    public static IReadOnlyList<GameEntry> Installed(string? settingsPath, IReadOnlyList<string>? commandLine = null)
    {
        var anyCase = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
        return Folders(settingsPath, commandLine)
            .Select(folder => folder.Game with
            {
                ContentDirectory = Path.GetFullPath(folder.Configured, Path.GetDirectoryName(Path.GetFullPath(settingsPath!))!),
            })
            .Where(game => Directory.Exists(game.ContentDirectory) &&
                Directory.EnumerateFiles(game.ContentDirectory, "*.dax", anyCase).Any())
            .ToList();
    }

    /// <summary>Each game's content directory as the settings file writes it, installed or not.</summary>
    public static IReadOnlyList<(GameEntry Game, string Configured)> Folders(
        string? settingsPath,
        IReadOnlyList<string>? commandLine = null)
    {
        var folders = new List<(GameEntry, string)>();
        if (settingsPath is not null && File.Exists(settingsPath))
        {
            // The environment's file (appsettings.Development.json) is laid over the settings file.
            using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(settingsPath, commandLine ?? []));
            if (document.RootElement.TryGetProperty("gameContent", out var content) &&
                content.ValueKind == JsonValueKind.Object)
            {
                foreach (var game in All)
                {
                    if (content.TryGetProperty(game.Id, out var value) &&
                        value.GetString() is { Length: > 0 } configured)
                    {
                        folders.Add((game, configured));
                    }
                }
            }
        }
        return folders;
    }
}
