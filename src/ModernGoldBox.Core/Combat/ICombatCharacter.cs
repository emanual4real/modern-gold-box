namespace ModernGoldBox.Core.Combat;

/// <summary>
/// What shared combat rules may ask of a creature's character without naming a game's character type. A game's
/// character type implements it, or a small adapter does. It grows slice by slice, only as shared rules need it.
/// </summary>
public interface ICombatCharacter
{
    string Name { get; }

    /// <summary>It can act: CoK <c>inPlay</c>, DKK <c>enabled</c>.</summary>
    bool InPlay { get; }

    int CurrentHitPoints { get; }

    int MaximumHitPoints { get; }
}
