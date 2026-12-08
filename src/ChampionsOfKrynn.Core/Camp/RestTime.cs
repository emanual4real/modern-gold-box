namespace ChampionsOfKrynn.Core.Camp;

public sealed class RestTime
{
    public const int MinuteComponent = 1;
    public const int TenMinuteComponent = 2;
    public const int HourComponent = 3;
    public const int DayComponent = 4;
    private const int MonthComponent = 5;

    private static readonly ushort[] UnitScale =
        [10, 10, 6, 24, 30, 12, 256];

    private readonly ushort[] components = new ushort[7];
    private readonly Action? hourCarried;

    public RestTime(Action? hourCarried = null)
    {
        this.hourCarried = hourCarried;
    }

    public int Days => components[DayComponent];

    public int Hours => components[HourComponent];

    public int Minutes =>
        10 * components[TenMinuteComponent] +
        components[MinuteComponent];

    public bool IsZero =>
        components[DayComponent] == 0 &&
        components[HourComponent] == 0 &&
        components[TenMinuteComponent] == 0 &&
        components[MinuteComponent] == 0;

    public string DaysText => TwoDigits(components[DayComponent]);

    public string HoursText => TwoDigits(components[HourComponent]);

    public string MinutesText => TwoDigits(
        unchecked((ushort)(
            10 * components[TenMinuteComponent] +
            components[MinuteComponent])));

    public IReadOnlyList<ushort> Snapshot() => components.ToArray();

    public void Restore(IReadOnlyList<ushort> snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Count != components.Length)
        {
            throw new ArgumentException(
                "A rest time requires seven components.",
                nameof(snapshot));
        }
        for (var index = 0; index < components.Length; index++)
        {
            components[index] = snapshot[index];
        }
    }

    public void Clear() => Array.Clear(components);

    public void SetHoursAndMinutes(int minutes)
    {
        if (minutes is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes));
        }
        components[HourComponent] = (ushort)(minutes / 60);
        components[TenMinuteComponent] = (ushort)(
            (minutes - 60 * components[HourComponent]) / 10);
        components[MinuteComponent] = (ushort)(minutes % 10);
    }

    public void Add(RestTimeField field)
    {
        EnsureDefined(field);
        if (field == RestTimeField.Minutes)
        {
            components[MinuteComponent] = unchecked(
                (ushort)(components[MinuteComponent] + 5));
        }
        else
        {
            components[(int)field] = unchecked(
                (ushort)(components[(int)field] + 1));
        }
        Validate();
    }

    public void Subtract(RestTimeField field)
    {
        EnsureDefined(field);
        if (field == RestTimeField.Minutes)
        {
            Decrement(5, MinuteComponent);
        }
        else
        {
            Decrement(1, (int)field);
        }
        Validate();
    }

    public void Decrement(int count, int component)
    {
        if (count is < 0 or > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        if (component is < MinuteComponent or > DayComponent)
        {
            throw new ArgumentOutOfRangeException(nameof(component));
        }
        if (IsZero)
        {
            return;
        }

        while (count > components[component])
        {
            var borrow = component + 1;
            while (borrow < MonthComponent &&
                   components[borrow] == 0)
            {
                borrow++;
            }
            if (borrow == MonthComponent)
            {
                Clear();
                count = 0;
            }
            else
            {
                for (var index = borrow;
                     index > component;
                     index--)
                {
                    components[index]--;
                    components[index - 1] = unchecked((ushort)(
                        components[index - 1] +
                        UnitScale[index - 1]));
                }
            }
        }
        components[component] = (ushort)(
            components[component] - count);
        Validate();
    }

    public void Validate()
    {
        // The year component cannot carry here: months fold into days
        // on every validation, so the source's party-aging branch is
        // unreachable for the rest time.
        for (var index = 0; index < 6; index++)
        {
            if (components[index] < UnitScale[index])
            {
                continue;
            }
            components[index + 1]++;
            components[index] -= UnitScale[index];
            if (index == HourComponent)
            {
                // SOURCE DEFECT: ValidateClock steps the top-border
                // ornaments whenever any clock's hours carry, so
                // normalizing the rest time advances them without
                // game time passing.
                hourCarried?.Invoke();
            }
        }

        if (components[MonthComponent] > 0)
        {
            components[DayComponent] = unchecked((ushort)(
                components[DayComponent] +
                UnitScale[DayComponent] *
                components[MonthComponent]));
            components[MonthComponent] = 0;
            if (components[DayComponent] > 99)
            {
                components[DayComponent] = 99;
            }
        }
    }

    private static string TwoDigits(ushort value)
    {
        var narrowed = unchecked((byte)value);
        var text = narrowed.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
        if (narrowed < 10)
        {
            text = "0" + text;
        }
        return text[..2];
    }

    private static void EnsureDefined(RestTimeField field)
    {
        if (!Enum.IsDefined(field))
        {
            throw new ArgumentOutOfRangeException(nameof(field));
        }
    }
}
