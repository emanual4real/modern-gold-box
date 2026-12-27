namespace ModernGoldBox.Core.Camp;

/// <summary>The part of the rest time the camp's Rest menu changes: its minutes, hours or days (gametime.pas:CampRestMenu's selected field).</summary>
public enum CampRestField
{
    Minutes,
    Hours,
    Days,
}

/// <summary>The rest time the Rest menu shows and edits; each game keeps the time and its limits (gametime.pas:ValidateRestTime, DecrementRestTime).</summary>
public interface ICampRestTime
{
    string DaysText { get; }

    string HoursText { get; }

    string MinutesText { get; }

    /// <summary>Adds one day or hour, or five minutes, and keeps the time valid.</summary>
    void Add(CampRestField field);

    /// <summary>Takes one day or hour, or five minutes, off.</summary>
    void Subtract(CampRestField field);
}
