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

    ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

    int CurrentHitPoints { get; }

    int MaximumHitPoints { get; }

    /// <summary>The current dexterity score.</summary>
    byte Dexterity { get; }

    /// <summary>The second attack form's rate, in half attacks (CoK <c>attacks2</c>, DKK <c>attackRate2</c>).</summary>
    byte SecondaryAttackRate { get; }

    /// <summary>The level that sets how many level-0 enemies a sweep may strike (CoK <c>attackLevel</c>).</summary>
    byte AttackLevel { get; }

    /// <summary>The size of its icon: bits 0 to 2 the width, bit 7 a separate flag of large creatures.</summary>
    byte IconDimensions { get; }
}
