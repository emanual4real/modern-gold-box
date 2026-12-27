namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The texts of GDConsts that the combat rules print.</summary>
public static class CombatMessageText
{
    public const string Unaffected = Krynn.Core.Combat.Spells.SpellTexts.Unaffected;
    public const string Affected = "is affected";
    public const string CastsSpell = "casts a spell";
    public const string FullyHealed = Krynn.Core.Combat.Spells.SpellTexts.FullyHealed;
    public const string PartiallyHealed = Krynn.Core.Combat.Spells.SpellTexts.PartiallyHealed;
    public const string SpellLabel = "Spell:";

    // gdconsts.pas:729-755.
    public const string LostSpell = "lost a spell";

    // gdconsts.pas:1019, 1021 and 1055. The source's panic text starts with a space, which the message's own line does not need.
    public const string Panics = "flees in panic";
    public const string ForcedToFlee = "is forced to flee";
    public const string Guarding = "guarding";
    public const string StartsCoughing = "starts to cough";
    public const string ChokesFromNausea = "chokes and gags from nausea";
    public const string TakesPrefix = "takes ";
    public const string PointsDamage = " points of damage";
    public const string OnePointDamage = "takes 1 point of damage ";
    public const string FromFire = "from fire";
    public const string FromCold = "from cold";
    public const string FromElectricity = "from electricity";
    public const string FromAcid = "from acid";
    public const string FromMagic = "from magic";
    public const string Killed = "is killed";
    public const string IsProtected = Krynn.Core.Combat.Spells.SpellTexts.IsProtected;
    public const string ColdResistant = Krynn.Core.Combat.Spells.SpellTexts.ColdResistant;
    public const string FireResistant = Krynn.Core.Combat.Spells.SpellTexts.FireResistant;
    public const string Shielded = Krynn.Core.Combat.Spells.SpellTexts.Shielded;
    public const string FallsAsleep = Krynn.Core.Combat.Spells.SpellTexts.FallsAsleep;
    public const string Invisible = Krynn.Core.Combat.Spells.SpellTexts.Invisible;
    public const string Duplicated = Krynn.Core.Combat.Spells.SpellTexts.Duplicated;
    public const string Weakened = Krynn.Core.Combat.Spells.SpellTexts.Weakened;
    public const string BlindText = Krynn.Core.Combat.Spells.SpellTexts.BlindText;
    public const string Cursed = Krynn.Core.Combat.Spells.SpellTexts.Cursed;
    public const string Blinking = Krynn.Core.Combat.Spells.SpellTexts.Blinking;
    public const string HastedText = Krynn.Core.Combat.Spells.SpellTexts.HastedText;
    public const string Clumsy = Krynn.Core.Combat.Spells.SpellTexts.Clumsy;
    public const string CoveredInFlame = Krynn.Core.Combat.Spells.SpellTexts.CoveredInFlame;
    public const string Friendly = Krynn.Core.Combat.Spells.SpellTexts.Friendly;
    public const string Cured = "is cured.";
    public const string Blessed = Krynn.Core.Combat.Spells.SpellTexts.Blessed; // gdconsts.pas:1556, 1573 isText + effectNames[BLESS]
    public const string Charmed = "is Charmed"; // isText + effectNames[CHARM]
    public const string NotCharmed = "is not Charmed"; // isText + notText + effectNames[CHARM]
    public const string CharmedText = Krynn.Core.Combat.Spells.SpellTexts.CharmedText;
    public const string Held = Krynn.Core.Combat.Spells.SpellTexts.Held;
    public const string Highlighted = Krynn.Core.Combat.Spells.SpellTexts.Highlighted;
    public const string Entangled = Krynn.Core.Combat.Spells.SpellTexts.Entangled;
    public const string Dancing = Krynn.Core.Combat.Spells.SpellTexts.Dancing;
    public const string SlowedText = Krynn.Core.Combat.Spells.SpellTexts.SlowedText;
    public const string WantsToKill = "wants to kill ";
    public const string PoisonCollapse = "collapses from poison";
    public const string Dispelled = "is dispelled";
    public const string DrainDeath = "dies from drainning";
    public const string DrainCollapse = "collapses from drainning";
    public const string Disrupted = "is disrupted";
    public const string TurnedToStone = Krynn.Core.Combat.Spells.SpellTexts.TurnedToStone;
    public const string DropsDead = Krynn.Core.Combat.Spells.SpellTexts.DropsDead;
    public const string Disintegrates = Krynn.Core.Combat.Spells.SpellTexts.Disintegrates;
    public const string Slain = Krynn.Core.Combat.Spells.SpellTexts.Slain;
    public const string AgeDeath = "dies from age";
    public const string DyingSuffix = ", and is dying";
    public const string GoesDown = "goes down";

