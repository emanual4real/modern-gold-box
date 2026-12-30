using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolCharacterFilesTests
{
    private static PoolCharacter Sample()
    {
        var character = new PoolCharacter
        {
            Name = "BORIN", RandomTag = 7, Race = Race.Dwarf, Age = 60, Experience = 2001, Npc = 0xB1, HirelingShare = 2,
        };
        character.Abilities[0] = 18;
        character.ClassLevels[(int)CharacterClass.Fighter] = 1;
        character.Coins[(int)CoinKind.Gold] = 200;
        character.KnownSpells[11] = true;
        character.Effects.Add(new Effect((byte)EffectKind.PoisonSaveBonus, 0, 0xFF, 0));
        character.Items.Add(new Item("", 36, [36, 0, 162], 1, 0, true, 1, false, 60, 0, 2000, 0, 0, 0, null));
        character.Items.Add(new Item("", 62, [208, 0, 0], 0, 0, false, 0, false, 25, 0, 300, 0x81, 2, 0,
            [new ScrollSpell(1, true), new ScrollSpell(2, false), new ScrollSpell(0, false)]));
        return character;
    }

    [Fact]
    public void TheMemorizedSpellsAndTheStudyHoursAreKept()
    {
        var character = Sample();
        character.MemorizedSpells[19] = new(3, false);
        character.MemorizedSpells[20] = new(1, true);
        character.RestHours = 4;

        var read = PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(character));

        Assert.Equal(character.MemorizedSpells, read.MemorizedSpells);
        Assert.Equal(4, read.RestHours);
    }

    [Fact]
    public void ACharacterReadsBackAsWritten() =>
        Assert.Equivalent(Sample(), PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(Sample())), strict: true);

    [Fact]
    public void AScrollSpellChangedApartFromTheItemBytesIsKept()
    {
        var character = Sample();
        character.Items[1].ScrollSpells![0].Spell = 0;

        var read = PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(character));

        Assert.Equal(0, read.Items[1].ScrollSpells![0].Spell);
    }

    [Fact]
    public void AFileOfAnEarlierVersionIsRefused()
    {
        var text = System.Text.Encoding.UTF8.GetString(PoolCharacterFiles.Encode(Sample()));
        var earlier = text.Replace("\"version\": 2", "\"version\": 1");
        Assert.NotEqual(text, earlier);

        Assert.Throws<InvalidDataException>(() => PoolCharacterFiles.Decode(System.Text.Encoding.UTF8.GetBytes(earlier)));
    }

    [Fact]
    public void AValueThatWouldOverrunATableIsRefused()
    {
        var character = Sample();
        character.ClassLevels[0] = 40;

        Assert.Throws<InvalidDataException>(() => PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(character)));
    }

    [Fact]
    public void AThiefOfLevelNineReadsBack()
    {
        var character = Sample();
        character.ClassLevels[(int)CharacterClass.Thief] = 9;

        var read = PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(character));

        Assert.Equal(9, read.Level(CharacterClass.Thief));
    }

    [Fact]
    public void ASavedNameIsReplacedOnlyWhenAskedAndOnlyItsOwnerDeletesIt()
    {
        var files = new PoolCharacterFiles(Directory.CreateTempSubdirectory("por-test-").FullName);
        Assert.Null(files.Save(Sample(), overwrite: false));
        Assert.Equal("BORIN", files.Save(Sample(), overwrite: false));

        var other = Sample();
        other.RandomTag = 8;
        Assert.Throws<IOException>(() => files.Delete(other));
        files.Delete(Sample());

        Assert.Empty(files.List());
    }
}
