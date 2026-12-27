using ChampionsOfKrynn.Audio;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>Loads Champions of Krynn from the command line and settings, and runs it.</summary>
public static class ChampionsOfKrynnApp
{
    public static void Run(string[] args)
    {
        const long maximumArchiveBytes = 1024 * 1024;
        const byte newGameMapId = 32;
        const byte newGameEclId = 36;
        const int newGameX = 7;
        const int newGameY = 13;
        const string newGameFacing = "E";

        var commandLine = args;
        args = [..commandLine, ..MonoGameAppSettingsLoader.LoadArguments(commandLine)];

        CampSession? loadedCamp = null;
        var gameDisk = new GameDisk();
        var diskArchives = new DiskArchives(gameDisk, path => ReadBoundedArchive(path));
        // Replaces the original's developer password (ParamStr(2) = cmpStr).
        var developerUnlocked = Array.Exists(
            args,
            argument => string.Equals(
                argument,
                "--developer",
                StringComparison.OrdinalIgnoreCase));
        // DECIDED (user, 2026-12-24): --skip-copy-protection (developer.skipCopyProtection) leaves out the startup journal
        // question and the rule book question on camp saves; no developer mode needed.
        var skipCopyProtection = Array.Exists(
            args,
            argument => string.Equals(
                argument,
                "--skip-copy-protection",
                StringComparison.OrdinalIgnoreCase));
        // A testing aid: combat presentation runs this many times slower.
        var combatPresentationSlowdown = double.Parse(
            OptionValue("--combat-presentation-slowdown", "1"),
            System.Globalization.CultureInfo.InvariantCulture);
        if (double.IsNaN(combatPresentationSlowdown) ||
            combatPresentationSlowdown < 1 ||
            combatPresentationSlowdown > 20)
        {
            throw new ArgumentOutOfRangeException(
                "--combat-presentation-slowdown",
                "The combat presentation slowdown must be from 1 to 20.");
        }
        // KRYNN.CFG's sound line (gameboot.pas:194-201); the port defaults to AdLib.
        var soundCard = SoundCardExtensions.Parse(
            OptionValue("--sound-device", nameof(SoundCard.AdLib)));
        var saveDirectory = OptionValue(
            "--save-directory",
            string.Empty);
        var loadedSlot = OptionValue(
            "--load-slot",
            string.Empty);
        if (loadedSlot.Length > 0)
        {
            if (loadedSlot.Length != 1 ||
                loadedSlot[0] is < 'A' or > 'J')
            {
                throw new ArgumentException(
                    "--load-slot must be one letter A through J.");
            }
            if (string.IsNullOrWhiteSpace(saveDirectory))
            {
                throw new ArgumentException(
                    "--load-slot requires --save-directory.");
            }
            loadedCamp = new PartySaveReader().Read(
                Path.GetFullPath(saveDirectory),
                loadedSlot[0]);
            Console.WriteLine(
                $"Loaded party save {loadedSlot} from {saveDirectory}.");
        }

        var fontArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--font-archive",
                StringComparison.OrdinalIgnoreCase));
        byte[]? gameFont = null;
        Func<byte, DaxPicture>? symbolLoader = null;
        DaxPicture? borderSymbols = null;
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
                var archive = File.ReadAllBytes(path);
                gameFont = new GameFontCodec().Read(archive);
                var pictureCodec = new DaxPictureCodec();
                var symbols = diskArchives.Follow(path);
                // gameinit.pas:211-212 loads sets 202 and 203 once, on disk 1.
                symbolLoader = id => pictureCodec.Read(
                    id is 202 or 203 ? archive : symbols().Span,
                    id);
                borderSymbols = pictureCodec.Read(archive, 202);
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
        string? titleArchivePath = null;
        if (titleArchiveIndex >= 0)
        {
            if (titleArchiveIndex + 1 >= args.Length ||
                args[titleArchiveIndex + 1].StartsWith("--"))
            {
                throw new ArgumentException(
                    "--title-archive requires a path to TITLE.DAX.");
            }

            var path = Path.GetFullPath(args[titleArchiveIndex + 1]);
            titleArchivePath = path;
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

        // intro.pas:100-104 plays SOUND.DAX entry 1 through the MIDI.DAX driver for
        // the configured sound mode, from the folder that holds TITLE.DAX.
        TitleMusicData? titleMusicData = null;
        if (titleArchivePath is not null &&
            soundCard != SoundCard.Off &&
            Path.GetDirectoryName(titleArchivePath) is { } titleDirectory)
        {
            var midiPath = FindGameFile(titleDirectory, "MIDI.DAX");
            var soundPath = FindGameFile(titleDirectory, "SOUND.DAX");
            if (midiPath is null || soundPath is null)
            {
                Console.Error.WriteLine(
                    $"MIDI.DAX or SOUND.DAX not found in {titleDirectory}; " +
                    "the title music is unavailable.");
            }
            else
            {
                try
                {
                    if (new FileInfo(midiPath).Length > maximumArchiveBytes ||
                        new FileInfo(soundPath).Length > maximumArchiveBytes)
                    {
                        throw new InvalidDataException(
                            $"An audio archive exceeds the {maximumArchiveBytes}-byte limit.");
                    }

                    var audio = new DaxAudioCatalog(
                        File.ReadAllBytes(midiPath),
                        File.ReadAllBytes(soundPath));
                    titleMusicData = new(
                        soundCard,
                        audio.ReadDriver((byte)soundCard),
                        audio.ReadSound(1));
                    Console.WriteLine(
                        $"Loaded the {soundCard} title music from {titleDirectory}.");
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or
                        EndOfStreamException or InvalidDataException or
                        KeyNotFoundException or ArgumentException)
                {
                    Console.Error.WriteLine(
                        $"Could not load the title music from {titleDirectory}: " +
                        $"{exception.Message}");
                }
            }
        }

        MonoGameExplorationStart? explorationStart = null;
        Func<byte, DaxPicture>? campPictureLoader = null;
        Func<byte, GeoMap>? geoMapLoader = null;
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
            var mapValue = OptionValue(
                "--geo-map",
                newGameMapId.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            var xValue = OptionValue(
                "--geo-x",
                newGameX.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            var yValue = OptionValue(
                "--geo-y",
                newGameY.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            var facingValue = OptionValue(
                "--geo-facing",
                newGameFacing);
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
                var archive = File.ReadAllBytes(path);
                var codec = new DaxGeoMapCodec();
                var geo = diskArchives.Follow(path);
                geoMapLoader = id => codec.Read(geo().Span, id);
                var map = geoMapLoader(mapId);
                explorationStart = new(
                    map,
                    x,
                    y,
                    facing,
                    $"{Path.GetFileName(path)}:{mapId}",
                    MapLoader: geoMapLoader);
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
        if (explorationStart is null && loadedCamp?.WorldState is not null)
        {
            var world = loadedCamp.WorldState;
            explorationStart = new(
                new GeoMap(
                    new byte[256],
                    new byte[256],
                    new byte[256],
                    new byte[256]),
                world.MapX,
                world.MapY,
                (MapFacing)world.Facing,
                "RESTORED WORLD");
        }

        // The loaded save's script is on its disk.
        gameDisk.Restore((loadedCamp?.WorldState as KrynnWorldState)?.CurrentDisk ?? 1);

        var eclArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--ecl-archive",
                StringComparison.OrdinalIgnoreCase));
        if (eclArchiveIndex >= 0)
        {
            var pathValue = args.Length > eclArchiveIndex + 1
                ? args[eclArchiveIndex + 1]
                : throw new ArgumentException(
                    "--ecl-archive requires a path to an ECL DAX archive.");
            if (pathValue.StartsWith("--"))
            {
                throw new ArgumentException(
                    "--ecl-archive requires a path to an ECL DAX archive.");
            }
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--ecl-archive requires --geo-archive or --load-slot.");
            }

            var path = Path.GetFullPath(pathValue);
            var scriptValue = OptionValue(
                "--ecl-script",
                loadedCamp?.WorldState?.PreviousEclId.ToString() ??
                newGameEclId.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            if (!byte.TryParse(
                    scriptValue,
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var scriptId))
            {
                throw new ArgumentException(
                    "--ecl-script must be between 0 and 255.");
            }
            try
            {
                var length = new FileInfo(path).Length;
                if (length > maximumArchiveBytes)
                {
                    throw new InvalidDataException(
                        $"ECL archive exceeds the {maximumArchiveBytes}-byte limit.");
                }
                var archive = File.ReadAllBytes(path);
                var codec = new DaxEclScriptCodec(KrynnEclOpcodes.Layout);
                var ecl = diskArchives.Follow(path);
                Func<byte, EclScript> scriptLoader =
                    id => codec.Read(ecl().Span, id);
                var script = scriptLoader(scriptId);
                explorationStart = explorationStart with
                {
                    SceneScript = script,
                    ScriptLoader = scriptLoader,
                };
                Console.WriteLine(
                    $"Loaded original ECL script {scriptId} from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not load original ECL script from {path}: " +
                    $"{exception.Message} Continuing without ECL events.");
            }
        }

        var pictureArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--pic-archive",
                StringComparison.OrdinalIgnoreCase));
        if (pictureArchiveIndex >= 0)
        {
            var pathValue = args.Length > pictureArchiveIndex + 1
                ? args[pictureArchiveIndex + 1]
                : throw new ArgumentException(
                    "--pic-archive requires a path to a PIC DAX archive.");
            if (pathValue.StartsWith("--"))
            {
                throw new ArgumentException(
                    "--pic-archive requires a path to a PIC DAX archive.");
            }
            var path = Path.GetFullPath(pathValue);
            try
            {
                var length = new FileInfo(path).Length;
                if (length > maximumArchiveBytes)
                {
                    throw new InvalidDataException(
                        $"Picture archive exceeds the {maximumArchiveBytes}-byte limit.");
                }
                var archive = File.ReadAllBytes(path);
                var codec = new DaxPictureAnimationCodec();
                var pictures = diskArchives.Follow(path);
                campPictureLoader = id => codec.Read(pictures().Span, id);
                if (explorationStart is not null)
                {
                    explorationStart = explorationStart with
                    {
                        PictureLoader = campPictureLoader,
                    };
                }
                Console.WriteLine(
                    $"Loaded original ECL picture archive from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the ECL picture archive at {path}: " +
                    $"{exception.Message} Picture events will report as unsupported.");
            }
        }

        var bigPictureArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--bigpic-archive",
                StringComparison.OrdinalIgnoreCase));
        if (bigPictureArchiveIndex >= 0)
        {
            var path = Path.GetFullPath(
                RequiredOptionPath(
                    "--bigpic-archive",
                    "BIGPIC<n>.DAX"));
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--bigpic-archive requires a configured --geo-archive or --load-slot.");
            }
            try
            {
                var length = new FileInfo(path).Length;
                if (length > maximumArchiveBytes)
                {
                    throw new InvalidDataException(
                        $"Big-picture archive exceeds the {maximumArchiveBytes}-byte limit.");
                }
                var archive = File.ReadAllBytes(path);
                var codec = new DaxPictureCodec();
                var cursorPath =
                    Path.Combine(
                        Path.GetDirectoryName(path)!,
                        "CURSOR.DAX");
                DaxPicture? cursor = File.Exists(cursorPath)
                    ? codec.Read(
                        File.ReadAllBytes(cursorPath),
                        1)
                    : null;
                var regularPictureLoader =
                    explorationStart.PictureLoader;
                var bigPictures = diskArchives.Follow(path);
                explorationStart = explorationStart with
                {
                    PictureLoader = id =>
                        id >= 112
                            ? codec.Read(bigPictures().Span, id)
                            : regularPictureLoader?.Invoke(id) ??
                              throw new KeyNotFoundException(
                                  $"PIC entry {id} has no configured archive."),
                    CursorPicture = cursor,
                };
                Console.WriteLine(
                    $"Loaded original ECL big-picture archive from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the ECL big-picture archive at {path}: " +
                    $"{exception.Message} Big-picture events will report as unsupported.");
            }
        }

        var wallSetArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--walldef-archive",
                StringComparison.OrdinalIgnoreCase));
        if (wallSetArchiveIndex >= 0)
        {
            var pathValue = args.Length > wallSetArchiveIndex + 1
                ? args[wallSetArchiveIndex + 1]
                : throw new ArgumentException(
                    "--walldef-archive requires a path to a WALLDEF DAX archive.");
            if (pathValue.StartsWith("--"))
            {
                throw new ArgumentException(
                    "--walldef-archive requires a path to a WALLDEF DAX archive.");
            }
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--walldef-archive requires a configured --geo-archive.");
            }

            var path = Path.GetFullPath(pathValue);
            try
            {
                var length = new FileInfo(path).Length;
                if (length > maximumArchiveBytes)
                {
                    throw new InvalidDataException(
                        $"Wall-definition archive exceeds the {maximumArchiveBytes}-byte limit.");
                }
                var archive = File.ReadAllBytes(path);
                var codec = new DaxWallSetCodec();
                var walls = diskArchives.Follow(path);
                explorationStart = explorationStart with
                {
                    WallSetLoader = id => codec.Read(walls().Span, id),
                    SymbolLoader = symbolLoader,
                };
                Console.WriteLine(
                    $"Loaded original ECL wall sets from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the wall-definition archive at {path}: " +
                    $"{exception.Message} LOAD PIECES will report as unsupported.");
            }
        }

        // portrait.pas:LoadPortraitBufs: the HEAD<n> and BODY<n> pictures of the
        // portraits eclmenu.pas:DisplayPortrait shows.
        foreach (var (option, fileName, isHead) in new[]
                 {
                     ("--head-archive", "HEAD<n>.DAX", true),
                     ("--body-archive", "BODY<n>.DAX", false),
                 })
        {
            if (Array.FindIndex(
                    args,
                    argument => string.Equals(
                        argument,
                        option,
                        StringComparison.OrdinalIgnoreCase)) < 0)
            {
                continue;
            }
            var path = Path.GetFullPath(RequiredOptionPath(option, fileName));
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    $"{option} requires a configured --geo-archive.");
            }
            try
            {
                var portraits = diskArchives.Follow(path);
                var codec = new DaxPictureCodec();
                Func<byte, DaxPicture> loader =
                    id => codec.Read(portraits().Span, id);
                explorationStart = isHead
                    ? explorationStart with { HeadLoader = loader }
                    : explorationStart with { BodyLoader = loader };
                Console.WriteLine(
                    $"Portrait pictures follow the current disk beside {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the portrait archive at {path}: " +
                    $"{exception.Message} Portraits will report \"head not found\".");
            }
        }

        // gameinit.pas:217-219: the sun, north sky and horizon pictures of the 3D
        // view.
        if (Array.FindIndex(
                args,
                argument => string.Equals(
                    argument,
                    "--sky-archive",
                    StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var path = Path.GetFullPath(
                RequiredOptionPath(
                    "--sky-archive",
                    "SKY.DAX"));
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--sky-archive requires a configured --geo-archive.");
            }
            try
            {
                var archive = ReadBoundedArchive(path);
                var codec = new DaxPictureCodec();
                // Decode all three now, so a bad file is reported here and not
                // while drawing.
                var pictures = new byte[] { 250, 251, 252 }
                    .ToDictionary(id => id, id => codec.Read(archive, id));
                explorationStart = explorationStart with
                {
                    SkyLoader = id => pictures[id],
                };
                Console.WriteLine(
                    $"Loaded original sky pictures from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the sky archive at {path}: " +
                    $"{exception.Message} Sky pictures will not be drawn.");
            }
        }

        // portrait.pas:LoadAnimation('SPRIT', ...): the encounter sprites that
        // eclmenu.pas:DisplayMonster shows in the 3D view.
        if (Array.FindIndex(
                args,
                argument => string.Equals(
                    argument,
                    "--sprite-archive",
                    StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var path = Path.GetFullPath(
                RequiredOptionPath(
                    "--sprite-archive",
                    "SPRIT<n>.DAX"));
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--sprite-archive requires a configured --geo-archive.");
            }
            try
            {
                _ = ReadBoundedArchive(path);
                var sprites = diskArchives.Follow(path);
                var codec = new DaxSpriteAnimationCodec();
                explorationStart = explorationStart with
                {
                    SpriteLoader = id => codec.Read(sprites().Span, id),
                };
                Console.WriteLine(
                    $"Loaded original encounter sprites from {path}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the sprite archive at {path}: " +
                    $"{exception.Message} Encounter sprites will not be drawn.");
            }
        }

        BaseItemCatalog? itemCatalog = null;
        var itemsFileIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--items-file",
                StringComparison.OrdinalIgnoreCase));
        if (itemsFileIndex >= 0)
        {
            var itemsPath = RequiredOptionPath(
                "--items-file",
                "ITEMS");
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--items-file requires a configured --geo-archive.");
            }
            try
            {
                itemCatalog = new BaseItemCatalogReader()
                    .Read(itemsPath);
                explorationStart = explorationStart with
                {
                    ItemCatalog = itemCatalog,
                };
                Console.WriteLine(
                    $"Loaded original item definitions from {itemsPath}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or
                    ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not load original item definitions from " +
                    $"{itemsPath}: {exception.Message} " +
                    "Combat will use fallback weapon profiles.");
            }
        }

        if (loadedCamp is not null)
        {
            // saveload.pas:LoadGame loads each member through LoadChar (lines
            // 677-684), which ends with RecalcStats and RecalcClassStats (lines
            // 511-512). The slot is read before the item catalog, so the
            // recalculation runs here.
            var loadRecalculation =
                new ChampionsOfKrynn.Core.Characters.LoadedCharacterRecalculation(
                    itemCatalog);
            foreach (var member in loadedCamp.Party.Members)
            {
                loadRecalculation.Recalculate(member);
            }
        }

        var treasureArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--treasure-archive",
                StringComparison.OrdinalIgnoreCase));
        if (treasureArchiveIndex >= 0)
        {
            var treasurePath = RequiredOptionPath(
                "--treasure-archive",
                "ITEM<n>.DAX");
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--treasure-archive requires a configured --geo-archive.");
            }
            try
            {
                var length = new FileInfo(treasurePath).Length;
                if (length > maximumArchiveBytes)
                {
                    throw new InvalidDataException(
                        $"Treasure archive exceeds the {maximumArchiveBytes}-byte limit.");
                }
                var treasure = diskArchives.Follow(treasurePath);
                var codec = new DaxItemBlockCodec();
                var nextItemId = 1_000_000;
                explorationStart = explorationStart with
                {
                    FixedTreasureLoader = id =>
                    {
                        var loaded = codec.Read(
                            treasure().Span,
                            id,
                            nextItemId);
                        nextItemId = checked(
                            nextItemId + loaded.Count);
                        return loaded;
                    },
                };
                Console.WriteLine(
                    $"Loaded original fixed treasure blocks from {treasurePath}.");
            }
            catch (Exception exception) when (
                exception is IOException or
                    UnauthorizedAccessException or
                    EndOfStreamException or
                    InvalidDataException or
                    FormatException or
                    KeyNotFoundException or
                    OverflowException or
                    ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not prepare the treasure archive at " +
                    $"{treasurePath}: {exception.Message} " +
                    "ECL TREASURE fixed blocks will report as unsupported.");
            }
        }

        var monsterCharacterArchiveIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--monster-character-archive",
                StringComparison.OrdinalIgnoreCase));
        if (monsterCharacterArchiveIndex >= 0)
        {
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "--monster-character-archive requires a configured --geo-archive.");
            }

            var characterPath = RequiredOptionPath(
                "--monster-character-archive",
                "MON1CHA.DAX");
            var specialPath = OptionalOptionPath(
                "--monster-special-archive");
            var itemPath = OptionalOptionPath(
                "--monster-item-archive");
            try
            {
                Func<ReadOnlyMemory<byte>> Optional(string? path) => path is null
                    ? () => ReadOnlyMemory<byte>.Empty
                    : diskArchives.Follow(path);
                var characters = diskArchives.Follow(characterPath);
                var specials = Optional(specialPath);
                var monsterItems = Optional(itemPath);
                explorationStart = explorationStart with
                {
                    CreatureCatalog = new DiskCreatureCatalog(
                        gameDisk,
                        () => new DaxEclCreatureCatalog(
                            characters(),
                            specials(),
                            monsterItems())),
                };
                Console.WriteLine(
                    $"Loaded original ECL monster catalog from {characterPath}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not load the ECL monster catalog from " +
                    $"{characterPath}: {exception.Message} " +
                    "Combat will remain unavailable until a valid catalog is configured.");
            }
        }

        var dungeonTilesIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--dungeon-combat-tiles",
                StringComparison.OrdinalIgnoreCase));
        var randomTilesIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--random-combat-tiles",
                StringComparison.OrdinalIgnoreCase));
        var wildernessTilesIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--wilderness-combat-tiles",
                StringComparison.OrdinalIgnoreCase));
        if (dungeonTilesIndex >= 0 ||
            wildernessTilesIndex >= 0 ||
            randomTilesIndex >= 0)
        {
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "Combat tiles require a configured --geo-archive.");
            }
            var dungeonPath = RequiredOptionPath(
                "--dungeon-combat-tiles",
                "DUNGCOM.DAX");
            var wildernessPath = RequiredOptionPath(
                "--wilderness-combat-tiles",
                "WILDCOM.DAX");
            var randomPath = RequiredOptionPath(
                "--random-combat-tiles",
                "RANDCOM.DAX");
            try
            {
                var codec = new DaxPictureCodec();
                explorationStart = explorationStart with
                {
                    DungeonCombatTiles = codec.Read(
                        ReadBoundedArchive(dungeonPath),
                        1),
                    WildernessCombatTiles = codec.Read(
                        ReadBoundedArchive(wildernessPath),
                        1),
                    RandomCombatTiles = codec.Read(
                        ReadBoundedArchive(randomPath),
                        1),
                };
                Console.WriteLine(
                    "Loaded original combat tile sets from " +
                    $"{dungeonPath}, {wildernessPath} and {randomPath}.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or
                    FormatException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not load combat tile sets: {exception.Message} " +
                    "Using state-derived battlefield markers.");
            }
        }

        var headSpriteIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--combat-head-archive",
                StringComparison.OrdinalIgnoreCase));
        var bodySpriteIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--combat-body-archive",
                StringComparison.OrdinalIgnoreCase));
        var enemySpriteIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--combat-enemy-archive",
                StringComparison.OrdinalIgnoreCase));
        var genericSpriteIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--combat-generic-archive",
                StringComparison.OrdinalIgnoreCase));
        if (headSpriteIndex >= 0 ||
            bodySpriteIndex >= 0 ||
            enemySpriteIndex >= 0 ||
            genericSpriteIndex >= 0)
        {
            if (explorationStart is null)
            {
                throw new ArgumentException(
                    "Combat sprites require a configured --geo-archive.");
            }
            try
            {
                var codec = new DaxPictureCodec();
                var head = headSpriteIndex >= 0
                    ? ReadBoundedArchive(OptionalOptionPath(
                        "--combat-head-archive")!)
                    : null;
                var body = bodySpriteIndex >= 0
                    ? ReadBoundedArchive(OptionalOptionPath(
                        "--combat-body-archive")!)
                    : null;
                var enemy = enemySpriteIndex >= 0
                    ? diskArchives.Follow(OptionalOptionPath(
                        "--combat-enemy-archive")!)
                    : null;
                var generic = genericSpriteIndex >= 0
                    ? ReadBoundedArchive(OptionalOptionPath(
                        "--combat-generic-archive")!)
                    : null;
                explorationStart = explorationStart with
                {
                    CombatSprites = new(
                        head is null
                            ? null
                            : id => codec.Read(head, id),
                        body is null
                            ? null
                            : id => codec.Read(body, id),
                        enemy is null
                            ? null
                            : id => codec.Read(enemy().Span, id),
                        generic is null
                            ? null
                            : id => codec.Read(generic, id)),
                };
                Console.WriteLine(
                    "Loaded original combat sprite resources.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or
                    FormatException or ArgumentException or
                    KeyNotFoundException)
            {
                Console.Error.WriteLine(
                    $"Could not load combat sprites: {exception.Message} " +
                    "Using combat markers.");
            }
        }

        MonoGameExplorationStart? demoExplorationStart = null;
        var demoGeoIndex = Array.FindIndex(
            args,
            argument => string.Equals(
                argument,
                "--demo-geo-archive",
                StringComparison.OrdinalIgnoreCase));
        if (demoGeoIndex >= 0)
        {
            var geoPath = RequiredOptionPath(
                "--demo-geo-archive",
                "GEO2.DAX");
            var eclPath = RequiredOptionPath(
                "--demo-ecl-archive",
                "ECL2.DAX");
            var picturePath = RequiredOptionPath(
                "--demo-pic-archive",
                "PIC2.DAX");
            var wallPath = RequiredOptionPath(
                "--demo-walldef-archive",
                "WALLDEF2.DAX");
            var symbolPath = RequiredOptionPath(
                "--demo-symbol-archive",
                "8X8D2.DAX");
            var monsterPath = RequiredOptionPath(
                "--demo-monster-character-archive",
                "MON2CHA.DAX");
            var enemySpritePath = RequiredOptionPath(
                "--demo-combat-enemy-archive",
                "CPIC2.DAX");
            var specialPath = OptionalOptionPath(
                "--demo-monster-special-archive");
            var itemPath = OptionalOptionPath(
                "--demo-monster-item-archive");
            var demoSpritePath = OptionalOptionPath(
                "--demo-sprite-archive");
            var demoHeadPath = OptionalOptionPath(
                "--demo-head-archive");
            var demoBodyPath = OptionalOptionPath(
                "--demo-body-archive");
            var demoBigPicturePath = OptionalOptionPath(
                "--demo-bigpic-archive");
            try
            {
                var geoArchive = ReadBoundedArchive(geoPath);
                var eclArchive = ReadBoundedArchive(eclPath);
                var pictureArchive = ReadBoundedArchive(picturePath);
                var wallArchive = ReadBoundedArchive(wallPath);
                var symbolArchive = ReadBoundedArchive(symbolPath);
                var characterArchive = ReadBoundedArchive(monsterPath);
                var specialArchive = specialPath is null
                    ? ReadOnlyMemory<byte>.Empty
                    : ReadBoundedArchive(specialPath);
                var monsterItemArchive = itemPath is null
                    ? ReadOnlyMemory<byte>.Empty
                    : ReadBoundedArchive(itemPath);
                var enemySpriteArchive =
                    ReadBoundedArchive(enemySpritePath);
                var demoSpriteArchive = demoSpritePath is null
                    ? (ReadOnlyMemory<byte>?)null
                    : ReadBoundedArchive(demoSpritePath);
                var demoHeadArchive = demoHeadPath is null
                    ? (ReadOnlyMemory<byte>?)null
                    : ReadBoundedArchive(demoHeadPath);
                var demoBodyArchive = demoBodyPath is null
                    ? (ReadOnlyMemory<byte>?)null
                    : ReadBoundedArchive(demoBodyPath);
                var demoBigPictureArchive = demoBigPicturePath is null
                    ? (ReadOnlyMemory<byte>?)null
                    : ReadBoundedArchive(demoBigPicturePath);
                var spriteCodec = new DaxSpriteAnimationCodec();
                var geoCodec = new DaxGeoMapCodec();
                var eclCodec = new DaxEclScriptCodec(KrynnEclOpcodes.Layout);
                var pictureAnimationCodec =
                    new DaxPictureAnimationCodec();
                var pictureCodec = new DaxPictureCodec();
                var wallCodec = new DaxWallSetCodec();
                Func<byte, GeoMap> demoMapLoader =
                    id => geoCodec.Read(geoArchive, id);
                Func<byte, EclScript> demoScriptLoader =
                    id => eclCodec.Read(eclArchive, id);
                var baseStart = explorationStart ??
                    throw new ArgumentException(
                        "Demo resources require the normal --geo-archive configuration.");
                demoExplorationStart = baseStart with
                {
                    Map = demoMapLoader(64),
                    X = 13,
                    Y = 5,
                    Facing = MapFacing.East,
                    Label = "DEMO: ECL2.DAX:57",
                    SceneScript = demoScriptLoader(57),
                    MapLoader = demoMapLoader,
                    SpriteLoader = demoSpriteArchive is { } demoSprites
                        ? id => spriteCodec.Read(demoSprites.Span, id)
                        : null,
                    HeadLoader = demoHeadArchive is { } demoHeads
                        ? id => pictureCodec.Read(demoHeads.Span, id)
                        : null,
                    BodyLoader = demoBodyArchive is { } demoBodies
                        ? id => pictureCodec.Read(demoBodies.Span, id)
                        : null,
                    // eclvm.pas:EclPicture loads ids from 112 up from
                    // BIGPIC<currentDisk>, as the normal start does with disk 1;
                    // the demo's script shows BIGPIC2 entries 116 and 119.
                    PictureLoader = id =>
                        id >= 112
                            ? demoBigPictureArchive is { } demoBigPictures
                                ? pictureCodec.Read(demoBigPictures.Span, id)
                                : throw new KeyNotFoundException(
                                    $"BIGPIC entry {id} has no configured archive.")
                            : pictureAnimationCodec.Read(
                                pictureArchive,
                                id),
                    ScriptLoader = demoScriptLoader,
                    WallSetLoader = id => wallCodec.Read(
                        wallArchive,
                        id),
                    // gameinit.pas:211-212 loads symbol sets 202 and 203 once, at
                    // start-up, while currentDisk is still 1 (gameinit.pas:160),
                    // so the demo keeps using disk 1's copies: 8X8D2.DAX holds
                    // neither. Every other set comes from disk 2 (sym8x8.pas:
                    // Load8x8Set reads 8X8D<currentDisk>, and the demo sets the
                    // disk to 2 at fixmain.pas:107).
                    SymbolLoader = id =>
                        id is 202 or 203 && baseStart.SymbolLoader is { } disk1
                            ? disk1(id)
                            : pictureCodec.Read(symbolArchive, id),
                    CreatureCatalog = new DaxEclCreatureCatalog(
                        characterArchive,
                        specialArchive,
                        monsterItemArchive),
                    CombatSprites = baseStart.CombatSprites is { } sprites
                        ? sprites with
                        {
                            EnemyLoader = id =>
                                pictureCodec.Read(
                                    enemySpriteArchive,
                                    id),
                        }
                        : new(
                            null,
                            null,
                            id => pictureCodec.Read(
                                enemySpriteArchive,
                                id),
                            null),
                };
                Console.WriteLine(
                    "Loaded original playable demo resources from disk 2.");
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                    EndOfStreamException or InvalidDataException or FormatException or
                    KeyNotFoundException or OverflowException or ArgumentException)
            {
                Console.Error.WriteLine(
                    $"Could not load demo resources: {exception.Message}. " +
                    "The Demo option will be unavailable.");
            }
        }

        if (explorationStart is not null)
        {
            explorationStart = explorationStart with { Disk = gameDisk };
        }

        using var game = new KrynnGame(
            gameFont,
            titlePictures,
            explorationStart,
            demoExplorationStart,
            borderSymbols,
            loadedCamp,
            saveDirectory,
            campPictureLoader,
            developerUnlocked,
            combatPresentationSlowdown,
            titleMusicData,
            soundCard,
            skipCopyProtection);
        game.Run();

        static string? FindGameFile(string directory, string name) =>
            Directory.EnumerateFiles(directory)
                .FirstOrDefault(file => string.Equals(
                    Path.GetFileName(file),
                    name,
                    StringComparison.OrdinalIgnoreCase));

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

        string RequiredOptionPath(string name, string archiveName)
        {
            var index = Array.FindIndex(
                args,
                argument => string.Equals(
                    argument,
                    name,
                    StringComparison.OrdinalIgnoreCase));
            if (index < 0 ||
                index + 1 >= args.Length ||
                args[index + 1].StartsWith("--"))
            {
                throw new ArgumentException(
                    $"{name} requires a path to {archiveName}.");
            }

            return Path.GetFullPath(args[index + 1]);
        }

        string? OptionalOptionPath(string name)
        {
            var index = Array.FindIndex(
                args,
                argument => string.Equals(
                    argument,
                    name,
                    StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return null;
            }
            if (index + 1 >= args.Length ||
                args[index + 1].StartsWith("--"))
            {
                throw new ArgumentException(
                    $"{name} requires an archive path.");
            }

            return Path.GetFullPath(args[index + 1]);
        }

        byte[] ReadBoundedArchive(string path)
        {
            var length = new FileInfo(path).Length;
            if (length > maximumArchiveBytes)
            {
                throw new InvalidDataException(
                    $"Archive exceeds the {maximumArchiveBytes}-byte limit: {path}");
            }
            return File.ReadAllBytes(path);
        }
    }
}
