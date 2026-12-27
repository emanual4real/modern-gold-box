using ModernGoldBox.Presentation;

namespace Krynn.Presentation;

/// <summary>The lists a Krynn game's Create New Character asks, in order.</summary>
public enum KrynnCreationChoice
{
    Race,
    Gender,
    Class,
    Deity,
    Alignment,
}

/// <summary>The headings of those lists, for the shared <see cref="CharacterCreationScreen"/>.</summary>
// DECIDED (user, 2026-12-27): DKK's words for both games, its "Pick Diety" spelled out (CoK: "Pick God").
public static class KrynnCreationLists
{
    public const string PickRace = "Pick Race";
    public const string PickGender = "Pick Gender";
    public const string PickClass = "Pick Class";
    public const string PickDeity = "Pick Deity";
    public const string PickAlignment = "Pick Alignment";

    private static readonly string[] Headings = [PickRace, PickGender, PickClass, PickDeity, PickAlignment];

    /// <summary>The list of one step, or null past the last.</summary>
    public static CreationList? At(int step, Func<KrynnCreationChoice, IReadOnlyList<string>> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return step >= 0 && step < Headings.Length ? new CreationList(Headings[step], choices((KrynnCreationChoice)step)) : null;
    }
}
