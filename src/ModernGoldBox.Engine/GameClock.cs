namespace ModernGoldBox.Engine;

public sealed class GameClock
{
    private static readonly int[] UnitScales = [10, 10, 6, 24, 30, 12];
    private readonly long[] values = new long[7];

    public GameClock()
    {
    }

    public GameClock(
        int tick,
        int minute,
        int tenMinutes,
        int hour,
        int day,
        int month,
        int year)
    {
        long[] initial =
        [
            tick,
            minute,
            tenMinutes,
            hour,
            day,
            month,
            year,
        ];
        if (initial.Any(value => value < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(initial), "Clock components cannot be negative.");
        }

        initial.CopyTo(values, 0);
        _ = Normalize();
    }

    public GameClock(IReadOnlyList<long> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Count != values.Length)
        {
            throw new ArgumentException("A game clock requires seven components.", nameof(components));
        }

        for (var index = 0; index < values.Length; index++)
        {
            if (components[index] < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(components),
                    "Clock components cannot be negative.");
            }

            values[index] = components[index];
        }

        _ = Normalize();
    }

    public long this[GameClockUnit unit]
    {
        get
        {
            EnsureDefined(unit);
            return values[(int)unit];
        }
    }

    public GameClockAdvance Advance(GameClockUnit unit, long amount)
    {
        EnsureDefined(unit);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var index = (int)unit;
        values[index] = checked(values[index] + amount);
        return Normalize();
    }

    public IReadOnlyList<long> Snapshot() => values.ToArray();

    private GameClockAdvance Normalize()
    {
        long hourCarries = 0;
        long yearBoundaryCrossings = 0;
        for (var index = 0; index < UnitScales.Length; index++)
        {
            if (values[index] < UnitScales[index])
            {
                continue;
            }

            var carry = values[index] / UnitScales[index];
            values[index] %= UnitScales[index];
            values[index + 1] = checked(values[index + 1] + carry);
            if (index == (int)GameClockUnit.Hour)
            {
                hourCarries += carry;
            }
        }

        if (values[(int)GameClockUnit.Year] >= 256)
        {
            yearBoundaryCrossings = 1;
            values[(int)GameClockUnit.Year] -= 256;
        }

        return new(hourCarries, yearBoundaryCrossings);
    }

    private static void EnsureDefined(GameClockUnit unit)
    {
        if (!Enum.IsDefined(unit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit));
        }
    }
}
