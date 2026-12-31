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

    /// <summary>CharHlp.PrintBottomLine: a line at the foot of the screen, cleared after a pause.</summary>
    void BottomLine(string text)
    {
    }

    /// <summary>TextRend.PauseOnly: the screen waits the text delay.</summary>
    void Pause()
    {
    }

    /// <summary>CharHlp.ClearMessageWindow: the message rows are cleared.</summary>
    void ClearWindow()
    {
    }

    /// <summary>
    /// cbtmap.pas:ScrollView toward a cell: a view whose middle is more than <paramref name="within"/> cells from it moves, by
    /// <paramref name="delta"/> (255 puts the cell in the middle).
    /// </summary>
    void Focus(int x, int y, byte within = 3, byte delta = 3)
    {
    }

    /// <summary>The points of damage from a spell or an effect; <paramref name="text"/> says them.</summary>
    void DamageTaken(TCreature creature, byte damage, byte elementMask, string text) => NameAnimation(creature, false, text);

    /// <summary>A creature that damage from a spell or an effect took out of play.</summary>
    void GoesDown(TCreature creature, string text) => CreatureMessage(creature, text, false);

    /// <summary>A creature loses the spell it was casting.</summary>
    void SpellLost(TCreature creature, string text) => CreatureMessage(creature, text, true);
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
