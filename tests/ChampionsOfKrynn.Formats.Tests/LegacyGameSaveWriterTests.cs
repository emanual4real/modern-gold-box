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
                4,
                loaded.Save.MapState.X);
            Assert.Equal(
                9,
                loaded.Save.MapState.Y);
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

    private static byte[] Pattern(
        int length,
        byte value)
    {
        var result = new byte[length];
        Array.Fill(result, value);
        return result;
    }
}
