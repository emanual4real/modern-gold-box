using System.Text.Json;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// The player's choices that last between runs, kept in <c>dkk-settings.json</c> in the save directory: today, whether the mouse is on
/// (Initialize Mouse/Joystick on the party menu).
/// </summary>
// PORT DEFECT: chargen.pas:2056-2102 and 2135-2145 keep the choice in the configuration file's input line (M or N); the port keeps it in
// its own settings file beside the saves (user decision, 2026-12-23), so the checked-in appsettings.json is not rewritten.
public sealed class DkkSettings(string directory)
{
    public const string FileName = "dkk-settings.json";

    private sealed record Stored(bool Mouse = true);

    private string Path => System.IO.Path.Combine(directory, FileName);

    /// <summary>Whether the mouse is on; a missing or unreadable file means on.</summary>
    public bool MouseOn()
    {
        try
        {
            return JsonSerializer.Deserialize<Stored>(File.ReadAllBytes(Path), JsonSerializerOptions.Web)?.Mouse ?? true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return true;
        }
    }

    /// <summary>Remembers the choice; a failure to write is reported on the console and the game goes on.</summary>
    public void SaveMouse(bool on)
    {
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path, JsonSerializer.SerializeToUtf8Bytes(new Stored(on), JsonSerializerOptions.Web));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the settings: {exception.Message}");
        }
    }
}
