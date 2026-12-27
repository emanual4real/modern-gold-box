namespace DeathKnightsOfKrynn.Core.Input;

public enum DkkDisplayMode : byte { Cga, Ega, Tandy }

/// <summary>gdconsts c_sound.pas: the sound modes.</summary>
public enum DkkSoundMode : byte { Cms = 0, AdLib = 2, Tandy = 3, Speaker = 4, Off = 5 }

public enum DkkInputDevice : byte { Joystick, Mouse, None }

/// <summary>
/// gameboot.pas (DKK): dkk.cfg, the file the first start writes and every start reads: the display, sound and input letters, the two save
/// paths, a flag line, and for a joystick its 14 calibration words.
/// </summary>
/// <param name="Display">Line 1: 'E' EGA, 'T' Tandy, any other letter CGA.</param>
/// <param name="Sound">Line 2: 'C' CMS, 'A' AdLib, 'T' Tandy, 'P' speaker, any other letter off.</param>
/// <param name="Input">Line 3: 'J' joystick, 'M' mouse, 'N' none; any other letter leaves both off.</param>
/// <param name="SavePath">Line 4.</param>
/// <param name="ChampionsSavePath">Line 5.</param>
/// <param name="Flag">Line 6 (written as 'F').</param>
/// <param name="JoystickCalibration">The 7 x words then 7 y words, interleaved as written (x0, y0, x1, y1 ...); empty without a joystick.</param>
// Unimplemented: the first-start questions and the screens around them (gameboot.pas:55-155), the overlay and heap set-up, the video mode
// and the notice about Tandy; DOS-only.
public sealed record GameConfig(
    DkkDisplayMode Display,
    DkkSoundMode Sound,
    DkkInputDevice Input,
    string SavePath,
    string ChampionsSavePath,
    char Flag,
    IReadOnlyList<ushort> JoystickCalibration)
{
    /// <summary>gameboot.pas:ReadMenuChoice (28): the digit of a key when it lies in the range, otherwise null (the source waits for another key).</summary>
    public static int? MenuChoice(char key, int minimum, int maximum) =>
        key is >= '0' and <= '9' && key - '0' >= minimum && key - '0' <= maximum ? key - '0' : null;

    /// <summary>gameboot.pas:132-173 and 189-212: reads the lines of dkk.cfg.</summary>
    // SOURCE DEFECT (C# requirement): gameboot.pas:189-212 ReadLn a missing line as an empty string or a failed read; a file with too few
    // lines gives empty fields here, and an unreadable calibration word is 0.
    public static GameConfig Parse(IReadOnlyList<string> lines)
    {
        string Line(int i) => i < lines.Count ? lines[i] : "";
        char Letter(int i) => Line(i).Length > 0 ? Line(i)[0] : '\0';

        var display = Letter(0) switch
        {
            'E' => DkkDisplayMode.Ega,
            'T' => DkkDisplayMode.Tandy,
            _ => DkkDisplayMode.Cga,
        };
        var sound = Letter(1) switch
        {
            'C' => DkkSoundMode.Cms,
            'A' => DkkSoundMode.AdLib,
            'T' => DkkSoundMode.Tandy,
            'P' => DkkSoundMode.Speaker,
            _ => DkkSoundMode.Off,
        };
        var input = Letter(2) switch
        {
            'J' => DkkInputDevice.Joystick,
            'M' => DkkInputDevice.Mouse,
            _ => DkkInputDevice.None,
        };
        var calibration = new List<ushort>();
        if (input == DkkInputDevice.Joystick)
        {
            for (var i = 0; i < 14; i++)
            {
                calibration.Add(ushort.TryParse(Line(6 + i).Trim(), out var word) ? word : (ushort)0);
            }
        }

        return new GameConfig(display, sound, input, Line(3), Line(4), Letter(5), calibration);
    }

    /// <summary>
    /// gameboot.pas:ChoosePath (the repeated block at 105-120 and 123-141): the path the player typed, or the default when it is not a
    /// drive letter A..P, a colon and at least two more characters (and, for A or B, not the game's own drive). Upper-cased, with a
    /// closing backslash.
    /// </summary>
    /// <param name="entered">What was typed.</param>
    /// <param name="defaultPath">The default.</param>
    /// <param name="gameDrive">The first letter of the game's own path.</param>
    /// <param name="usedDefault">True when the default replaced the answer (the source then shows it and waits 2 seconds).</param>
    // SOURCE DEFECT (C# requirement): gameboot.pas:105 and 123 read entered[1] of an empty answer; it counts as invalid here.
    public static string ChoosePath(string entered, string defaultPath, char gameDrive, out bool usedDefault)
    {
        var path = entered.Length > 0 ? char.ToUpperInvariant(entered[0]) + entered[1..] : entered;
        var valid = path.Length >= 4
            && path[1] == ':'
            && (path[0] is not ('A' or 'B') || path[0] != gameDrive)
            && path[0] is >= 'A' and <= 'P';
        usedDefault = !valid;
        if (!valid)
        {
            path = defaultPath;
        }

        path = path.ToUpperInvariant();
        return path.EndsWith('\\') ? path : path + '\\';
    }
}
