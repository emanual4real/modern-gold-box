using System.Text.Json;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class AppSettingsLayersTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("settings-layers").FullName;

    public void Dispose() => Directory.Delete(directory, true);

    private string Write(string name, string json)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void TheEnvironmentsFileIsLaidOverTheSettingsFileKeyByKey()
    {
        var path = Write("appsettings.json", """{ "saves": { "directory": "a" }, "sound": { "device": "AdLib" }, "developer": { "unlocked": false } }""");
        Write("appsettings.Development.json", """{ "saves": { "directory": "b" }, "developer": { "unlocked": true, "skip": true } }""");

        using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(path, "Development"));
        var root = document.RootElement;

        Assert.Equal("b", root.GetProperty("saves").GetProperty("directory").GetString());
        Assert.Equal("AdLib", root.GetProperty("sound").GetProperty("device").GetString());
        Assert.True(root.GetProperty("developer").GetProperty("unlocked").GetBoolean());
        Assert.True(root.GetProperty("developer").GetProperty("skip").GetBoolean());
    }

    [Fact]
    public void ANonObjectValueReplacesTheBaseValue()
    {
        var path = Write("appsettings.json", """{ "list": [1, 2], "name": "x", "nested": { "a": 1 } }""");
        Write("appsettings.Development.json", """{ "list": [3], "name": { "first": "y" }, "nested": 5 }""");

        using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(path, "Development"));
        var root = document.RootElement;

        Assert.Equal(1, root.GetProperty("list").GetArrayLength());
        Assert.Equal("y", root.GetProperty("name").GetProperty("first").GetString());
        Assert.Equal(5, root.GetProperty("nested").GetInt32());
    }

    [Fact]
    public void AnotherEnvironmentsFileIsNotRead()
    {
        var path = Write("appsettings.json", """{ "sound": { "device": "AdLib" } }""");
        Write("appsettings.Development.json", """{ "sound": { "device": "Off" } }""");

        using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(path, "Production"));

        Assert.Equal("AdLib", document.RootElement.GetProperty("sound").GetProperty("device").GetString());
    }

    [Fact]
    public void WithoutAnEnvironmentFileTheSettingsFileIsUnchanged()
    {
        var path = Write("appsettings.json", """{ "sound": { "device": "AdLib" } }""");

        using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(path, "Development"));

        Assert.Equal("AdLib", document.RootElement.GetProperty("sound").GetProperty("device").GetString());
    }

    [Fact]
    public void CommentsAndTrailingCommasAreAcceptedInBothFiles()
    {
        var path = Write("appsettings.json", "{ // base\n \"a\": 1, }");
        Write("appsettings.Development.json", "{ /* dev */ \"b\": 2, }");

        using var document = JsonDocument.Parse(AppSettingsLayers.ReadMergedJson(path, "Development"));

        Assert.Equal(1, document.RootElement.GetProperty("a").GetInt32());
        Assert.Equal(2, document.RootElement.GetProperty("b").GetInt32());
    }

    [Fact]
    public void TheOverlayIsBesideAnyNamedSettingsFile()
    {
        Assert.Equal(Path.Combine("x", "appsettings.Development.json"), AppSettingsLayers.OverlayPath(Path.Combine("x", "appsettings.json"), "Development"));
        Assert.Equal(Path.Combine("x", "game.Staging.json"), AppSettingsLayers.OverlayPath(Path.Combine("x", "game.json"), "Staging"));
    }

    [Fact]
    public void TheCommandLineNamesTheEnvironment()
    {
        Assert.Equal("Staging", AppSettingsLayers.Environment(["--game", "dkk", "--environment", "Staging"]));
        Assert.Equal("Production", AppSettingsLayers.Environment(["--ENVIRONMENT", "Production"]));
    }
}
