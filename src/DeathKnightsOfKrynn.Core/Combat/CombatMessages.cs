namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The texts of GDConsts that the combat rules print.</summary>
public static class CombatMessageText
{
    public const string Unaffected = "is unaffected";
    public const string Affected = "is affected";
    public const string CastsSpell = "casts a spell";
    public const string FullyHealed = "is fully healed";
    public const string PartiallyHealed = "is partially healed";
    public const string SpellLabel = "Spell:";
}

/// <summary>
/// The message service the screens fill in: charhlp.pas:PrintCreatureMessage (1009) and PrintNameStringAnim (1266). The rules say what
/// is printed; the screen decides where, and waits for a key.
/// </summary>
public interface ICombatMessages
{
    /// <summary>PrintCreatureMessage: the creature's name and a message, with a pause when asked.</summary>
    void CreatureMessage(RoundCreature creature, string text, bool pause);

    /// <summary>PrintNameStringAnim: the creature's name and a message; <paramref name="effect"/> animates the creature too.</summary>
    void NameAnimation(RoundCreature creature, bool effect, string text);

    /// <summary>The bottom line of a cast in combat ("Spell:" and the spell name).</summary>
    void SpellLine(string text);
}

/// <summary>The messages with nobody to read them (tests, and the rules before a screen is attached).</summary>
public sealed class NullCombatMessages : ICombatMessages
{
    public static readonly NullCombatMessages Instance = new();

    public void CreatureMessage(RoundCreature creature, string text, bool pause)
    {
    }

    public void NameAnimation(RoundCreature creature, bool effect, string text)
    {
    }

    public void SpellLine(string text)
    {
    }
}

public static class CombatMessageRules
{
    /// <summary>charhlp.pas:AnnounceHealStatus (1353): "is fully healed" at full hit points, else "is partially healed".</summary>
    // Unimplemented: the redraw of the party roster outside combat.
    public static void AnnounceHealStatus(ICombatMessages messages, RoundCreature creature)
    {
        var hp = creature.Character.HitPoints;
        messages.CreatureMessage(
            creature, hp.Current == hp.Maximum ? CombatMessageText.FullyHealed : CombatMessageText.PartiallyHealed, true);
    }

    /// <summary>
    /// magic.pas:PrintCastSpellMsg (2810) in combat: "casts a spell", then "Spell:" and the spell name on the bottom line.
    /// </summary>
    // Unimplemented: outside combat the source prints the name, the source text and the spell name, then pauses; the screen does that.
    public static void PrintCastSpellMessage(ICombatMessages messages, RoundCreature caster, string spellName)
    {
        messages.CreatureMessage(caster, CombatMessageText.CastsSpell, false);
        messages.SpellLine($"{CombatMessageText.SpellLabel} {spellName}");
    }
}
