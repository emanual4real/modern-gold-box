using ChampionsOfKrynn.Formats.World;
using System.Buffers.Binary;
using System.Text;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class LegacyGameSaveReaderTests
{
    [Fact]
    public void LoadsSyntheticLegacyPartyAndAdvancesRestoredClock()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-save-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var character = CreateCharacter();
            var characterStem = Path.Combine(directory, "CHRDATA1");
            new CharacterSaveWriter().Write(
                character,
                characterStem);
            File.Move(characterStem + ".who", characterStem + ".sav");
            // CAMPING (2) before, VIEW_3D (4) current (c_ifc.pas).
            var save = CreateSave() with
            {
                PreviousLocationType = 2,
                InterfaceState = 4,
            };
            // gametime.pas:201-208 keeps the seven clock words, tick to
            // year, in zone 0 at byte offsets $18C-$198.
            WriteWord(save.Zone0, 0x18c, 3);
            WriteWord(save.Zone0, 0x18e, 5);
            WriteWord(save.Zone0, 0x190, 4);
            WriteWord(save.Zone0, 0x192, 13);
            WriteWord(save.Zone0, 0x194, 17);
            WriteWord(save.Zone0, 0x196, 9);
            WriteWord(save.Zone0, 0x198, 42);
            WriteWord(save.Zone0, 0x18a, 32);
            WriteWord(save.Zone0, 0x1cc, 1);
            WriteWord(save.Zone0, 0x1f8, 4);
            WriteWord(save.Zone0, 0x1fe, 3);
            File.WriteAllBytes(
                Path.Combine(directory, "SAVGAMA.DAT"),
                new LegacyGameSaveCodec().Write(save));

            var result = new LegacyGameSaveReader().Read(directory, 'A');

            Assert.Single(result.Session.Party.Members);
            Assert.Equal(
                character.Identity.Name,
                result.Session.Party.Current!.Identity.Name);
            Assert.Equal(
                5,
                result.Session.Clock[GameClockUnit.Minute]);
            Assert.Equal(
                4,
                result.Session.Clock[GameClockUnit.TenMinutes]);
            Assert.Equal(
                13,
                result.Session.Clock[GameClockUnit.Hour]);
            Assert.Equal(
                [3L, 5, 4, 13, 17, 9, 42],
                result.Session.Clock.Snapshot());
            Assert.Contains('A', new PartySaveReader().Discover(directory));
            Assert.Equal(
                "Legacy Hero",
                new PartySaveReader()
                    .Read(directory, 'A')
                    .Party
                    .Current!
                    .Identity
                    .Name);
            Assert.NotNull(result.Session.WorldState);
            Assert.Equal(
                save.Zone0,
                result.Session.RequireKrynnWorld()
                    .Zone0.ToArray());
            Assert.Equal(
                save.MapState.X,
                result.Session.RequireKrynnWorld().MapX);
            Assert.Equal(
                save.WallSlots.Select(slot => slot.Id),
                result.Session.RequireKrynnWorld().WallIds.ToArray());
            Assert.Equal(
                32,
                result.Session.RequireKrynnWorld().GeoMapId);
            Assert.True(
                result.Session.RequireKrynnWorld().View3D);
            // saveload.pas:711-712: previousLocationType takes the saved
            // interfaceState, and interfaceState is MAIN_MENU.
            Assert.Equal(4, result.Session.RequireKrynnWorld().PreviousLocationType);
            Assert.Equal(0, result.Session.RequireKrynnWorld().InterfaceState);
            Assert.Equal(
                4,
                result.Session.RequireKrynnWorld().GameDelay);
            Assert.True(
                result.Session.RequireKrynnWorld()
                    .PicturesEnabled);
            Assert.True(
                result.Session.RequireKrynnWorld()
                    .AnimationsEnabled);
            result.Session.AdvanceTime(70);
            Assert.Equal(5, result.Session.Clock[GameClockUnit.Minute]);
            Assert.Equal(5, result.Session.Clock[GameClockUnit.TenMinutes]);
            Assert.Equal(14, result.Session.Clock[GameClockUnit.Hour]);
            // AdvanceTime writes the clock back to its zone words
            // (gametime.pas:207-208).
            Assert.Equal(
                (ushort)14,
                ReadWord(result.Session.RequireKrynnWorld().Zone0, 0x192));
            Assert.Equal(
                (ushort)17,
                ReadWord(result.Session.RequireKrynnWorld().Zone0, 0x194));
            Assert.True(File.Exists(characterStem + ".sav"));
            Assert.True(File.Exists(
                Path.Combine(directory, "SAVGAMA.DAT")));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void RejectsUnsafeSavedCharacterStem()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-save-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var save = CreateSave("../BAD");
            File.WriteAllBytes(
                Path.Combine(directory, "SAVGAMA.DAT"),
                new LegacyGameSaveCodec().Write(save));

            Assert.Throws<InvalidDataException>(
                () => new LegacyGameSaveReader().Read(directory, 'A'));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void LoadDeletesMatchingStandaloneCharacterFiles()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"legacy-load-cleanup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var character = CreateCharacter();
            var characterStem =
                Path.Combine(directory, "CHRDATA1");
            new CharacterSaveWriter().Write(
                character,
                characterStem);
            File.Move(
                characterStem + ".who",
                characterStem + ".sav");
            File.WriteAllBytes(
                Path.Combine(directory, "SAVGAMA.DAT"),
                new LegacyGameSaveCodec().Write(
                    CreateSave()));
            var standaloneStem =
                CharacterSaveFileName.CreateStem(
                    character.Identity.Name);
            new CreatedCharacterSaveService(directory).Save(
                character,
                standaloneStem,
                overwrite: false);

            new LegacyGameSaveReader().Read(
                directory,
                'A');

            Assert.False(File.Exists(
                Path.Combine(
                    directory,
                    standaloneStem + ".who")));
            Assert.False(File.Exists(
                Path.Combine(
                    directory,
                    standaloneStem + ".stf")));
            Assert.False(File.Exists(
                Path.Combine(
                    directory,
                    standaloneStem + ".sfx")));
            Assert.True(File.Exists(
                characterStem + ".sav"));
        }
        finally
        {
            Directory.Delete(
                directory,
                recursive: true);
        }
    }

    private static LegacyGameSave CreateSave(
        string characterStem = "CHRDATA1")
    {
        var names = new byte[LegacyGameSave.CharacterNameTableLength];
        var bytes = Encoding.ASCII.GetBytes(characterStem);
        names[0] = checked((byte)bytes.Length);
        bytes.CopyTo(names.AsSpan(1));
        return new(
            1,
            new byte[LegacyGameSave.Zone0Length],
            new byte[LegacyGameSave.Zone1Length],
            new byte[LegacyGameSave.Zone2Length],
            new(4, 8, 2, 0, 1),
            1,
            0,
            [new(-1, 0), new(-1, 0), new(-1, 0)],
            1,
            names);
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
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
        character.AddItem(new(
            new(1),
            "Synthetic item",
            new(1),
            new StandardItemData(1, new(0), 0)));
        return character;
    }

    private static void WriteWord(
        byte[] zone,
        int offset,
        ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone.AsSpan(offset, sizeof(ushort)),
            value);

    private static ushort ReadWord(
        ReadOnlySpan<byte> zone,
        int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            zone.Slice(offset, sizeof(ushort)));
}