    // gdconsts.pas:767-811 (effects).
    public const string Silenced = Krynn.Core.Combat.Spells.SpellTexts.Silenced;
    public const string Stunned = Krynn.Core.Combat.Spells.SpellTexts.Stunned;
    public const string Confused = Krynn.Core.Combat.Spells.SpellTexts.Confused;
    public const string Enraged = "is enraged";
    public const string RunsAway = Krynn.Core.Combat.Spells.SpellTexts.RunsAway;
    public const string Berserk = "goes berserk";
    public const string Terrified = "is terrified";
    public const string BlindedBySmoke = "is blinded by smoke";
    public const string Ages = "ages";
    public const string Healed = Krynn.Core.Combat.Spells.SpellTexts.Healed;
    public const string AvoidsIt = "avoids it";
    public const string Coughing = "is coughing";
    public const string LostImage = "lost an image";
    public const string ReflectsSpell = "reflects the spell";
    public const string GainsItem = "gains an item";
    public const string Paralyzed = Krynn.Core.Combat.Spells.SpellTexts.Paralyzed;
    public const string FightingSnakes = "is fighting with snakes";
    public const string EvilStench = "emits an evil stench";
    public const string AffectedName = "Affected";
    public const string IsSlowed = "is Slowed"; // gdconsts.pas:1556 isText + effectNames[SLOWED]
    public const string Zapped = "gets zapped";
    public const string Poisoned = "is poisoned";
    public const string Drained = "gets drained";
    public const string CanSee = Krynn.Core.Combat.Spells.SpellTexts.CanSee;
    public const string RegainsIntellect = Krynn.Core.Combat.Spells.SpellTexts.RegainsIntellect;
    public const string Unpoisoned = Krynn.Core.Combat.Spells.SpellTexts.Unpoisoned;
    public const string Raised = Krynn.Core.Combat.Spells.SpellTexts.Raised;
    public const string Resurrected = Krynn.Core.Combat.Spells.SpellTexts.Resurrected;
    public const string Stronger = Krynn.Core.Combat.Spells.SpellTexts.Stronger;
    public const string Reduced = Krynn.Core.Combat.Spells.SpellTexts.Reduced;
    public const string EighteenYearsOld = Krynn.Core.Combat.Spells.SpellTexts.EighteenYearsOld;
    public const string Younger = Krynn.Core.Combat.Spells.SpellTexts.Younger;
    public const string IsAffected = Krynn.Core.Combat.Spells.SpellTexts.IsAffected;
    public const string SmashesFlat = Krynn.Core.Combat.Spells.SpellTexts.SmashesFlat;
    public const string Teleports = Krynn.Core.Combat.Spells.SpellTexts.Teleports;
    public const string CreatesNoxiousCloud = Krynn.Core.Combat.Spells.SpellTexts.CreatesNoxiousCloud;
    public const string Gazes = "gazes!";
    public const string Breathes = "breathes ";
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
        // magic.pas:2813 passes pause True: the line is held for the text delay, or a spell with nothing more to show would not be seen.
        messages.CreatureMessage(caster, CombatMessageText.CastsSpell, true);
        messages.SpellLine($"{CombatMessageText.SpellLabel} {spellName}");
    }
}
