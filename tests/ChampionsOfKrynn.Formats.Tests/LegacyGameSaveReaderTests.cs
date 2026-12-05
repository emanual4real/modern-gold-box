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
            var save = CreateSave();
            // types.pas:475-481 maps the source clock words in zone 0 at
            // byte offsets $18E/$190/$192.
            WriteWord(save.Zone0, 0x18e, 5);
            WriteWord(save.Zone0, 0x190, 4);
            WriteWord(save.Zone0, 0x192, 13);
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
            Assert.Contains('A', new PartySaveReader().Discover(directory));
            Assert.Equal(
                "Legacy Hero",
                new PartySaveReader()
                    .Read(directory, 'A')
                    .Party
                    .Current!
                    .Identity
                    .Name);
            result.Session.AdvanceTime(70);
            Assert.Equal(5, result.Session.Clock[GameClockUnit.Minute]);
            Assert.Equal(5, result.Session.Clock[GameClockUnit.TenMinutes]);
            Assert.Equal(14, result.Session.Clock[GameClockUnit.Hour]);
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
}
