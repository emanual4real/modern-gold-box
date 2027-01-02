namespace ModernGoldBox.Core.Camp;

/// <summary>
/// The rest time of the camp, shared by Champions of Krynn (gametime.pas:164-193, 216-251) and Death Knights of Krynn
/// (gametime.pas:144-174, 197-232). Both games keep seven components (tenths of minutes up to years) in a table and use the same
/// limits and the same carry, fold and borrow rules, compared line by line in docs/dev/krynn/dkk/compare/gametime.md. The year carry of
/// ValidateClock (aging the party) cannot happen for a rest time, since months fold into days, so it is not here.
/// </summary>
public static class RestTimeRules
{
    public const int Minutes = 1;
    public const int TenMinutes = 2;
    public const int Hours = 3;
    public const int Days = 4;
    public const int Months = 5;
    public const int Components = 7;

    /// <summary>The limit of each component (gametime.pas: unitScale).</summary>
    public static readonly ushort[] UnitScale = [10, 10, 6, 24, 30, 12, 256];

    /// <summary>
    /// ValidateRestTime: carries each component into the next, folds the months into days and caps the days at 99.
    /// <paramref name="hourCarried"/> runs for each carry out of the hours (index 3); in the Krynn games the clock does more there.
    /// </summary>
    public static void Normalize(ushort[] rest, Action? hourCarried = null)
    {
        for (var i = 0; i < Months + 1; i++)
        {
            if (rest[i] < UnitScale[i])
            {
                continue;
            }

            rest[i + 1]++;
            rest[i] = unchecked((ushort)(rest[i] - UnitScale[i]));
            if (i == Hours)
            {
                hourCarried?.Invoke();
            }
        }

        if (rest[Months] > 0)
        {
            rest[Days] = unchecked((ushort)(rest[Days] + UnitScale[Days] * rest[Months]));
            rest[Months] = 0;
            if (rest[Days] > 99)
            {
                rest[Days] = 99;
            }
        }
    }

    /// <summary>True when no days, hours or minutes are left (the guard of DecrementRestTime).</summary>
    public static bool IsZero(ushort[] rest) => rest[Days] == 0 && rest[Hours] == 0 && rest[TenMinutes] == 0 && rest[Minutes] == 0;

    /// <summary>
    /// DecrementRestTime: takes <paramref name="count"/> off <paramref name="unit"/>, borrowing from the larger components; with nothing
    /// to borrow the rest time is cleared. Nothing happens when none is left.
    /// </summary>
    public static void Decrement(ushort[] rest, byte count, int unit, Action? hourCarried = null)
    {
        if (IsZero(rest))
        {
            return;
        }

        while (count > rest[unit])
        {
            var j = unit + 1;
            while (rest[j] == 0 && j < Months)
            {
                j++;
            }

            if (j == Months)
            {
                Array.Clear(rest);
                count = 0;
            }
            else
            {
                for (var k = j; k >= unit + 1; k--)
                {
                    rest[k]--;
                    rest[k - 1] = unchecked((ushort)(rest[k - 1] + UnitScale[k - 1]));
                }
            }
        }

        rest[unit] = unchecked((ushort)(rest[unit] - count));
        Normalize(rest, hourCarried);
    }

    /// <summary>TwoDigitStr: the value as a byte with at least two digits, the first two kept.</summary>
    public static string TwoDigitStr(ushort value)
    {
        var narrowed = unchecked((byte)value);
        var text = narrowed < 10 ? "0" + narrowed : narrowed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length > 2 ? text[..2] : text;
    }
}
