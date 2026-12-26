using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// What the effect engine reads and changes of a creature. A game's creature type implements it over its own character, so the engine
/// names no character type.
/// </summary>
public interface IEffectSubject
{
    /// <summary>The creature's effects in list order. The engine puts a new list in place of the old one, so a caller may walk it.</summary>
    IReadOnlyList<Effect> Effects { get; set; }

    /// <summary>Its magic resistance in percent (CoK <c>magicResistance</c>, DKK <c>spellResistance</c>).</summary>
    byte SpellResistance { get; }

    CreatureStatus Status { get; set; }

    /// <summary>It can act (CoK <c>inPlay</c>, DKK <c>enabled</c>).</summary>
    bool InPlay { get; set; }

    byte HitPoints { get; set; }

    byte MaximumHitPoints { get; }

    /// <summary>
    /// Undead, golems and the like, which only "go down": bit $08 of CoK's <c>targetFlags</c> and DKK's <c>immunityFlags</c>.
    /// </summary>
    bool OnlyGoesDown { get; }

    /// <summary>A party member raised from the dead that the computer plays (npc $B3).</summary>
    bool IsAnimatedMember { get; }
}

/// <summary>What the effect engine asks of the rest of the game.</summary>
public interface IEffectHost<TCreature>
    where TCreature : CombatCreature, IEffectSubject
{
    /// <summary>
    /// The creatures of the party's list, which an aura may be carried by. In a fight the list holds every creature, monsters
    /// too (CoK fxengine.pas:318-337, DKK fxengine.pas:282-301 walk partyHead).
    /// </summary>
    IEnumerable<TCreature> Party { get; }

    /// <summary>CharHlp.GetCasterLevel(spell) for the current character.</summary>
    byte CasterLevel(byte spell);

    /// <summary>Whether the creature is within <paramref name="range"/> cells of the carrier (Pathing.BuildTargetList).</summary>
    bool InRange(TCreature carrier, byte range, TCreature creature);

    /// <summary>CharHlp.RemoveSpell(creature, spell): the creature loses the memorized spell it was casting.</summary>
    void RemoveSpell(TCreature creature, byte spell);

    /// <summary>CharHlp.EndActions(creature).</summary>
    void EndActions(TCreature creature);

    /// <summary>CharHlp.InflictDamage(creature, damage): takes the hit points off, and in a fight the team count and the initiative.</summary>
    void InflictDamage(TCreature creature, byte damage);

    /// <summary>CbtMap.CreatureDowned(creature): takes a creature that went down out of the arena. It prints nothing.</summary>
    void CreatureDowned(TCreature creature);
}
