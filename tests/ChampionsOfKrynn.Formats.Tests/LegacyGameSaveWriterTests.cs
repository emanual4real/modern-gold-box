using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Saves;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class LegacyGameSaveWriterTests
{
    [Fact]
    public void WritesOriginalWorldAndCompanionFilesForReload()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-world-write-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var character = CreateCharacter();
            var session = new CampSession(
                new Party([character]));
            var world = new KrynnWorldState(
                new byte[
                    KrynnWorldState.Zone0Length],
                new byte[
                    KrynnWorldState.Zone1Length],
                Pattern(
                    KrynnWorldState.Zone2Length,
                    0x44),
                currentDisk: 2,
                mapX: 4,
                mapY: 9,
                facing: 4,
                wallAhead: 3,
                mapEvent: 7,
                previousLocationType: 2,
                interfaceState: 1,
                wallIds: [-1, 3, 4],
                wallSlots: [0, 1, 2]);
            session.RestoreWorldState(world);
            for (var day = 0; day < 2; day++)
            {
                world.AdvanceTopJunctions();
            }
            session.SetDifficulty(Difficulty.Champion);
            session.RestoreModernState(
                [
                    0, 5, 4, 7, 0, 0, 0,
                ],
                0,
                0,
                new Dictionary<int, int>());

            var paths =
                new LegacyGameSaveWriter()
                    .Write(
                        session,
                        directory,
                        'B');

            Assert.Equal(
                [
                    Path.Combine(
                        directory,
                        "SAVGAMB.DAT"),
                    Path.Combine(
                        directory,
                        "CHRDATB1.sav"),
                    Path.Combine(
                        directory,
                        "CHRDATB1.stf"),
                    Path.Combine(
                        directory,
                        "CHRDATB1.sfx"),
                ],
                paths);
            Assert.All(
                paths,
                path => Assert.True(File.Exists(path)));
            var loaded =
                new LegacyGameSaveReader()
                    .Read(directory, 'B');
            Assert.Equal(
                5,
                loaded.Session.Clock[
                    GameClockUnit.Minute]);
            Assert.Equal(
                4,
                loaded.Session.Clock[
                    GameClockUnit.TenMinutes]);
            Assert.Equal(
                7,
                loaded.Session.Clock[
                    GameClockUnit.Hour]);
            Assert.Equal(
                Difficulty.Champion,
                loaded.Session.Options.Difficulty);
            Assert.Equal(5, loaded.Session.WorldState!.Difficulty);
            Assert.Equal(
                4,
                loaded.Save.MapState.X);
            Assert.Equal(
                9,
                loaded.Save.MapState.Y);
            Assert.Equal(
                (0, 1, 0),
                loaded.Session.WorldState!.TopJunctions);
            Assert.Equal(
                world.Zone2.ToArray(),
                loaded.Save.Zone2);
            Assert.Single(
                loaded.Session.Party.Members);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory,
                    recursive: true);
            }
        }
    }

    [Fact]
    public void RoundTripsAllSevenClockWords()
    {
        // gametime.pas:201-208: tick, minutes, tens of minutes, hours,
        // days, months and years are all zone 0 words, saved with zone 0.
        var directory = CreateDirectory();
        try
        {
            var session = CreateSession();
            session.RestoreModernState(
                [3, 5, 4, 7, 21, 11, 37],
                0,
                0,
                new Dictionary<int, int>());
            session.AdvanceTime(60);

            new LegacyGameSaveWriter().Write(session, directory, 'C');
            var loaded = new LegacyGameSaveReader().Read(directory, 'C');

            Assert.Equal(
                [3L, 5, 4, 8, 21, 11, 37],
                loaded.Session.Clock.Snapshot());
            Assert.Equal(
                [3, 0, 5, 0, 4, 0, 8, 0, 21, 0, 11, 0, 37, 0],
                loaded.Save.Zone0.AsSpan(0x18C, 14).ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RefusesProtectedDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-protected-{Guid.NewGuid():N}");
        var session = new CampSession(
            new Party([CreateCharacter()]));
        session.RestoreWorldState(
            new KrynnWorldState());
        var writer = new LegacyGameSaveWriter(
            [directory]);

        Assert.Throws<IOException>(
            () => writer.Write(
                session,
                directory,
                'A'));
    }

    [Fact]
    public void PartySaveServiceUsesLegacyFormatWhenWorldStateExists()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-service-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var session = new CampSession(
                new Party([CreateCharacter()]));
            session.RestoreWorldState(
                new KrynnWorldState());
            var service =
                new PartySaveService(directory);

            var path = service.Save(
                session,
                'C',
                overwrite: false);

            Assert.Equal(
                "SAVGAMC.DAT",
                Path.GetFileName(path));
            Assert.Throws<PartySaveConflictException>(
                () => service.Save(
                    session,
                    'C',
                    overwrite: false));
            Assert.True(
                File.Exists(
                    Path.Combine(
                        directory,
                        "CHRDATC1.sav")));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory,
                    recursive: true);
            }
        }
    }

    [Fact]
    public void OverwriteRemovesStaleHigherNumberedCharacterFiles()
    {
        var directory = CreateDirectory();
        try
        {
            var first = CreateCharacter();
            first.Identity.Rename("First");
            var second = new Character(
                new CharacterIdentity(
                    new(51),
                    "Second",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            };
            second.Identity.Rename("Second");
            var larger = new CampSession(
                new Party([first, second]));
            larger.RestoreWorldState(
                new KrynnWorldState());
            var smaller = new CampSession(
                new Party([first]));
            smaller.RestoreWorldState(
                new KrynnWorldState());
            var service = new PartySaveService(directory);

            service.Save(larger, 'A', false);
            service.Save(smaller, 'A', true);

            Assert.True(File.Exists(
                Path.Combine(directory, "CHRDATA1.sav")));
            Assert.Empty(Directory.GetFiles(
                directory,
                "CHRDATA2.*"));
        }
        finally
        {
            Directory.Delete(
                directory,
                recursive: true);
        }
    }

    [Fact]
    public void CommitFailureRollsBackEveryOriginalFile()
    {
        var directory = CreateDirectory();
        try
        {
            var session = CreateSession();
            var writer = new LegacyGameSaveWriter();
            var paths = writer.Write(
                session,
                directory,
                'A',
                overwrite: false);
            var original = paths.ToDictionary(
                path => path,
                File.ReadAllBytes);
            session.Party.Members[0].CurrentHitPoints = 3;
            var commits = 0;
            var failing = new LegacyGameSaveWriter(
                beforeCommit: _ =>
                {
                    commits++;
                    if (commits == 2)
                    {
                        throw new IOException("Injected commit failure.");
                    }
                });

            var exception = Assert.Throws<IOException>(
                () => failing.Write(
                    session,
                    directory,
                    'A',
                    overwrite: true));

            Assert.Contains("rolled back", exception.Message);
            foreach (var (path, expected) in original)
            {
                Assert.Equal(expected, File.ReadAllBytes(path));
            }
            Assert.Empty(
                Directory.GetDirectories(
                    directory,
                    ".legacy-save-*"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReaderRecoversInterruptedOriginalSaveTransaction()
    {
        var directory = CreateDirectory();
        try
        {
            var session = CreateSession();
            var paths = new LegacyGameSaveWriter().Write(
                session,
                directory,
                'A');
            var transaction = Path.Combine(
                directory,
                $".legacy-save-A-{Guid.NewGuid():N}");
            Directory.CreateDirectory(transaction);
            var journal = new List<string>();
            for (var index = 0; index < paths.Count; index++)
            {
                var path = paths[index];
                var backup = Path.Combine(
                    transaction,
                    $"backup-{index}");
                File.Move(path, backup);
                File.WriteAllBytes(path, [0xDD]);
                journal.Add(
                    $"1|{Path.GetFileName(path)}");
            }
            File.WriteAllLines(
                Path.Combine(
                    transaction,
                    "transaction.journal"),
                journal);

            var loaded =
                new LegacyGameSaveReader()
                    .Read(directory, 'A');

            Assert.Single(
                loaded.Session.Party.Members);
            Assert.Empty(
                Directory.GetDirectories(
                    directory,
                    ".legacy-save-*"));
            Assert.All(
                paths,
                path => Assert.NotEqual(
                    new byte[] { 0xDD },
                    File.ReadAllBytes(path)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SuccessfulSaveDeletesMatchingStandaloneCharacterFiles()
    {
        var directory = CreateDirectory();
        try
        {
            var character = CreateCharacter();
            var stem =
                CharacterSaveFileName.CreateStem(
                    character.Identity.Name);
            var standalone =
                new CreatedCharacterSaveService(directory);
            standalone.Save(
                character,
                stem,
                overwrite: false);
            var session = new CampSession(
                new Party([character]));
            session.RestoreWorldState(
                new KrynnWorldState());

            new LegacyGameSaveWriter().Write(
                session,
                directory,
                'A');

            Assert.False(File.Exists(
                Path.Combine(directory, stem + ".who")));
            Assert.False(File.Exists(
                Path.Combine(directory, stem + ".stf")));
            Assert.False(File.Exists(
                Path.Combine(directory, stem + ".sfx")));
            Assert.True(File.Exists(
                Path.Combine(directory, "SAVGAMA.DAT")));
            Assert.True(File.Exists(
                Path.Combine(directory, "CHRDATA1.sav")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(
                new(50),
                "Legacy Hero",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };

    private static CampSession CreateSession()
    {
        var session = new CampSession(
            new Party([CreateCharacter()]));
        session.RestoreWorldState(
            new KrynnWorldState());
        return session;
    }

    private static string CreateDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-transaction-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static byte[] Pattern(
        int length,
        byte value)
    {
        var result = new byte[length];
        Array.Fill(result, value);
        return result;
    }
}
