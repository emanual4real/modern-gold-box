using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ModernGoldBox.App;

namespace ChampionsOfKrynn.Formats.Tests;

// The developer CLI is port-only tooling (no Pascal counterpart). These tests
// use synthetic saves and a zero-filled synthetic ITEMS table in a temp folder.
public sealed class DeveloperCliRunnerTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 15, 9, 30, 0);
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), $"cok-dev-cli-{Guid.NewGuid():N}");
    private readonly string itemsFile;

    public DeveloperCliRunnerTests()
    {
        Directory.CreateDirectory(directory);
        itemsFile = Path.Combine(directory, "ITEMS");
        File.WriteAllBytes(itemsFile, new byte[BaseItemRecordCodec.ObservedFileLength]);
        new PartySaveService(directory).Save(
            new Party([CreateCharacter(1, "Tika"), CreateCharacter(2, "Caramon")]),
            'A',
            overwrite: false);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void BatchCommandsAreSavedAndTheOldSlotIsBackedUp()
    {
        var (code, text) = Run("-- give 1 item 18 plus 1 ; set caramon str 17");

        Assert.Equal(0, code);
        Assert.Contains("Saved slot A", text);
        var restored = new PartySaveReader().Read(directory, 'A').Party.Members;
        var item = Assert.Single(restored[0].Inventory);
        Assert.Equal(new ItemTypeId(18), item.Type);
        Assert.Equal(1, item.Plus);
        Assert.Equal(17, restored[1].Abilities[Ability.Strength].Base);

        var backup = Path.Combine(directory, DeveloperCliRunner.BackupDirectoryName, "20261215-093000-A");
        Assert.True(File.Exists(Path.Combine(backup, "SAVGAMA.COK")));
        Assert.True(File.Exists(Path.Combine(backup, "CHRDATA2.who")));
    }

    [Fact]
    public void AFailedCommandLeavesTheSaveUntouched()
    {
        var before = SlotBytes();

        var (code, text) = Run("-- give 1 item 18 ; learn 1 no such spell");

        Assert.Equal(1, code);
        Assert.Contains("No spell matches", text);
        Assert.Equal(before, SlotBytes());
        Assert.False(Directory.Exists(Path.Combine(directory, DeveloperCliRunner.BackupDirectoryName)));
    }

    [Fact]
    public void DryRunWritesNothing()
    {
        var before = SlotBytes();

        var (code, text) = Run("--dry-run -- heal all ; set 1 steel 500");

        Assert.Equal(0, code);
        Assert.Contains("Dry run", text);
        Assert.Equal(before, SlotBytes());
    }

    [Fact]
    public void ReadOnlyCommandsDoNotSave()
    {
        var (code, text) = Run("-- party ; show tika");

        Assert.Equal(0, code);
        Assert.Contains("1. Tika", text);
        Assert.DoesNotContain("Saved slot", text);
        Assert.False(Directory.Exists(Path.Combine(directory, DeveloperCliRunner.BackupDirectoryName)));
    }

    [Fact]
    public void InteractiveQuitTwiceDiscardsChanges()
    {
        var before = SlotBytes();

        var (code, text) = Run(string.Empty, "give 1 item 18\nquit\nquit\n");

        Assert.Equal(0, code);
        Assert.Contains("unsaved changes", text);
        Assert.Equal(before, SlotBytes());
    }

    [Fact]
    public void InteractiveSaveWritesTheSlot()
    {
        var (code, _) = Run(string.Empty, "set 2 maxhp 30\nsave\nquit\n");

        Assert.Equal(0, code);
        Assert.Equal(30, new PartySaveReader().Read(directory, 'A').Party.Members[1].MaximumHitPoints);
    }

    [Theory]
    [InlineData("--save-directory X --slot A")]
    [InlineData("--save-directory X --slot K --items-file Y")]
    [InlineData("--slot A --items-file Y")]
    public void MissingOrBadOptionsPrintUsage(string arguments)
    {
        using var output = new StringWriter();

        var code = DeveloperCliRunner.Run(
            arguments.Split(' '), new StringReader(string.Empty), output, () => Now);

        Assert.Equal(2, code);
        Assert.StartsWith("Usage:", output.ToString());
    }

    [Fact]
    public void BackupCopiesOnlyTheChosenSlot()
    {
        File.WriteAllBytes(Path.Combine(directory, "CHRDATB1.who"), [1]);
        File.WriteAllBytes(Path.Combine(directory, "SAVGAMA.DAT"), [2]);

        var backup = DeveloperCliRunner.BackUpSlot(directory, 'A', Now);
        var again = DeveloperCliRunner.BackUpSlot(directory, 'A', Now);

        Assert.NotNull(backup);
        var names = Directory.GetFiles(backup!).Select(Path.GetFileName).Order().ToArray();
        Assert.Contains("SAVGAMA.DAT", names);
        Assert.Contains("CHRDATA1.who", names);
        Assert.DoesNotContain("CHRDATB1.who", names);
        Assert.DoesNotContain("ITEMS", names);
        Assert.EndsWith("-A-2", again);
        Assert.Null(DeveloperCliRunner.BackUpSlot(directory, 'C', Now));
    }

    private (int Code, string Text) Run(string extra, string input = "")
    {
        using var output = new StringWriter();
        var arguments = new[] { "--save-directory", directory, "--slot", "a", "--items-file", itemsFile }
            .Concat(extra.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
        var code = DeveloperCliRunner.Run(arguments, new StringReader(input), output, () => Now);
        return (code, output.ToString());
    }

    private Dictionary<string, string> SlotBytes() =>
        Directory.GetFiles(directory)
            .Where(path => Path.GetFileName(path) != "ITEMS")
            .ToDictionary(Path.GetFileName, path => Convert.ToBase64String(File.ReadAllBytes(path)))!;

    private static Character CreateCharacter(int id, string name)
    {
        var character = new Character(
            new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            CurrentHitPoints = 8,
            MaximumHitPoints = 8,
        };
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] = new(10, 10);
        }

        character.Progression.SetClassLevel(2, 1);
        character.Progression.RolledHitPoints = 8;
        return character;
    }
}
