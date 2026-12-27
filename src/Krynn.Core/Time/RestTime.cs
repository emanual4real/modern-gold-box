using ModernGoldBox.Core.Camp;

namespace Krynn.Core.Time;

/// <summary>
/// GDVars.restTime, which both games keep and change the same way (<see cref="RestTimeRules"/>): the camp's Rest menu edits it, and the rest
/// counts it down.
/// </summary>
/// <param name="hourCarried">Runs for each carry out of the hours, where the clock's moons step.</param>
public sealed class RestTime(Action? hourCarried = null) : ICampRestTime
{
    /// <summary>The seven components, tenths of minutes up to years (<see cref="RestTimeRules"/>'s indexes).</summary>
    public ushort[] Components { get; } = new ushort[RestTimeRules.Components];

    public int Days => Components[RestTimeRules.Days];

    public int Hours => Components[RestTimeRules.Hours];

    public int Minutes => 10 * Components[RestTimeRules.TenMinutes] + Components[RestTimeRules.Minutes];

    public bool IsZero => RestTimeRules.IsZero(Components);

    public string DaysText => RestTimeRules.TwoDigitStr(Components[RestTimeRules.Days]);

    public string HoursText => RestTimeRules.TwoDigitStr(Components[RestTimeRules.Hours]);

    public string MinutesText => RestTimeRules.TwoDigitStr(unchecked((ushort)Minutes));

    /// <summary>A copy of the components, for <see cref="Restore"/>.</summary>
    public IReadOnlyList<ushort> Snapshot() => [.. Components];

    public void Restore(IReadOnlyList<ushort> snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Count != Components.Length)
        {
            throw new ArgumentException("A rest time requires seven components.", nameof(snapshot));
        }

        for (var index = 0; index < Components.Length; index++)
        {
            Components[index] = snapshot[index];
        }
    }

    public void Clear() => Array.Clear(Components);

    public void SetHoursAndMinutes(int minutes)
    {
        if (minutes is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes));
        }

        Components[RestTimeRules.Hours] = (ushort)(minutes / 60);
        Components[RestTimeRules.TenMinutes] = (ushort)(minutes % 60 / 10);
        Components[RestTimeRules.Minutes] = (ushort)(minutes % 10);
    }

    // gametime.pas:CampRestMenu's Add.
    public void Add(CampRestField field)
    {
        var component = Component(field);
        var step = field == CampRestField.Minutes ? 5 : 1;
        Components[component] = unchecked((ushort)(Components[component] + step));
        Validate();
    }

    // gametime.pas:CampRestMenu's Subtract.
    public void Subtract(CampRestField field)
    {
        Decrement(field == CampRestField.Minutes ? 5 : 1, Component(field));
        Validate();
    }

    /// <summary>DecrementRestTime: takes <paramref name="count"/> off a component, borrowing from the larger ones.</summary>
    public void Decrement(int count, int component)
    {
        if (count is < 0 or > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        if (component is < RestTimeRules.Minutes or > RestTimeRules.Days)
        {
            throw new ArgumentOutOfRangeException(nameof(component));
        }

        RestTimeRules.Decrement(Components, (byte)count, component, hourCarried);
    }

    // The year component cannot carry here: months fold into days on every validation, so the source's party-aging branch is
    // unreachable for the rest time.
    // SOURCE DEFECT: ValidateClock steps the top-border ornaments whenever any clock's hours carry, so normalizing the rest time
    // advances them without game time passing.
    public void Validate() => RestTimeRules.Normalize(Components, hourCarried);

    // The minutes field of the menu is the ones digit, which carries into the tens (gametime.pas: restTime[1]).
    private static int Component(CampRestField field) => field switch
    {
        CampRestField.Days => RestTimeRules.Days,
        CampRestField.Hours => RestTimeRules.Hours,
        CampRestField.Minutes => RestTimeRules.Minutes,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };
}
