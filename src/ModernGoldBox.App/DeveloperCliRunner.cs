// Developer tool: not present in the Pascal source. It is a port-only testing
// aid that edits a party save offline (see Core/Developer/DeveloperCommand.cs).

using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Developer;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;

namespace ModernGoldBox.App;

/// <summary>
/// <c>--dev --save-directory DIR --slot A-J (--items-file PATH | --content DIR)
/// [--dry-run] [-- COMMAND [; COMMAND ...]]</c>. With commands, runs them and
/// saves only if every one succeeds. Without commands, reads commands from
/// input until <c>quit</c>; <c>save</c> writes the slot. Before each write
/// the slot's files are copied to <c>DIR/.dev-backup/</c>.
/// </summary>
public static class DeveloperCliRunner
{
    public const string Flag = "--dev";
    public const string BackupDirectoryName = ".dev-backup";

    private const string Usage =
        "Usage: --dev --save-directory DIR --slot A-J (--items-file PATH | --content DIR) " +
        "[--dry-run] [-- COMMAND [; COMMAND ...]]";

    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        Func<DateTime>? now = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        now ??= () => DateTime.Now;

        var separator = IndexOf(args, "--");
        var options = separator < 0 ? args : args.Take(separator).ToArray();
        var commandText = separator < 0
            ? null
            : string.Join(' ', args.Skip(separator + 1));

        var directory = Option(options, "--save-directory");
        var slotText = Option(options, "--slot");
        var itemsFile = Option(options, "--items-file") ??
            (Option(options, "--content") is { } content ? Path.Combine(content, "ITEMS") : null);
        var dryRun = IndexOf(options, "--dry-run") >= 0;
        if (directory is null || itemsFile is null ||
            slotText is not { Length: 1 } ||
            char.ToUpperInvariant(slotText[0]) is < 'A' or > 'J')
        {
            output.WriteLine(Usage);
            return 2;
        }

        var slot = char.ToUpperInvariant(slotText[0]);
        directory = Path.GetFullPath(directory);
        CampSession session;
        BaseItemCatalog catalog;
        try
        {
            catalog = ItemsCatalogLoader.Load(itemsFile);
            session = new PartySaveReader().Read(directory, slot);
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or
                EndOfStreamException or UnauthorizedAccessException)
        {
            output.WriteLine($"Load failed: {exception.Message}");
            return 1;
        }

        output.WriteLine($"Loaded slot {slot} from {directory} ({session.Party.Members.Count} members).");
        var executor = new DeveloperCommandExecutor(
            catalog,
            itemName: item => ItemDisplayNameService.Format(item));

        return commandText is null
            ? RunInteractive(session, executor, directory, slot, dryRun, input, output, now)
            : RunBatch(session, executor, directory, slot, dryRun, commandText, output, now);
    }

    private static int RunBatch(
        CampSession session,
        DeveloperCommandExecutor executor,
        string directory,
        char slot,
        bool dryRun,
        string commandText,
        TextWriter output,
        Func<DateTime> now)
    {
        var changed = false;
        foreach (var command in commandText
                     .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            output.WriteLine($"> {command}");
            var result = executor.Execute(session.Party, command);
            Write(output, result.Lines);
            changed |= result.Changed;
            if (!result.Succeeded)
            {
                output.WriteLine("A command failed; the save was not changed.");
                return 1;
            }
        }

        if (!changed)
        {
            return 0;
        }

        return Save(session, directory, slot, dryRun, output, now) ? 0 : 1;
    }

    private static int RunInteractive(
        CampSession session,
        DeveloperCommandExecutor executor,
        string directory,
        char slot,
        bool dryRun,
        TextReader input,
        TextWriter output,
        Func<DateTime> now)
    {
        output.WriteLine("Type help for commands, save to write the slot, quit to leave.");
        var unsaved = false;
        var quitWarned = false;
        while (true)
        {
            output.Write("dev> ");
            var line = input.ReadLine();
            if (line is null)
            {
                output.WriteLine();
                if (unsaved)
                {
                    output.WriteLine("Input ended; unsaved changes were discarded.");
                }

                return 0;
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            switch (line.ToLowerInvariant())
            {
                case "quit" or "exit":
                    if (unsaved && !quitWarned)
                    {
                        output.WriteLine("There are unsaved changes. Type save, or quit again to discard them.");
                        quitWarned = true;
                        continue;
                    }

                    return 0;
                case "save":
                    if (Save(session, directory, slot, dryRun, output, now))
                    {
                        unsaved = false;
                    }

                    quitWarned = false;
                    continue;
            }

            var result = executor.Execute(session.Party, line);
            Write(output, result.Lines);
            unsaved |= result.Changed;
            quitWarned = false;
        }
    }

    private static bool Save(
        CampSession session,
        string directory,
        char slot,
        bool dryRun,
        TextWriter output,
        Func<DateTime> now)
    {
        if (dryRun)
        {
            output.WriteLine("Dry run: the save was not written.");
            return true;
        }

        try
        {
            var backup = BackUpSlot(directory, slot, now());
            var path = new PartySaveService(directory).Save(session, slot, overwrite: true);
            output.WriteLine($"Saved slot {slot} to {path}.");
            if (backup is not null)
            {
                output.WriteLine($"Previous files are in {backup}.");
            }

            return true;
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or
                UnauthorizedAccessException or InvalidOperationException)
        {
            output.WriteLine($"Save failed: {exception.Message}");
            return false;
        }
    }

    /// <summary>Copies every file of the slot, modern or original format
    /// (SAVGAM{slot}.* and CHRDAT{slot}{n}.*), to a new timestamped folder.
    /// Returns null when the slot has no files.</summary>
    public static string? BackUpSlot(string directory, char slot, DateTime time)
    {
        var files = Directory.EnumerateFiles(directory)
            .Where(path => IsSlotFile(Path.GetFileName(path), slot))
            .ToArray();
        if (files.Length == 0)
        {
            return null;
        }

        var root = Path.Combine(directory, BackupDirectoryName);
        var name = $"{time:yyyyMMdd-HHmmss}-{slot}";
        var target = Path.Combine(root, name);
        for (var suffix = 2; Directory.Exists(target); suffix++)
        {
            target = Path.Combine(root, $"{name}-{suffix}");
        }

        Directory.CreateDirectory(target);
        foreach (var file in files)
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        return target;
    }

    private static bool IsSlotFile(string name, char slot)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem.Length == 7 &&
            stem.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
        {
            return char.ToUpperInvariant(stem[6]) == slot;
        }

        return stem.Length == 8 &&
            stem.StartsWith("CHRDAT", StringComparison.OrdinalIgnoreCase) &&
            char.ToUpperInvariant(stem[6]) == slot &&
            stem[7] is >= '1' and <= '8';
    }

    private static void Write(TextWriter output, IReadOnlyList<string> lines)
    {
        foreach (var line in lines)
        {
            output.WriteLine(line);
        }
    }

    private static string? Option(IReadOnlyList<string> args, string name)
    {
        var index = IndexOf(args, name);
        return index >= 0 && index + 1 < args.Count && !args[index + 1].StartsWith("--", StringComparison.Ordinal)
            ? args[index + 1]
            : null;
    }

    private static int IndexOf(IReadOnlyList<string> args, string name)
    {
        for (var index = 0; index < args.Count; index++)
        {
            if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }
}
