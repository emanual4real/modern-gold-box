using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The shared casting in combat (<see cref="ModernGoldBox.Core.Combat.Spells.CombatSpellActions{T}"/>) with DKK's spell table and characters.</summary>
/// <param name="engine">The effect engine (the spell targets, the aimed cell, the caster).</param>
/// <param name="caster">The spell handlers and CastSpell.</param>
/// <param name="rating">How the computer judges targets.</param>
/// <param name="finder">Finds targets and runs the aim.</param>
/// <param name="shapes">The creatures around a cell.</param>
/// <param name="random">The random numbers.</param>
public sealed class CombatSpellActions(
    EffectEngine engine, SpellCaster caster, SpellRating rating, TargetFinder finder, SpellShapes shapes, IRandom random)
    : ModernGoldBox.Core.Combat.Spells.CombatSpellActions<RoundCreature>(engine, caster, shapes)
{
    /// <summary>How the computer judges targets (cbtacts.pas:RateSpell).</summary>
    public SpellRating Rating => rating;

    /// <summary>Finds targets and runs the aim.</summary>
    public TargetFinder Finder => finder;

    protected override IEnumerable<RoundCreature> AllCreatures => engine.Services.Creatures;

    protected override byte Targeting(byte spell) => (SpellTable.Get(spell) ?? default).Targeting;

    protected override bool UsableInCombat(byte spell) => (SpellTable.Get(spell) ?? default).CombatOk != 0;

    protected override byte CastingTime(byte spell) => (SpellTable.Get(spell) ?? default).CastingTime;

    protected override RoundCreature? PickSpellTarget(RoundCreature creature, byte spell) => rating.PickSpellTarget(creature, spell);

    protected override (int X, int Y)? AimArea(RoundCreature creature, byte spell) =>
        ComputerSpells.AimArea(rating, creature, spell, caster.InDungeon, random) is { } cell ? (cell.X, cell.Y) : null;

    protected override void SpendSpell(RoundCreature creature, byte spell) => CharacterRules.RemoveSpell(creature.Character, spell);

    protected override void NoteAllyAttacked() => engine.Combat.AttackedAlly = true;
}
