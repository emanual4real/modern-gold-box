namespace ChampionsOfKrynn.Formats.Saves;

internal static class LegacyGameSaveTransaction
{
    private const string DirectoryPrefix =
        ".legacy-save-";
    private const string JournalName =
        "transaction.journal";
    private const string CommittedName =
        "transaction.committed";

    public static string CreateDirectory(
        string directory,
        char slot) =>
        Path.Combine(
            directory,
            $"{DirectoryPrefix}{slot}-{Guid.NewGuid():N}");

    public static void WriteJournal(
        string transaction,
        IReadOnlyList<string> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        File.WriteAllLines(
            Path.Combine(transaction, JournalName),
            targets.Select(target =>
                $"{(File.Exists(target) ? 1 : 0)}|{Path.GetFileName(target)}"));
    }

    public static void MarkCommitted(
        string transaction) =>
        File.Move(
            Path.Combine(transaction, JournalName),
            Path.Combine(transaction, CommittedName));

    public static void Recover(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var transaction in Directory.EnumerateDirectories(
                     directory,
                     DirectoryPrefix + "*"))
        {
            if (new DirectoryInfo(transaction).LinkTarget is not null)
            {
                throw new IOException(
                    $"Save transaction is a symbolic link: {Path.GetFileName(transaction)}");
            }
            RecoverDirectory(
                directory,
                transaction);
        }
    }

    private static void RecoverDirectory(
        string directory,
        string transaction)
    {
        var journal =
            Path.Combine(transaction, JournalName);
        var committed =
            Path.Combine(transaction, CommittedName);
        if (File.Exists(committed))
        {
            Directory.Delete(transaction, recursive: true);
            return;
        }
        if (!File.Exists(journal))
        {
            Directory.Delete(transaction, recursive: true);
            return;
        }

        var lines = File.ReadAllLines(journal);
        var rollbackErrors =
            new List<Exception>();
        for (var index = 0; index < lines.Length; index++)
        {
            try
            {
                RestoreTarget(
                    directory,
                    transaction,
                    index,
                    lines[index]);
            }
            catch (Exception exception) when (
                exception is IOException or
                    UnauthorizedAccessException or
                    InvalidDataException)
            {
                rollbackErrors.Add(exception);
            }
        }
        if (rollbackErrors.Count > 0)
        {
            throw new IOException(
                $"Save recovery failed; recovery files remain in {transaction}.",
                new AggregateException(rollbackErrors));
        }
        Directory.Delete(transaction, recursive: true);
    }

    private static void RestoreTarget(
        string directory,
        string transaction,
        int index,
        string line)
    {
        var separator = line.IndexOf('|');
        if (separator != 1 ||
            line[0] is not ('0' or '1'))
        {
            throw new InvalidDataException(
                "Save recovery journal entry is malformed.");
        }

        var name = line[(separator + 1)..];
        if (name.Length == 0 ||
            name != Path.GetFileName(name))
        {
            throw new InvalidDataException(
                "Save recovery target is not a safe file name.");
        }
        var target = Path.Combine(directory, name);
        var backup = Path.Combine(
            transaction,
            $"backup-{index}");
        if (line[0] == '0')
        {
            if (File.Exists(target))
            {
                File.Delete(target);
            }
            return;
        }

        if (!File.Exists(backup))
        {
            return;
        }
        if (File.Exists(target))
        {
            File.Delete(target);
        }
        File.Move(backup, target);
    }
}
