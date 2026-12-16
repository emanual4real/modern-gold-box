using System.Buffers.Binary;
using System.Runtime.ExceptionServices;
using System.Text;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Saves;

public sealed class LegacyGameSaveWriter
{
    private readonly string[] protectedRoots;
    private readonly LegacyGameSaveCodec codec = new();
    private readonly CharacterSaveWriter characterWriter;
    private readonly Action<string>? beforeCommit;

    public LegacyGameSaveWriter(
        IEnumerable<string>? protectedRoots = null,
        Action<string>? beforeCommit = null)
    {
        this.protectedRoots = protectedRoots?
            .Select(Path.GetFullPath)
            .Select(Path.TrimEndingDirectorySeparator)
            .ToArray() ?? [];
        characterWriter = new(this.protectedRoots);
        this.beforeCommit = beforeCommit;
    }

    public IReadOnlyList<string> Write(
        CampSession session,
        string directory,
        char slot,
        bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (slot is < 'A' or > 'J')
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }
        if (session.Party.Members.Count is < 1 or > 8)
        {
            throw new InvalidOperationException(
                "A legacy save requires one to eight members.");
        }
        var world = session.WorldState ??
            throw new InvalidOperationException(
                "Legacy saving requires restored or active world state.");
        var fullDirectory =
            SaveDirectoryGuard.Validate(directory);
        if (protectedRoots.Any(
                root => IsWithin(
                    fullDirectory,
                    root)))
        {
            throw new IOException(
                "Saving inside a protected source or original-content directory is not allowed.");
        }
        Directory.CreateDirectory(fullDirectory);
        LegacyGameSaveTransaction.Recover(fullDirectory);

        var activeTargets = BuildTargetPaths(
            fullDirectory,
            slot,
            session.Party.Members.Count);
        var targets = BuildTargetPaths(
            fullDirectory,
            slot,
            8);
        foreach (var target in targets.Where(
                     path =>
                         File.Exists(path) ||
                         Directory.Exists(path)))
        {
            if (new FileInfo(target).LinkTarget
                    is not null ||
                Directory.Exists(target))
            {
                throw new IOException(
                    $"Original save target is a symbolic link or directory: {Path.GetFileName(target)}");
            }
        }
        if (!overwrite &&
            targets.Any(path =>
                File.Exists(path) ||
                Directory.Exists(path)))
        {
            throw new PartySaveConflictException(
                $"Party save slot {slot} already exists.");
        }

