using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Characters;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// The port's own roster save (user decision 2026-12-22); the stem comes from saveload.pas:SaveChar (341) and daxio.pas:SanitizeFileName.
public sealed class DkkCharacterRosterTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "dkk-roster-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    private static DeathKnightsCharacter Hero(string name)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        return c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Name = name; }); });
    }

    [Theory]
    [InlineData("Sir Fred", "SIRFRED")]
    [InlineData("A.B.C", "ABC")]
    [InlineData("Bartholomew", "BARTHOLO")]
    public void TheStemIsTheCleanedName(string name, string stem) => Assert.Equal(stem, DkkSaveFileNames.StemFor(name));

    [Fact]
    public void ASavedCharacterReadsBack()
    {
        var roster = new DkkCharacterRoster(directory);
        var hero = Hero("Fred");
        var path = roster.Save(hero);
        Assert.EndsWith("FRED.dkk-character.json", path);
        Assert.Equal(["FRED"], roster.Discover());
        Assert.Equal("Fred", roster.Read("FRED").Identity.Name);
    }

    [Fact]
    public void SavingOverAnExistingFileNeedsPermission()
    {
        var roster = new DkkCharacterRoster(directory);
        roster.Save(Hero("Fred"));
        Assert.Throws<DkkCharacterConflictException>(() => roster.Save(Hero("Fred")));
        roster.Save(Hero("Fred"), overwrite: true);
        Assert.Single(roster.Discover());
    }

    [Fact]
    public void DeleteRemovesTheMatchingFile()
    {
        var roster = new DkkCharacterRoster(directory);
        var hero = Hero("Fred");
        roster.Save(hero);
        roster.Delete(hero);
        Assert.Empty(roster.Discover());
        roster.Delete(hero); // nothing there: no error
    }

    [Fact]
    public void DeleteRefusesAFileOfAnotherCharacter()
    {
        var roster = new DkkCharacterRoster(directory);
        roster.Save(Hero("Fred"), "SHARED");
        Assert.Throws<IOException>(() => roster.Delete(Hero("Barney"), "SHARED"));
        Assert.Single(roster.Discover());
    }

    [Fact]
    public void ABadStemIsRefused()
    {
        var roster = new DkkCharacterRoster(directory);
        Assert.Throws<ArgumentException>(() => roster.Save(Hero("Fred"), "../evil"));
        Assert.Throws<ArgumentException>(() => roster.Save(Hero("Fred"), "TOOLONGNAME"));
    }

    [Fact]
    public void AMissingFileIsReported() =>
        Assert.Throws<FileNotFoundException>(() => new DkkCharacterRoster(directory).Read("NOBODY"));

    [Fact]
    public void CoKStyleFilesAreNotListed()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "OTHER.cok-character.json"), "{}");
        Assert.Empty(new DkkCharacterRoster(directory).Discover());
    }
}
