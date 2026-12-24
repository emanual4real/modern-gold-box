namespace ModernGoldBox.Core.Characters;

/// <summary>
/// What a party list shows of a character (charhlp.pas:DisplayParty, DisplayCreatureName, PrintArmorClass, PrintHitPoints): a game's
/// character type implements it, or a small adapter does, so the shared party screens never name the type.
/// </summary>
public interface IPartyMember
{
    string Name { get; }

    /// <summary>False when the character cannot act (the name shows in light red).</summary>
    bool InPlay { get; }

    /// <summary>A level can be trained (the name shows in light magenta).</summary>
    bool ReadyToTrain { get; }

    /// <summary>The member fights on the enemy side (the name shows in yellow during combat).</summary>
    bool IsOpponent { get; }

    int CurrentHitPoints { get; }

    int MaximumHitPoints { get; }

    /// <summary>The armor class the list shows (lower is better; below zero shows a minus sign).</summary>
    int ArmorClass { get; }
}
