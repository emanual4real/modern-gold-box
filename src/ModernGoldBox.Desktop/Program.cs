using System.Diagnostics;
using ModernGoldBox.Desktop;
using ModernGoldBox.Formats;
using ChampionsOfKrynn.MonoGame;
using DeathKnightsOfKrynn.MonoGame;
using PoolOfRadiance.MonoGame;

// MonoGame crashes opening a second window in one process, so the startup
// screen runs in a child process and the game gets this process's only window.
const string PickerFlag = "--show-game-picker";
const int FirstChoiceExitCode = 10;

// The same settings file the game reads: --config, else appsettings.json in the
// working directory, else beside the executable. The environment's file beside it
// (appsettings.Development.json) is laid over it; see AppSettingsLayers.Environment.
var settingsPath = Option("--config") ??
    new[] { Environment.CurrentDirectory, AppContext.BaseDirectory }
        .Select(directory => Path.Combine(directory, "appsettings.json"))
        .FirstOrDefault(File.Exists);

ApplyScreenshotDirectory();

// With a settings file but no game files, say where they go instead of failing to start a game.
// --content and --font-archive name game files directly.
if (settingsPath is not null && File.Exists(settingsPath) &&
    !args.Contains("--content", StringComparer.OrdinalIgnoreCase) &&
    !args.Contains("--font-archive", StringComparer.OrdinalIgnoreCase) &&
    GameCatalog.Installed(settingsPath, args).Count == 0)
{
    var folders = GameCatalog.Folders(settingsPath, args);
    Console.Error.WriteLine($"No games found. Copy your game files into the folders named in {Path.GetFullPath(settingsPath)}:");
    foreach (var (entry, folder) in folders)
    {
        Console.Error.WriteLine($"  {entry.Title}: {folder}");
    }
    using var screen = new NoGamesScreen(folders);
    screen.Run();
    return 0;
}

GameEntry? game;
var requested = Option("--game");
if (requested is not null)
{
    game = GameCatalog.Find(requested);
    if (!game.Playable)
    {
        Console.Error.WriteLine($"{game.Title} is not playable yet.");
        return 1;
    }
}
else if (args.Contains(PickerFlag))
{
    // The child process: show the startup screen and report the choice.
    var games = GameCatalog.Configured(settingsPath, args);
    using var picker = new GamePickerScreen(games, LoadFont(games));
    picker.Run();
    return picker.Chosen is { } chosen
        ? FirstChoiceExitCode + GameCatalog.All.ToList().FindIndex(entry => entry.Id == chosen.Id)
        : 0;
}
else
{
    var exitCode = PickInChildProcess();
    var index = exitCode - FirstChoiceExitCode;
    if (index < 0 || index >= GameCatalog.All.Count)
    {
        // 0 is the player quitting; anything else is the screen failing.
        return exitCode;
    }
    game = GameCatalog.All[index];
}

if (game?.Id == GameCatalog.ChampionsOfKrynn.Id)
{
    ChampionsOfKrynnApp.Run(args);
}
else if (game?.Id == GameCatalog.DeathKnightsOfKrynn.Id)
{
    var directory = Option("--content") ??
        GameCatalog.Configured(settingsPath, args)
            .FirstOrDefault(entry => entry.Id == game.Id)?.ContentDirectory;
    if (directory is null)
    {
        Console.Error.WriteLine(
            "Death Knights of Krynn content is not configured: set gameContent in appsettings.json or pass --content.");
        return 1;
    }
    DeathKnightsOfKrynnApp.Run(
        directory,
        new DkkOptions(
            Option("--party"),
            Option("--load"),
            SaveDirectory(),
            Sound: DkkSoundMode(),
            Music: DkkMusicCard(),
            SkipIntro: args.Contains("--skip-intro"),
            SkipCopyProtection: SkipsCopyProtection(),
            DeveloperUnlocked: DeveloperIsUnlocked(),
            ForeignImporters: [new ModernGoldBox.Import.ChampionsPartyImporter()]));
}
else if (game?.Id == GameCatalog.PoolOfRadiance.Id)
{
    var directory = Option("--content") ??
        GameCatalog.Configured(settingsPath, args)
            .FirstOrDefault(entry => entry.Id == game.Id)?.ContentDirectory;
    if (directory is null)
    {
        Console.Error.WriteLine("Pool of Radiance content is not configured: set gameContent in appsettings.json or pass --content.");
        return 1;
    }
    PoolOfRadianceApp.Run(directory, SaveDirectory(), args.Contains("--skip-intro"), DeveloperIsUnlocked(), DkkSoundMode());
}
return 0;

// sound.device in the settings file, or --sound-device: Off, Tandy, or any other card for the PC speaker (the effects' devices).
ModernGoldBox.Emulation.Audio.Effects.SoundMode DkkSoundMode() =>
    DeathKnightsOfKrynn.Audio.DeathKnightsSoundDevice.Parse(DkkSoundDevice());

// The same setting names the card the music plays on: AdLib (the default), Cms, Tandy, PcSpeaker or Roland (the PC speaker), or Off.
DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard? DkkMusicCard() =>
    DeathKnightsOfKrynn.Audio.DeathKnightsSoundDevice.ParseMusic(DkkSoundDevice());

