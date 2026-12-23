namespace DeathKnightsOfKrynn.Core.Input;

/// <summary>GDVars.soundMode (C_Sound): the modes ReadGameKey's Ctrl-S switches between.</summary>
public enum SoundMode
{
    Off,
    Tandy,
    Speaker,
    Other,
}

/// <summary>What ReadGameKey's control keys change, and the sound and music drivers they tell.</summary>
public sealed class GameKeyState
{
    public SoundMode SoundMode { get; set; } = SoundMode.Speaker;

    public SoundMode SavedSoundMode { get; set; }

    /// <summary>GDVars.soundActive = 1: the built-in driver is resident.</summary>
    public bool SoundActive { get; set; }

    public bool MusicOn { get; set; } = true;

    public bool TraceActive { get; set; }

    /// <summary>GDVars.demoMode: the keyboard read returns #0 at once.</summary>
    public bool DemoMode { get; set; }

    public bool MousePresent { get; set; }

    public bool JoystickActive { get; set; }

    /// <summary>GDVars.mouseClick: the last key came from a mouse button.</summary>
    public bool MouseClick { get; set; }

    /// <summary>The sound driver's off command was sent (SoundDrv.SoundCommand(soundOff)) and the on command.</summary>
    public Action? SoundOff { get; set; }

    public Action? SoundOn { get; set; }

    /// <summary>MusDrv.StopHook.</summary>
    public Action? StopMusic { get; set; }

    /// <summary>GameIo.ExitGame.</summary>
    public Action? ExitGame { get; set; }
}

/// <summary>gameio.pas (DKK): the game's control keys and the translation of mouse and joystick input into keys.</summary>
public static class GameKeyRules
{
    public const char Enter = '\r';
    public const char Escape = '\u001b';

    /// <summary>gdconsts.pas:joystickZoneKeys (2417): the numpad key of each stick zone 0..7, then 32 and 0.</summary>
    public static readonly byte[] JoystickZoneKeys = [56, 57, 54, 51, 50, 49, 52, 55, 32, 0];

    /// <summary>
    /// gameio.pas:ReadGameKey (18-): Ctrl-S (#19) turns sound effects off, or back to the saved mode (every card, a user override); Ctrl-U (#21) toggles
    /// the music, shutting the driver down when off; Ctrl-D (#4) toggles the trace flag; Ctrl-Z (#26) walks each member's effect list while
    /// the trace is on (which does nothing); Ctrl-C (#3) exits the game. The key is returned as it was.
    /// </summary>
    // Unimplemented: reading the keyboard, mouse and joystick; the screen supplies the key and calls this.
    public static char Apply(char key, GameKeyState state)
    {
        if (key == 19)
        {
            if (state.SoundMode != SoundMode.Off)
            {
                state.SavedSoundMode = state.SoundMode;
                if (state.SoundActive)
                {
                    state.SoundOff?.Invoke();
                }

                state.SoundMode = SoundMode.Off;
            }

            // PORT DEFECT: gameio.pas:129-135 turn sound back on only from a saved Tandy or speaker mode, so a game on CMS or AdLib stays
            // muted after one Ctrl-S. User decision 2026-12-23: Ctrl-S and Ctrl-U work for every sound card, so every saved mode but Off
            // comes back.
            else if (state.SavedSoundMode != SoundMode.Off)
            {
                state.SoundMode = state.SavedSoundMode;
                if (state.SoundActive)
                {
                    state.SoundOn?.Invoke();
                }
            }
        }

        if (key == 21)
        {
            state.MusicOn = !state.MusicOn;
            if (!state.MusicOn)
            {
                state.StopMusic?.Invoke();
            }
        }

        switch (key)
        {
            case (char)4:
                state.TraceActive = !state.TraceActive;
                break;
            case (char)3:
                state.ExitGame?.Invoke();
                break;
        }

        return key;
    }

    /// <summary>
    /// gameio.pas:TranslateJoystick (82-): a stick zone 0..7 is its numpad key; otherwise button 1 is Enter and button 2 Escape.
    /// </summary>
    /// <returns>Whether the input counts, and the key; the key is null for a button other than 1 or 2, which counts without changing the key.</returns>
    // SOURCE DEFECT: gameio.pas:82-100 end the wait for a button other than 1 or 2 without setting the key, so ReadGameKey returns the key
    // variable's earlier value (uninitialized the first time); no key here.
    public static (bool Ready, char? Key) TranslateJoystick(int special, int scan)
    {
        if (scan < 8)
        {
            return (true, (char)JoystickZoneKeys[scan]);
        }

        return special switch
        {
            1 => (true, Enter),
            2 => (true, Escape),
            0 => (false, null),
            _ => (true, null),
        };
    }

    /// <summary>gameio.pas:TranslateMouse (102-): button 1 is Enter, button 2 Escape; any button notes a mouse click.</summary>
    /// <returns>Whether a button is down (a click), and the key (null for a button other than 1 or 2, as for the joystick).</returns>
    public static (bool Click, char? Key) TranslateMouse(int special) => special switch
    {
        0 => (false, null),
        1 => (true, Enter),
        2 => (true, Escape),
        _ => (true, null),
    };

    /// <summary>
    /// gameio.pas:InputPending (23-): a key is waiting, or with a mouse a button is down, or without a mouse and with a joystick a button is
    /// down or the stick is out of the center (scan below 8).
    /// </summary>
    public static bool InputPending(GameKeyState state, bool keyPressed, int mouseSpecial, int joystickSpecial, int joystickScan)
    {
        if (state.MousePresent)
        {
            return keyPressed || mouseSpecial != 0;
        }

        if (state.JoystickActive)
        {
            return keyPressed || joystickSpecial > 0 || joystickScan < 8;
        }

        return keyPressed;
    }
}
