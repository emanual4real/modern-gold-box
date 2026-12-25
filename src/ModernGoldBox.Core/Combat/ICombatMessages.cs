namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The message service the screens fill in: charhlp.pas PrintCreatureMessage and PrintNameStringAnim (CoK and DKK). The rules say
/// what is printed; the screen decides where, and waits for a key.
/// </summary>
public interface ICombatMessages<in TCreature>
    where TCreature : CombatCreature
{
    /// <summary>PrintCreatureMessage: the creature's name and a message, with a pause when asked.</summary>
    void CreatureMessage(TCreature creature, string text, bool pause);

    /// <summary>PrintNameStringAnim: the creature's name and a message; <paramref name="effect"/> animates the creature too.</summary>
    void NameAnimation(TCreature creature, bool effect, string text);

    /// <summary>The bottom line of a cast in combat ("Spell:" and the spell name).</summary>
    void SpellLine(string text);

    /// <summary>TextRend.PauseOnly: the screen waits the text delay.</summary>
    void Pause()
    {
    }
}

/// <summary>The messages with nobody to read them (tests, and the rules before a screen is attached).</summary>
public sealed class NullCombatMessages<TCreature> : ICombatMessages<TCreature>
    where TCreature : CombatCreature
{
    public static readonly NullCombatMessages<TCreature> Instance = new();

    public void CreatureMessage(TCreature creature, string text, bool pause)
    {
    }

    public void NameAnimation(TCreature creature, bool effect, string text)
    {
    }

    public void SpellLine(string text)
    {
    }
}