// PORT DEFECT: the original asks nothing and finds its music card by probing the machine (music.pas, MUSIC.DAX driver);
// the card is a setting here, and defaults to AdLib, which a DOSBox machine with a Sound Blaster would have found. The
// effects stay on the PC speaker for it, as in the source (sounddrv.pas:46-74).
string DkkSoundDevice()
{
    var device = Option("--sound-device");
    if (device is null && settingsPath is not null && File.Exists(settingsPath))
    {
        using var document = System.Text.Json.JsonDocument.Parse(ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(settingsPath, args));
        if (document.RootElement.TryGetProperty("sound", out var sound) && sound.ValueKind == System.Text.Json.JsonValueKind.Object &&
            sound.TryGetProperty("device", out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String)
        {
            device = value.GetString();
        }
    }
    return device ?? "AdLib";
}

// Developer mode: --developer, or developer.unlocked in the settings file.
bool DeveloperIsUnlocked()
{
    var unlocked = args.Contains("--developer", StringComparer.OrdinalIgnoreCase);
    if (settingsPath is not null && File.Exists(settingsPath))
    {
        using var document = System.Text.Json.JsonDocument.Parse(ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(settingsPath, args));
        unlocked |= document.RootElement.TryGetProperty("developer", out var developer) &&
            developer.ValueKind == System.Text.Json.JsonValueKind.Object &&
            developer.TryGetProperty("unlocked", out var u) && u.ValueKind == System.Text.Json.JsonValueKind.True;
    }
    return unlocked;
}

// DECIDED (user, 2026-12-24): one setting for both games. developer.skipCopyProtection (true) in appsettings.json, or
// --skip-copy-protection, leaves out the copy protection: the startup journal question (copyprot.pas, DKK) and the
// every-tenth-save rule book question (camp.pas). No developer mode needed. Not set, both are asked as in the source.
bool SkipsCopyProtection()
{
    var skip = args.Contains("--skip-copy-protection", StringComparer.OrdinalIgnoreCase);
    if (settingsPath is not null && File.Exists(settingsPath))
    {
        using var document = System.Text.Json.JsonDocument.Parse(ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(settingsPath, args));
        if (document.RootElement.TryGetProperty("developer", out var developer) &&
            developer.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            skip |= developer.TryGetProperty("skipCopyProtection", out var s) && s.ValueKind == System.Text.Json.JsonValueKind.True;
        }
    }
    return skip;
}

// screenshots.directory in the settings file (relative to it), or --screenshot-directory: where F12 saves screenshots.
void ApplyScreenshotDirectory()
{
    var directory = Option("--screenshot-directory");
    var baseDirectory = Environment.CurrentDirectory;
    if (directory is null && settingsPath is not null && File.Exists(settingsPath))
    {
        using var document = System.Text.Json.JsonDocument.Parse(ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(settingsPath, args));
        if (document.RootElement.TryGetProperty("screenshots", out var screenshots) && screenshots.ValueKind == System.Text.Json.JsonValueKind.Object &&
            screenshots.TryGetProperty("directory", out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String)
        {
            directory = value.GetString();
            baseDirectory = Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
        }
    }
    if (!string.IsNullOrWhiteSpace(directory))
    {
        ModernGoldBox.MonoGame.GoldBoxHost.ScreenshotDirectory = Path.GetFullPath(directory, baseDirectory);
    }
}

// --save-directory, or saves.directory in the settings file (relative to it, as CoK reads it), or saves under the current directory.
// PORT DEFECT: the original keeps saves in the game's own directory; DKK ignored saves.directory until 2026-12-23, so a run started
// from another folder wrote a second saves folder there.
string SaveDirectory()
{
    if (Option("--save-directory") is { } given)
    {
        return given;
    }
    if (settingsPath is not null && File.Exists(settingsPath))
    {
        using var document = System.Text.Json.JsonDocument.Parse(ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(settingsPath, args));
        if (document.RootElement.TryGetProperty("saves", out var saves) && saves.ValueKind == System.Text.Json.JsonValueKind.Object &&
            saves.TryGetProperty("directory", out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return Path.GetFullPath(value.GetString()!, Path.GetDirectoryName(Path.GetFullPath(settingsPath))!);
        }
    }
    return Path.Combine(Environment.CurrentDirectory, "saves");
}

string? Option(string name)
{
    var index = Array.FindIndex(
        args,
        argument => argument.Equals(name, StringComparison.OrdinalIgnoreCase));
    if (index < 0)
    {
        return null;
    }
    return index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal)
        ? args[index + 1]
        : throw new ArgumentException($"{name} requires a value.");
}

int PickInChildProcess()
{
    var program = Environment.ProcessPath ??
        throw new InvalidOperationException("The application path is unknown.");
    var start = new ProcessStartInfo(program);
    // Started as "dotnet ModernGoldBox.Desktop.dll" rather than by its own executable.
    if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
    {
        start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
    }
    foreach (var argument in args)
    {
        start.ArgumentList.Add(argument);
    }
    start.ArgumentList.Add(PickerFlag);
    using var child = Process.Start(start) ??
        throw new InvalidOperationException("Could not start the game selection screen.");
    child.WaitForExit();
    return child.ExitCode;
}

// The startup screen borrows the first configured game's font, if it can be read.
static byte[]? LoadFont(IReadOnlyList<GameEntry> games)
{
    foreach (var directory in games.Select(entry => entry.ContentDirectory).OfType<string>())
    {
        var path = Path.Combine(directory, "8X8D1.DAX");
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length <= 1024 * 1024)
            {
                return new GameFontCodec().Read(File.ReadAllBytes(path));
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
                InvalidDataException or KeyNotFoundException or ArgumentException)
        {
            Console.Error.WriteLine($"Could not load the font from {path}: {exception.Message}");
        }
    }
    return null;
}
