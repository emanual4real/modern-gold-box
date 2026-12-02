using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;

namespace ModernGoldBox.App;

public sealed class CreatedCharacterSaveService(string directory)
{
    public string Save(Character character, string stem, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (fullDirectory, targets, existing) = ResolveTargets(stem);
        if (!overwrite && existing.Any(value => value))
        {
            throw new CharacterSaveConflictException("One or more save files already exist for this character name.");
        }
        if (!overwrite)
        {
            return new CharacterSaveWriter().Write(character, Path.Combine(fullDirectory, stem)).Character;
        }

        return ReplaceSave(character, stem, fullDirectory, targets, existing);
    }

    public void Delete(Character character, string stem)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (_, targets, existing) = ResolveTargets(stem);
        if (!existing.Any(value => value)) return;
        if (!existing[2])
        {
            throw new IOException("Cannot identify the owner of the remaining character save files.");
        }

        var data = new byte[CharacterRecordCodec.SerializedLength];
        using (var stream = new FileStream(targets[2], FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (stream.Length != data.Length)
                throw new InvalidDataException("The saved character record has an invalid length.");
            stream.ReadExactly(data);
        }
        var record = new CharacterRecordCodec().Read(data);
        if (record.Name.Value != character.Identity.Name ||
            record.CreatureId != character.Identity.CreatureId ||
            (record.Npc >= 0x80) != (character.Identity.Npc >= 0x80))
        {
            throw new IOException("The saved character does not match the selected character.");
        }

        for (var index = 0; index < targets.Length; index++)
        {
            if (existing[index]) File.Delete(targets[index]);
        }
    }

    private (string Directory, string[] Targets, bool[] Existing) ResolveTargets(string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        if (stem.Length > 8 || !stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException("A save name must contain 1-8 ASCII letters, digits, '-' or '_'.", nameof(stem));
        }

        var fullDirectory = SaveDirectoryGuard.Validate(directory);

        var extensions = new[] { ".stf", ".sfx", ".who" };
        var targets = extensions.Select(extension => Path.Combine(fullDirectory, stem + extension)).ToArray();
        var existing = new bool[targets.Length];
        if (Directory.Exists(fullDirectory))
        {
            var files = Directory.EnumerateFiles(fullDirectory).ToArray();
            for (var index = 0; index < targets.Length; index++)
            {
                var name = Path.GetFileName(targets[index]);
                var matches = files.Where(path =>
                    string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length > 1)
                {
                    throw new IOException($"Multiple files match {name}; resolve the ambiguity first.");
                }
                if (matches.Length == 1)
                {
                    if (new FileInfo(matches[0]).LinkTarget is not null)
                    {
                        throw new IOException($"Character save files cannot be symbolic links: {name}");
                    }
                    targets[index] = matches[0];
                    existing[index] = true;
                }
            }
        }

        return (fullDirectory, targets, existing);
    }

    private static string ReplaceSave(
        Character character, string stem, string directory, string[] targets, bool[] existing)
    {
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".character-save-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        var retainBackup = false;
        try
        {
            var files = new CharacterSaveWriter().Write(character, Path.Combine(temporary, stem));
            var staged = new[] { files.Items, files.Effects, files.Character };
            var backups = new string?[targets.Length];
            for (var index = 0; index < targets.Length; index++)
            {
                if (existing[index])
                {
                    backups[index] = Path.Combine(temporary, $"backup-{index}");
                    File.Copy(targets[index], backups[index]!);
                }
            }

            var written = 0;
            try
            {
                for (; written < targets.Length; written++)
                {
                    File.Move(staged[written], targets[written], overwrite: existing[written]);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                var errors = new List<Exception> { exception };
                for (var index = written - 1; index >= 0; index--)
                {
                    try
                    {
                        if (backups[index] is { } backup)
                            File.Move(backup, targets[index], overwrite: true);
                        else
                            File.Delete(targets[index]);
                    }
                    catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                    {
                        errors.Add(rollbackError);
                    }
                }
                if (errors.Count > 1)
                {
                    retainBackup = true;
                    throw new IOException($"Save rollback failed; recovery files remain in {temporary}.",
                        new AggregateException(errors));
                }
                throw;
            }

            return targets[2];
        }
        finally
        {
            if (!retainBackup) Directory.Delete(temporary, recursive: true);
        }
    }
}
