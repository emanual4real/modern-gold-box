using System.Text.Json;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// Whether the mouse is on (Initialize Mouse/Joystick on the party menu), kept between runs in a game's settings file in its save
/// directory: <c>cok-settings.json</c>, <c>dkk-settings.json</c>.
/// </summary>
// DECIDED (user, 2026-12-23 DKK, 2026-12-27 CoK): chargen.pas:InitMouseJoystick (CoK 1995-2147, DKK 2056-2102 and 2135-2145) keeps the
// choice in the configuration file's input line (M or N); the port keeps it in its own settings file beside the saves, so the checked-in
// appsettings.json is not rewritten.
public sealed class MouseSettings(string directory, string fileName)
{
    private sealed record Stored(bool Mouse = true);

    private string Path => System.IO.Path.Combine(directory, fileName);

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
