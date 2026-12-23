namespace ModernGoldBox.Core.Characters;

/// <summary>A part of a character that is changed in place and copied on request (<see cref="Clone"/>).</summary>
public interface ICharacterPart<T> where T : class
{
    /// <summary>A copy that shares nothing changeable with the original.</summary>
    T Clone();
}

public static class CharacterPartExtensions
{
    /// <summary>A copy of the part with the edit applied, for a value built from another and not written back to the same place.</summary>
    public static T With<T>(this T part, Action<T> edit) where T : class, ICharacterPart<T>
    {
        var copy = part.Clone();
        edit(copy);
        return copy;
    }
}
