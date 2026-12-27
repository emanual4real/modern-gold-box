namespace ModernGoldBox.Formats.Tests;

public sealed class CharacterFilesTests
{
    [Theory]
    [InlineData("Sir Borin!", "SIRBORIN")]
    [InlineData("a-b_c", "A-B_C")]
    [InlineData("...", "")]
    public void AStemKeepsUpToEightSafeCharacters(string name, string stem) =>
        Assert.Equal(stem, CharacterFileStem.Create(name));

    [Fact]
    public void FilesAreListedReadAndDeletedByStem()
    {
        var files = new CharacterFiles(Directory.CreateTempSubdirectory("files-test-").FullName, ".x.json", 16);
        Assert.Null(files.Read("ONE"));

        files.Write("ONE", [1]);
        files.Write("ONE", [2]);

        Assert.Equal(["ONE"], files.List());
        Assert.Equal([2], files.Read("one"));
        files.Delete("ONE");
        Assert.False(files.Exists("ONE"));
        Assert.Throws<ArgumentException>(() => files.Write("../ONE", [1]));
    }
}
