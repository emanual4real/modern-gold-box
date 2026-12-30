using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>What the shared effect handlers read and change of a creature, beyond what the engine itself needs.</summary>
public interface IGoldBoxEffectSubject : IEffectSubject
{
    /// <summary>An elf of full blood, whom some touches leave alone.</summary>
    bool IsElf { get; }

    /// <summary>A monster rather than a character of a player's race.</summary>
    bool IsMonster { get; }

    /// <summary>The alignment, 0 to 8; 2, 5 and 8 are the evil ones.</summary>
    int Alignment { get; }

    /// <summary>The kind of creature (CoK <c>charType</c>, DKK <c>typeFlags</c>).</summary>
    byte TypeFlags { get; }

    /// <summary>What attacks do not work on it (CoK <c>targetFlags</c>, DKK <c>immunityFlags</c>).</summary>
    byte ImmunityFlags { get; }

    /// <summary>The npc byte: 0 to $7F the player's, $B3 a member the computer plays for now, $B2 an npc under an effect.</summary>
    byte Npc { get; set; }

    /// <summary>The computer plays it.</summary>
    bool QuickFight { get; set; }

    ushort Age { get; set; }

    /// <summary>GDVars.agePassFlag, kept on the creature that aged; <see cref="AgingDeaths"/> runs after the next fight.</summary>
    bool AgedSinceFight { get; set; }

    int HighestLevel { get; }

    /// <summary>Empties the memorized slots still waiting for rest (bit 7 of the source's byte).</summary>
    void ForgetPendingSpells();

    /// <summary>The levels as a ranger.</summary>
    int RangerLevel { get; }

    /// <summary>The current Constitution score.</summary>
    byte Constitution { get; }

    /// <summary>The front armor class as shown: a lower one is better. The sources store 60 less it.</summary>
    int FrontArmorClass { get; set; }

    /// <summary>The rear armor class as shown.</summary>
    int RearArmorClass { get; set; }

    byte BaseThac0 { get; }

    byte AdjustedThac0 { get; set; }

    /// <summary>CharHlp.StrToHitAdjust.</summary>
    int StrengthToHitAdjustment { get; }

    /// <summary>CharHlp.StrDamageAdjust.</summary>
    int StrengthDamageAdjustment { get; }
}
