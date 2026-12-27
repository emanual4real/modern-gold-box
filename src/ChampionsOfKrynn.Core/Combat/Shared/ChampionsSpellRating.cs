using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// A CoK fight as the shared computer spell rules see it (<see cref="ComputerSpells"/>): a spell is judged and aimed with DKK's
/// rules over CoK's spell table (decisions CB-8b to CB-8e).
/// </summary>
public sealed class ChampionsSpellRating(ChampionsFight fight) : IComputerSpellHost<CombatantState>
{
    public ComputerSpell Spell(byte spell) => ChampionsFight.Definition(spell) is { } row
        ? new(row.Level, row.Area, (byte)row.Effect, row.Offensive != 0, row.AiPriority, row.CombatOk != 0)
        : default;

    public byte SpellRange(CombatantState caster, byte spell) => ChampionsFight.Definition(spell) is { } row
        ? (byte)MagicSpellRules.CalculateSpellRange(
            caster.Character, row, castByItem: fight.Effects.State.UsingItem, moon: fight.RobeMoon)
        : (byte)0;

    public int CountEnemies(CombatantState creature, int range) => fight.Targets.CountTargets(creature, range, false);

    public IReadOnlyList<CombatantState> TargetList(CombatantState seeker, int range) =>
        [.. fight.Targets.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    public bool AcquireTarget(CombatantState caster, byte range, bool allies) =>
        fight.Targets.AcquireTarget(caster, range, false, true, allies);

    public CombatantState? CureTarget(CombatantState caster) => fight.Map.FindCureTarget(caster, fight.State.Downed);

    public IEnumerable<CombatantState> AreaCandidates => fight.Creatures.Where(creature => creature.Character.InPlay);

    public (int X, int Y) Cell(CombatantState creature) => (creature.X, creature.Y);

    public bool Reaches((int X, int Y) from, (int X, int Y) to, byte range)
    {
        var arena = fight.State.Arena;
        return GridLineWalker.Walk(
            new(from.X, from.Y), new(to.X, to.Y), range, arena.Terrain(from.X, from.Y).Clearance,
            point => CombatArenaGrid.IsOnArena(point.X, point.Y) ? arena.Terrain(point.X, point.Y).Blocking : null).Reached;
    }
}
