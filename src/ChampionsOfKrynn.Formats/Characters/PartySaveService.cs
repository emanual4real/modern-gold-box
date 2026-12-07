using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Saves;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class PartySaveService(string directory)
{
    public string Save(Party party, char slot, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(party);
        return Save(new CampSession(party), slot, overwrite);
    }

    public string Save(CampSession session, char slot, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (slot is < 'A' or > 'J')
            throw new ArgumentOutOfRangeException(nameof(slot), "A party save slot must be between A and J.");
        if (session.WorldState is not null)
        {
            return new LegacyGameSaveWriter()
                .Write(
                    session,
                    directory,
                    slot,
                    overwrite)[0];
        }

        var fullDirectory = SaveDirectoryGuard.Validate(directory);
        var entries = Directory.Exists(fullDirectory)
            ? Directory.EnumerateFileSystemEntries(fullDirectory).ToArray()
            : [];
        var manifestName = $"SAVGAM{slot}.COK";
        var memberNames = Enumerable.Range(1, 8)
            .SelectMany(index => new[] { ".who", ".stf", ".sfx", ".cok" }
                .Select(extension => $"CHRDAT{slot}{index}{extension}"))
            .ToArray();
        var legacyNames = Enumerable.Range(1, 8)
            .Select(index => $"CHRDAT{slot}{index}.sav")
            .Append($"SAVGAM{slot}.DAT");
        if (entries.Any(path => legacyNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)))
            throw new IOException($"Slot {slot} contains original-format save files; they cannot be overwritten by a modern save.");

        var names = memberNames.Append(manifestName).ToArray();
        var existing = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            var matches = entries.Where(path =>
                string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length > 1)
                throw new IOException($"Multiple files match {name}; resolve the ambiguity first.");
            if (matches.Length == 1)
            {
                if (new FileInfo(matches[0]).LinkTarget is not null || Directory.Exists(matches[0]))
                    throw new IOException($"Party save target is a symbolic link or directory: {name}");
                existing.Add(name, matches[0]);
            }
        }

        if (!existing.TryGetValue(manifestName, out var manifestPath))
        {
            if (existing.Count > 0 || entries.Any(path =>
                string.Equals(Path.GetFileName(path), $"{slot}.who", StringComparison.OrdinalIgnoreCase)))
                throw new IOException($"Slot {slot} has unowned or legacy save files; resolve them before saving.");
        }
        else
        {
            using var stream = new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > 16 * 1024)
                throw new InvalidDataException("Party save manifest exceeds its size limit.");
            var data = new byte[checked((int)stream.Length)];
            stream.ReadExactly(data);
            ModernPartySaveState state;
            try
            {
                state = new ModernPartySaveCodec().Read(data);
            }
            catch (System.Text.Json.JsonException exception)
            {
                throw new InvalidDataException("Party save manifest is not valid JSON.", exception);
            }
            if (state.Slot != slot || state.Members.Where((member, index) =>
                !string.Equals(member.FileStem, $"CHRDAT{slot}{index + 1}", StringComparison.OrdinalIgnoreCase)).Any())
                throw new InvalidDataException("Party save manifest has unexpected slot or member names.");
            var ownedNames = memberNames.Take(state.Members.Count * 4).Append(manifestName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (existing.Keys.Any(name => !ownedNames.Contains(name)))
                throw new IOException($"Slot {slot} has unowned member files; resolve them before saving.");
            if (!overwrite)
                throw new PartySaveConflictException($"Party save slot {slot} already exists.");
        }

        Directory.CreateDirectory(fullDirectory);
        var temporary = Path.Combine(fullDirectory, $".party-save-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        var retainBackup = false;
        try
        {
            var staging = Path.Combine(temporary, "staging");
            new PartySaveWriter().Write(session, staging, slot);
            var staged = Directory.EnumerateFiles(staging)
                .ToDictionary(path => Path.GetFileName(path), path => path, StringComparer.OrdinalIgnoreCase);
            var changes = names.Where(name => !name.Equals(manifestName, StringComparison.OrdinalIgnoreCase))
                .Where(name => staged.ContainsKey(name) || existing.ContainsKey(name))
                .Append(manifestName)
                .ToArray();
            var backups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in changes)
            {
                if (existing.TryGetValue(name, out var path))
                {
                    var backup = Path.Combine(temporary, $"backup-{backups.Count}");
                    File.Copy(path, backup);
                    backups.Add(name, backup);
                }
            }

            var completed = new List<string>();
            try
            {
                foreach (var name in changes)
                {
                    var destination = existing.GetValueOrDefault(name) ?? Path.Combine(fullDirectory, name);
                    if (staged.TryGetValue(name, out var source))
                        File.Move(source, destination, overwrite: existing.ContainsKey(name));
                    else
                        File.Delete(destination);
                    completed.Add(name);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                var errors = new List<Exception> { exception };
                foreach (var name in completed.AsEnumerable().Reverse())
                {
                    try
                    {
                        var destination = existing.GetValueOrDefault(name) ?? Path.Combine(fullDirectory, name);
                        if (backups.TryGetValue(name, out var backup))
                            File.Move(backup, destination, overwrite: true);
                        else
                            File.Delete(destination);
                    }
                    catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                    {
                        errors.Add(rollbackError);
                    }
                }
                if (errors.Count > 1)
                {
                    retainBackup = true;
                    throw new IOException($"Party save rollback failed; recovery files remain in {temporary}.",
                        new AggregateException(errors));
                }
                throw;
            }

            try
            {
                CharacterStandaloneFileCleanup.Delete(
                    session.Party,
                    fullDirectory);
            }
            catch (Exception exception) when (
                exception is IOException or
                    InvalidDataException or
                    UnauthorizedAccessException)
            {
                throw new IOException(
                    $"Slot {slot} was saved, but standalone character cleanup failed.",
                    exception);
            }
            return existing.GetValueOrDefault(manifestName) ??
                Path.Combine(fullDirectory, manifestName);
        }
        finally
        {
            if (!retainBackup) Directory.Delete(temporary, recursive: true);
        }
    }
}