        var stage =
            LegacyGameSaveTransaction.CreateDirectory(
                fullDirectory,
                slot);
        Directory.CreateDirectory(stage);
        var journalWritten = false;
        var committed = false;
        try
        {
            var staged =
                Stage(
                    session,
                    world,
                    stage,
                    slot);
            LegacyGameSaveTransaction.WriteJournal(
                stage,
                targets);
            journalWritten = true;
            for (var index = 0; index < targets.Length; index++)
            {
                var target = targets[index];
                if (!File.Exists(target))
                {
                    continue;
                }
                var backup =
                    Path.Combine(
                        stage,
                        $"backup-{index}");
                File.Move(target, backup);
            }
            foreach (var file in staged)
            {
                beforeCommit?.Invoke(file.Target);
                File.Move(
                    file.Staged,
                    file.Target);
            }
            var stagedTargets = staged
                .Select(file => file.Target)
                .ToHashSet(
                    StringComparer.OrdinalIgnoreCase);
            foreach (var stale in targets.Where(
                         target =>
                             !stagedTargets.Contains(target) &&
                             File.Exists(target)))
            {
                File.Delete(stale);
            }
            LegacyGameSaveTransaction.MarkCommitted(
                stage);
            committed = true;
            Directory.Delete(
                stage,
                recursive: true);
            CharacterStandaloneFileCleanup.Delete(
                session.Party,
                fullDirectory);
            return activeTargets;
        }
        catch (Exception commitError)
        {
            try
            {
                LegacyGameSaveTransaction.Recover(
                    fullDirectory);
            }
            catch (Exception recoveryError) when (
                recoveryError is IOException or
                    InvalidDataException)
            {
                throw new IOException(
                    $"Legacy save failed and could not be rolled back; recovery files remain in {stage}.",
                    new AggregateException(
                        commitError,
                        recoveryError));
            }
            if (committed)
            {
                throw new IOException(
                    "Legacy save was committed, but final cleanup failed.",
                    commitError);
            }
            if (!journalWritten)
            {
                ExceptionDispatchInfo
                    .Capture(commitError)
                    .Throw();
            }
            throw new IOException(
                "Legacy save transaction failed and was rolled back.",
                commitError);
        }
    }

    private IReadOnlyList<(string Staged, string Target)> Stage(
        CampSession session,
        Core.Game.KrynnWorldState world,
        string stage,
        char slot)
    {
        var staged = new List<(string, string)>();
        var datName = $"SAVGAM{slot}.DAT";
        var stagedDat =
            Path.Combine(stage, datName);
        File.WriteAllBytes(
            stagedDat,
            codec.Write(
                CreateSave(
                    session,
                    world,
                    slot)));
        staged.Add((
            stagedDat,
            Path.Combine(
                Directory.GetParent(stage)!.FullName,
                datName)));

        for (var index = 0;
             index < session.Party.Members.Count;
             index++)
        {
            var stem =
                $"CHRDAT{slot}{index + 1}";
            var files = characterWriter.Write(
                session.Party.Members[index],
                Path.Combine(stage, stem));
            var targetStem =
                Path.Combine(
                    Directory.GetParent(stage)!.FullName,
                    stem);
            staged.Add((
                files.Character,
                targetStem + ".sav"));
            staged.Add((
                files.Items,
                targetStem + ".stf"));
            staged.Add((
                files.Effects,
                targetStem + ".sfx"));
        }
        return staged;
    }

    private static LegacyGameSave CreateSave(
        CampSession session,
        Core.Game.KrynnWorldState world,
        char slot)
    {
        // PORT DEFECT: the source clock is seven zone words at bytes
        // 0x18C-0x198 (gametime.pas:195-209); only minutes, tens of minutes
        // and hours are written here, not the tick, day, month or year.
        var zone0 = world.Zone0.ToArray();
        WriteWord(
            zone0,
            0x18E,
            (ushort)session.Clock[
                GameClockUnit.Minute]);
        WriteWord(
            zone0,
            0x190,
            (ushort)session.Clock[
                GameClockUnit.TenMinutes]);
        WriteWord(
            zone0,
            0x192,
            (ushort)session.Clock[
                GameClockUnit.Hour]);
        var zone1 = world.Zone1.ToArray();
        WriteWord(
            zone1,
            0x624,
            world.CurrentDisk);
        var names =
            new byte[
                LegacyGameSave.CharacterNameTableLength];
        for (var index = 0;
             index < session.Party.Members.Count;
             index++)
        {
            SetName(
                names,
                index,
                $"CHRDAT{slot}{index + 1}");
        }
        var ids = world.WallIds;
        var wallSlots = world.WallSlots;
        var walls =
            new LegacySaveWallSlot[
                LegacyGameSave.WallSlotCount];
        for (var index = 0;
             index < walls.Length;
             index++)
        {
            walls[index] = new(
                ids[index],
                wallSlots[index]);
        }
        return new(
            world.CurrentDisk,
            zone0,
            zone1,
            world.Zone2.ToArray(),
            new(
                world.MapX,
                world.MapY,
                world.Facing,
                world.WallAhead,
                world.MapEvent),
            world.PreviousLocationType,
            world.InterfaceState,
            walls,
            checked((byte)
                session.Party.Members.Count),
            names);
    }

    private static string[] BuildTargetPaths(
        string directory,
        char slot,
        int memberCount) =>
        Enumerable.Range(
                1,
                memberCount)
            .SelectMany(index =>
            {
                var stem =
                    Path.Combine(
                        directory,
                        $"CHRDAT{slot}{index}");
                return new[]
                {
                    stem + ".sav",
                    stem + ".stf",
                    stem + ".sfx",
                };
            })
            .Prepend(
                Path.Combine(
                    directory,
                    $"SAVGAM{slot}.DAT"))
            .ToArray();

    private static void WriteWord(
        byte[] zone,
        int offset,
        ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone.AsSpan(
                offset,
                sizeof(ushort)),
            value);

    private static void SetName(
        byte[] table,
        int index,
        string value)
    {
        var encoded =
            Encoding.ASCII.GetBytes(value);
        var offset =
            index * LegacyGameSave.CharacterNameLength;
        table[offset] =
            checked((byte)encoded.Length);
        encoded.CopyTo(
            table.AsSpan(offset + 1));
    }

    private static bool IsWithin(
        string path,
        string directory)
    {
        var relative =
            Path.GetRelativePath(
                directory,
                path);
        return relative == "." ||
            relative != ".." &&
            !relative.StartsWith(
                $"..{Path.DirectorySeparatorChar}",
                StringComparison.Ordinal);
    }
}
