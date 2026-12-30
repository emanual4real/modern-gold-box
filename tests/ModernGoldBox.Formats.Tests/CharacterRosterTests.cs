using System.Text;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class CharacterRosterTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("roster").FullName;

    // A character is a name and a tag; its file holds "name:tag".
    private sealed record Hero(string Name, int Tag);

    private CharacterRoster<Hero> Roster() => new(
        new CharacterFiles(directory, ".hero", 64),
        hero => Encoding.ASCII.GetBytes($"{hero.Name}:{hero.Tag}"),
        data => Encoding.ASCII.GetString(data).Split(':') is [var name, var tag]
            ? new Hero(name, int.Parse(tag))
            : throw new InvalidDataException("Not a hero."),
        hero => CharacterFileStem.Create(hero.Name),
        (one, other) => one == other);

    public void Dispose() => Directory.Delete(directory, true);

    [Fact]
    public void AFileIsReplacedOnlyWhenAsked()
    {
        var roster = Roster();
        Assert.NotNull(roster.Save(new("Ann", 1), overwrite: false));

        Assert.Null(roster.Save(new("Ann", 2), overwrite: false));
        Assert.Equal(1, roster.Read("ANN")!.Tag);
        Assert.NotNull(roster.Save(new("Ann", 2), overwrite: true));
        Assert.Equal(2, roster.Read("ANN")!.Tag);
    }

    [Fact]
    public void AnotherCharactersFileIsNotDeleted()
    {
        var roster = Roster();
        roster.Save(new("Ann", 1), overwrite: false);

        Assert.Throws<IOException>(() => roster.Delete(new("Ann", 2)));
        roster.Delete(new("Ann", 1));
        Assert.Null(roster.Read("ANN"));
    }

    [Fact]
    public void AFileThatCannotBeReadIsLeftOutOfTheList()
    {
        var roster = Roster();
        roster.Save(new("Ann", 1), overwrite: false);
        File.WriteAllText(Path.Combine(directory, "BAD.hero"), "nonsense");

        Assert.Equal(["ANN"], roster.Readable().Select(entry => entry.Stem));
    }
}
