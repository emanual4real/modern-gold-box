using System.Buffers.Binary;

namespace ModernGoldBox.Engine;

public sealed class GameClock
{
    /// <summary>Bytes of a bound store: seven little-endian words.</summary>
    public const int StorageLength = 7 * sizeof(ushort);

    private static readonly int[] UnitScales = [10, 10, 6, 24, 30, 12];
    private readonly long[] values = new long[7];
    private Memory<byte> storage;
    private bool isBound;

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
            Load();
            return values[(int)unit];
        }
    }

    /// <summary>
    /// Makes <paramref name="clockStorage"/> the clock's only copy: the
    /// current values are written into it, and every later read and
    /// advance goes through it, so other writers of the same storage
    /// (such as game scripts) see and change the live clock. The source
    /// keeps its clock only in such words (gametime.pas:201-208).
    /// </summary>
    public void Bind(Memory<byte> clockStorage)
    {
        if (clockStorage.Length != StorageLength)
        {
            throw new ArgumentException(
                $"A bound clock requires {StorageLength} bytes.",
                nameof(clockStorage));
        }
        Load();
        storage = clockStorage;
        isBound = true;
        Store();
    }

    public GameClockAdvance Advance(GameClockUnit unit, long amount)
    {
        EnsureDefined(unit);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        Load();
        var index = (int)unit;
        values[index] = checked(values[index] + amount);
        var advance = Normalize();
        Store();
        return advance;
    }

    public IReadOnlyList<long> Snapshot()
    {
        Load();
        return values.ToArray();
    }

    private void Load()
    {
        if (!isBound)
        {
            return;
        }
        var span = storage.Span;
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = BinaryPrimitives.ReadUInt16LittleEndian(
                span[(index * sizeof(ushort))..]);
        }
    }

    private void Store()
    {
        if (!isBound)
        {
            return;
        }
        var span = storage.Span;
        for (var index = 0; index < values.Length; index++)
        {
            // The source components are Words (types.pas:218); a
            // normalized value always fits.
            BinaryPrimitives.WriteUInt16LittleEndian(
                span[(index * sizeof(ushort))..],
                checked((ushort)values[index]));
        }
    }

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

        // SOURCE DEFECT: ValidateClock (gametime.pas:169-181) never takes
        // 256 off the year: once the year reaches 256 it stays there, and
        // every later ValidateClock call ages the party again, so the party
        // would age a year per clock check. Fixed on the user's explicit
        // instruction (2026-12-20): the year wraps to 0 and the party is
        // aged once. This is a deliberate fix, not a Port defect.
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
