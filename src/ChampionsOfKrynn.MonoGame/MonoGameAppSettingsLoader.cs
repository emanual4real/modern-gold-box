using ChampionsOfKrynn.Audio;
using ChampionsOfKrynn.Formats.Saves;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameAppSettingsLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        UnmappedMemberHandling =
            JsonUnmappedMemberHandling.Disallow,
    };

    public static string[] LoadArguments(string[] commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        var explicitPath = Option(commandLine, "--config");
        var path = explicitPath is not null
            ? Path.GetFullPath(explicitPath)
            : FindDefaultPath();
        if (path is null)
        {
            return [];
        }
        if (!File.Exists(path))
        {
            if (explicitPath is not null)
            {
                throw new FileNotFoundException(
                    $"Configuration file was not found: {path}",
                    path);
            }
            return [];
        }

        // The environment's file (appsettings.Development.json) is laid over the settings file.
        var settings = JsonSerializer.Deserialize<MonoGameAppSettings>(
                ModernGoldBox.Formats.AppSettingsLayers.ReadMergedJson(path, commandLine),
                JsonOptions) ??
            throw new InvalidDataException(
                $"Configuration file is empty: {path}");
        ValidateRequiredSettings(settings, commandLine, path);
        Console.WriteLine($"Loaded app configuration from {path}.");
        return ToArguments(settings, Path.GetDirectoryName(path)!, commandLine);
    }

    private static void ValidateRequiredSettings(
        MonoGameAppSettings settings,
        string[] commandLine,
        string path)
    {
        if (string.IsNullOrWhiteSpace(settings.Saves.Directory) &&
            !HasOption(commandLine, "--save-directory"))
        {
            throw new InvalidDataException(
                $"Missing saves.directory in {path}.");
        }
        if (string.IsNullOrWhiteSpace(ContentDirectory(settings)) &&
            !HasOption(commandLine, "--font-archive"))
        {
            throw new InvalidDataException(
                $"Missing gameContent.{KrynnSaveFileCodec.GameId} in {path}.");
        }
    }

    private static string? ContentDirectory(MonoGameAppSettings settings) =>
        settings.GameContent?.GetValueOrDefault(KrynnSaveFileCodec.GameId);

    private static string? FindDefaultPath()
    {
        var workingDirectory =
            Path.Combine(Environment.CurrentDirectory, "appsettings.json");
        if (File.Exists(workingDirectory))
        {
            return workingDirectory;
        }
        var applicationDirectory =
            Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        return File.Exists(applicationDirectory)
            ? applicationDirectory
            : null;
    }

    private static string[] ToArguments(
        MonoGameAppSettings settings,
        string baseDirectory,
        string[] commandLine)
    {
        var result = new List<string>();
        var saves = settings.Saves ?? new();
        var content = ContentDirectory(settings);
        AddPath(
            result,
            baseDirectory,
            "--save-directory",
            saves.Directory);
        if (!string.IsNullOrWhiteSpace(content))
        {
            var directory = Path.GetFullPath(
                content,
                baseDirectory);
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException(
                    $"Game content directory was not found: " +
                    directory);
            }
            AddContent(result, directory);
        }
        if (settings.Developer?.Unlocked == true)
        {
            result.Add("--developer");
            if (settings.Developer.SkipSaveRuleBookCheck)
            {
                result.Add("--skip-save-check");
            }
        }
        if (!string.IsNullOrWhiteSpace(settings.Sound?.Device))
        {
            if (!HasOption(commandLine, "--sound-device"))
            {
                SoundCardExtensions.Parse(settings.Sound.Device);
                result.Add("--sound-device");
                result.Add(settings.Sound.Device);
            }
        }
        var slowdown = settings.Developer?.CombatPresentationSlowdown ?? 1;
        if (double.IsNaN(slowdown) || slowdown < 1 || slowdown > 20)
        {
            throw new InvalidDataException(
                "developer.combatPresentationSlowdown must be from 1 to 20.");
        }
        if (slowdown != 1)
        {
            result.Add("--combat-presentation-slowdown");
            result.Add(slowdown.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
        }
        return result.ToArray();
    }

    private static void AddContent(
        List<string> arguments,
        string directory)
    {
        AddExisting(arguments, directory, "--font-archive", "8X8D1.DAX");
        AddExisting(arguments, directory, "--title-archive", "TITLE.DAX");
        AddExisting(arguments, directory, "--geo-archive", "GEO1.DAX");
        AddExisting(arguments, directory, "--ecl-archive", "ECL1.DAX");
        AddExisting(arguments, directory, "--pic-archive", "PIC1.DAX");
        AddExisting(arguments, directory, "--bigpic-archive", "BIGPIC1.DAX");
        AddExisting(arguments, directory, "--walldef-archive", "WALLDEF1.DAX");
        AddExisting(arguments, directory, "--sprite-archive", "SPRIT1.DAX");
        AddExisting(arguments, directory, "--sky-archive", "SKY.DAX");
        // The game ships no HEAD1 or BODY1 (disk 1's scripts stage no
        // portrait), but the other disks' portraits are found by the disk 1
        // name.
        AddDiskArchive(arguments, directory, "--head-archive", "HEAD");
        AddDiskArchive(arguments, directory, "--body-archive", "BODY");
        AddExisting(arguments, directory, "--items-file", "ITEMS");
        AddExisting(arguments, directory, "--treasure-archive", "ITEM1.DAX");
        AddExisting(arguments, directory, "--monster-character-archive", "MON1CHA.DAX");
        AddExisting(arguments, directory, "--monster-special-archive", "MON1SPC.DAX");
        AddExisting(arguments, directory, "--monster-item-archive", "MON1ITM.DAX");
        AddExistingGroup(
            arguments,
            directory,
            ("--dungeon-combat-tiles", "DUNGCOM.DAX"),
            ("--wilderness-combat-tiles", "WILDCOM.DAX"),
            ("--random-combat-tiles", "RANDCOM.DAX"));
        AddExisting(arguments, directory, "--combat-head-archive", "CHEAD.DAX");
        AddExisting(arguments, directory, "--combat-body-archive", "CBODY.DAX");
        AddExisting(arguments, directory, "--combat-enemy-archive", "CPIC1.DAX");
        AddExisting(arguments, directory, "--combat-generic-archive", "COMSPR.DAX");

        var hasDemo = AddExistingGroup(
            arguments,
            directory,
            ("--demo-geo-archive", "GEO2.DAX"),
            ("--demo-ecl-archive", "ECL2.DAX"),
            ("--demo-pic-archive", "PIC2.DAX"),
            ("--demo-walldef-archive", "WALLDEF2.DAX"),
            ("--demo-symbol-archive", "8X8D2.DAX"),
            ("--demo-monster-character-archive", "MON2CHA.DAX"),
            ("--demo-combat-enemy-archive", "CPIC2.DAX"));
        if (!hasDemo)
        {
            return;
        }
        AddExisting(arguments, directory, "--demo-monster-special-archive", "MON2SPC.DAX");
        AddExisting(arguments, directory, "--demo-monster-item-archive", "MON2ITM.DAX");
        AddExisting(arguments, directory, "--demo-sprite-archive", "SPRIT2.DAX");
        AddExisting(arguments, directory, "--demo-head-archive", "HEAD2.DAX");
        AddExisting(arguments, directory, "--demo-body-archive", "BODY2.DAX");
        AddExisting(arguments, directory, "--demo-bigpic-archive", "BIGPIC2.DAX");
    }

    private static void AddDiskArchive(
        List<string> arguments,
        string directory,
        string option,
        string name)
    {
        if (Enumerable.Range(1, 3).Any(disk =>
                File.Exists(Path.Combine(directory, $"{name}{disk}.DAX"))))
        {
            Add(arguments, option, Path.Combine(directory, $"{name}1.DAX"));
        }
    }

    private static void AddExisting(
        List<string> arguments,
        string directory,
        string option,
        string fileName)
    {
        var path = Path.Combine(directory, fileName);
        if (File.Exists(path))
        {
            Add(arguments, option, path);
        }
    }

    private static bool AddExistingGroup(
        List<string> arguments,
        string directory,
        params (string Option, string FileName)[] files)
    {
        if (files.Any(file =>
                !File.Exists(Path.Combine(directory, file.FileName))))
        {
            return false;
        }
        foreach (var file in files)
        {
            Add(
                arguments,
                file.Option,
                Path.Combine(directory, file.FileName));
        }
        return true;
    }

    private static void AddPath(
        List<string> arguments,
        string baseDirectory,
        string option,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        Add(
            arguments,
            option,
            Path.GetFullPath(value, baseDirectory));
    }

    private static void Add(
        List<string> arguments,
        string option,
        object? value)
    {
        if (value is null ||
            value is string text &&
            string.IsNullOrWhiteSpace(text))
        {
            return;
        }
        arguments.Add(option);
        arguments.Add(Convert.ToString(
            value,
            System.Globalization.CultureInfo.InvariantCulture)!);
    }

    private static string? Option(
        string[] arguments,
        string name)
    {
        var index = Array.FindIndex(
            arguments,
            argument => string.Equals(
                argument,
                name,
                StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return null;
        }
        if (index + 1 >= arguments.Length ||
            arguments[index + 1].StartsWith("--",
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"{name} requires a path.");
        }
        return arguments[index + 1];
    }

    private static bool HasOption(
        string[] arguments,
        string name) =>
        Array.Exists(
            arguments,
            argument => string.Equals(
                argument,
                name,
                StringComparison.OrdinalIgnoreCase));
}
