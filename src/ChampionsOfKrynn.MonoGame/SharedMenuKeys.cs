using Microsoft.Xna.Framework.Input;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>The key a shared menu reads from the keyboard: menucore.pas:MenuHorizontal's key loop (arrow keys are extended codes).</summary>
internal static class SharedMenuKeys
{
    public static (char Character, bool Extended)? Of(Func<Keys, bool> pressed)
    {
        if (pressed(Keys.Left)) return ((char)75, true);
        if (pressed(Keys.Right)) return ((char)77, true);
        if (pressed(Keys.Up)) return ((char)72, true);
        if (pressed(Keys.Down)) return ((char)80, true);
        if (pressed(Keys.PageUp)) return ((char)73, true);
        if (pressed(Keys.PageDown)) return ((char)81, true);
        if (pressed(Keys.Home)) return ((char)71, true);
        if (pressed(Keys.End)) return ((char)79, true);
        if (pressed(Keys.Escape)) return ((char)27, false);
        if (pressed(Keys.Enter)) return ((char)13, false);
        if (pressed(Keys.Space)) return (' ', false);
        for (var letter = Keys.A; letter <= Keys.Z; letter++)
        {
            if (pressed(letter)) return ((char)('A' + (letter - Keys.A)), false);
        }
        for (var digit = 0; digit <= 9; digit++)
        {
            if (pressed(Keys.D0 + digit) || pressed(Keys.NumPad0 + digit)) return ((char)('0' + digit), false);
        }
        return null;
    }
}
