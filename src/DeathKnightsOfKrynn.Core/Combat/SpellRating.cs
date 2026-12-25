using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>DKK's fight as the shared computer spell rules see it (<see cref="ComputerSpells"/>), and those rules applied to it.</summary>
/// <param name="finder">Finds the creatures in range (pathing.pas:BuildTargetList, charhlp.pas:CountTargets, cbtacts.pas:AcquireTarget).</param>
/// <param name="spellRange">magic.pas:CalcSpellRange for the creature that is casting (GDVars.currentCharacter).</param>
/// <param name="current">GDVars.currentCharacter.</param>
// Unimplemented: effect 91 (the yell target) that CountTargets lets swap a target to the front (see TargetFinder).
public sealed class SpellRating(TargetFinder finder, Func<byte, byte> spellRange, Func<RoundCreature?> current)
    : IComputerSpellHost<RoundCreature>
{
    /// <summary>cbtacts.pas:FindCureTarget, for Cure Light Wounds (decision CB-8f).</summary>
    public Func<RoundCreature, RoundCreature?> Cure { get; init; } = _ => null;

    public ComputerSpell Spell(byte spell)
    {
        var row = SpellTable.Get(spell) ?? default;
        return new(row.Level, row.Targeting, row.EffectId, row.Hostile != 0, row.AiPriority, row.CombatOk != 0);
    }

    public byte SpellRange(RoundCreature caster, byte spell) => spellRange(spell);

    public int CountEnemies(RoundCreature creature, int range) => finder.CountTargets(creature, range, false);

    public IReadOnlyList<RoundCreature> TargetList(RoundCreature seeker, int range) =>
        [.. finder.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    public bool AcquireTarget(RoundCreature caster, byte range, bool allies) =>
        finder.AcquireTarget(caster, range, false, true, allies);

    public RoundCreature? CureTarget(RoundCreature caster) => Cure(caster);

    public IEnumerable<RoundCreature> AreaCandidates => finder.Creatures.Where(creature => creature.Character.Enabled);

    public (int X, int Y) Cell(RoundCreature creature) => (creature.X, creature.Y);

    public bool Reaches((int X, int Y) from, (int X, int Y) to, byte range)
    {
        var arena = finder.Arena;
        return GridLineWalker.Walk(
            new(from.X, from.Y), new(to.X, to.Y), range, arena.Terrain(from.X, from.Y).Clearance,
            point => point.X is < 0 or >= CombatArena.Width || point.Y is < 0 or >= CombatArena.Height
                ? null
                : arena.Terrain(point.X, point.Y).Blocking).Reached;
    }

    /// <summary>cbtacts.pas:RateSpellTarget.</summary>
    public sbyte RateSpellTarget(RoundCreature candidate, byte spellId, byte team) =>
        ComputerSpells.RateTarget(this, current(), candidate, spellId, (ModernGoldBox.Core.Combat.CombatSide)team);

    /// <summary>cbtacts.pas:RateSpell.</summary>
    public byte RateSpell(RoundCreature character, byte spellId) => ComputerSpells.Rate(this, character, spellId);

    /// <summary>cbtacts.pas:SelectSpellTarget's PickSpellTarget.</summary>
    public RoundCreature? PickSpellTarget(RoundCreature caster, byte spellId) => ComputerSpells.PickTarget(this, caster, spellId);
}
