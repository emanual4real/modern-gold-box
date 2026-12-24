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

    // gdconsts.pas:729-755.
    public const string LostSpell = "lost a spell";
    public const string TakesPrefix = "takes ";
    public const string PointsDamage = " points of damage";
    public const string OnePointDamage = "takes 1 point of damage ";
    public const string FromFire = "from fire";
    public const string FromCold = "from cold";
    public const string FromElectricity = "from electricity";
    public const string FromAcid = "from acid";
    public const string FromMagic = "from magic";
    public const string Killed = "is killed";
    public const string IsProtected = "is protected";
    public const string ColdResistant = "is cold-resistant";
    public const string FireResistant = "is fire-resistant";
    public const string Shielded = "is shielded";
    public const string FallsAsleep = "falls asleep";
    public const string Invisible = "is invisible";
    public const string Duplicated = "is duplicated";
    public const string Weakened = "is weakened";
    public const string BlindText = "is blind";
    public const string Cursed = "is cursed";
    public const string Blinking = "is blinking";
    public const string HastedText = "is hasted";
    public const string Clumsy = "is clumsy";
    public const string CoveredInFlame = "is covered in flame";
    public const string Friendly = "is friendly";
    public const string Cured = "is cured.";
    public const string Blessed = "is Blessed"; // gdconsts.pas:1556, 1573 isText + effectNames[BLESS]
    public const string Charmed = "is Charmed"; // isText + effectNames[CHARM]
    public const string NotCharmed = "is not Charmed"; // isText + notText + effectNames[CHARM]
    public const string CharmedText = "is charmed";
    public const string Held = "is held";
    public const string Highlighted = "is highlighted";
    public const string Entangled = "is entangled";
    public const string Dancing = "begins to dance wildly";
    public const string SlowedText = "is slowed";
    public const string WantsToKill = "wants to kill ";
    public const string PoisonCollapse = "collapses from poison";
    public const string Dispelled = "is dispelled";
    public const string DrainDeath = "dies from drainning";
    public const string DrainCollapse = "collapses from drainning";
    public const string Disrupted = "is disrupted";
    public const string TurnedToStone = "is turned to stone";
    public const string DropsDead = "drops dead";
    public const string Disintegrates = "disentegrates";
    public const string Slain = "is slain";
    public const string AgeDeath = "dies from age";
    public const string DyingSuffix = ", and is dying";
    public const string GoesDown = "goes down";

    // gdconsts.pas:767-811 (effects).
    public const string Silenced = "is silenced";
    public const string Stunned = "is stunned";
    public const string Confused = "is confused";
    public const string Enraged = "is enraged";
    public const string RunsAway = "runs away";
    public const string Berserk = "goes berserk";
    public const string Terrified = "is terrified";
    public const string BlindedBySmoke = "is blinded by smoke";
    public const string Ages = "ages";
    public const string Healed = "is healed";
    public const string AvoidsIt = "avoids it";
    public const string Coughing = "is coughing";
    public const string LostImage = "lost an image";
    public const string ReflectsSpell = "reflects the spell";
    public const string GainsItem = "gains an item";
    public const string Paralyzed = "is paralyzed";
    public const string FightingSnakes = "is fighting with snakes";
    public const string ResistsDispelEvil = "resists dispel evil";
    public const string EvilStench = "emits an evil stench";
    public const string AffectedName = "Affected";
    public const string IsSlowed = "is Slowed"; // gdconsts.pas:1556 isText + effectNames[SLOWED]
    public const string Zapped = "gets zapped";
    public const string Poisoned = "is poisoned";
    public const string Drained = "gets drained";
    public const string CanSee = "can see";
    public const string RegainsIntellect = "regains intellect";
    public const string Unpoisoned = "is unpoisoned";
    public const string Raised = "is raised";
    public const string Resurrected = "is ressurected";
    public const string Stronger = "is stronger";
    public const string Reduced = "has been reduced";
    public const string EighteenYearsOld = "is now 18 years old";
    public const string Younger = "becomes younger";
    public const string IsAffected = "is affected";
    public const string SmashesFlat = "smashes them flat";
    public const string Teleports = "teleports";
    public const string Gazes = "gazes!";
    public const string Breathes = "breathes ";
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

    /// <summary>TextRend.PauseOnly: the screen waits the text delay.</summary>
    void Pause()
    {
    }
}

/// <summary>What a screen is to show of a message, in order: a creature's message, its flash, or the pause after them.</summary>
/// <param name="Creature">The creature named, or null for a pause.</param>
/// <param name="Text">The message.</param>
/// <param name="Flash">Whether the creature's icon flashes (charhlp.pas:PrintNameStringAnim) as the message shows.</param>
/// <param name="Effect">For a flash: the spell-effect flash (animation slot 22, repeated) or the damage flash (24, once).</param>
/// <param name="Pause">The screen waits the text delay after it.</param>
/// <param name="Sound">The sound command sent as it shows (Music.SendSoundCommand), or 0 for none.</param>
/// <param name="Row">The panel row the creature's name is on (10 for charhlp.pas:PrintCreatureMessage's usual row).</param>
/// <param name="LastRow">The last row of the message's window; a message that is not cleared first shares the panel with the one above it.</param>
/// <param name="Down">The creature has just gone down: its cell shows the falling animation (cbtmap.pas:CreatureDowned 551-561), nothing is written.</param>
/// <param name="DownSize">The icon size the creature had when it went down: its footprint for the falling picture, which the arena no longer holds (cbtmap.pas:562-569 reads it before arenaLoc.size is zeroed at 584).</param>
/// <param name="ClearFirst">Whether the panel from <paramref name="Row"/> down is cleared before the name (Border.ClearBox, charhlp.pas:1011).</param>
public sealed record CombatCue(
    RoundCreature? Creature,
    string Text,
    bool Flash,
    bool Effect,
    bool Pause,
    ushort Sound = 0,
    byte Row = 10,
    byte LastRow = 21,
    bool ClearFirst = true,
    bool Down = false,
    byte DownSize = 0);

/// <summary>The messages of a fight kept as <see cref="CombatCue"/>s for the screen, which shows them after the turn that made them.</summary>
public sealed class CombatCueLog : ICombatMessages
{
    public List<CombatCue> Cues { get; } = [];

    public void CreatureMessage(RoundCreature creature, string text, bool pause) => Cues.Add(new CombatCue(creature, text, false, false, pause));

    public void NameAnimation(RoundCreature creature, bool effect, string text) => Cues.Add(new CombatCue(creature, text, true, effect, false));

    public void SpellLine(string text) => Cues.Add(new CombatCue(null, text, false, false, false));

    public void Pause() => Cues.Add(new CombatCue(null, string.Empty, false, false, true));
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
