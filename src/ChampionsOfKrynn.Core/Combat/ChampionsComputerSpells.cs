using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// CoK's fight as the shared computer spell rules see it (<see cref="ComputerSpells"/>). A spell is judged and aimed with DKK's rules
/// over CoK's own spell table (decisions CB-8b to CB-8e).
/// </summary>
/// <param name="castByItem">The range is the one of a spell cast through an item.</param>
public sealed class ChampionsComputerSpells(CombatSession session, IRandom random, bool castByItem = false)
    : IComputerSpellHost<CombatantState>
{
    private const int MemorizedSlots = 58;

    public ComputerSpell Spell(byte spell) => KnownSpellDefinitions.Find(new SpellId((SpellKind)spell)) is { } row
        ? new(row.Level, row.Area, (byte)row.Effect, row.Offensive != 0, row.AiPriority, row.CombatOk != 0)
        : default;

    public byte SpellRange(CombatantState caster, byte spell) =>
        KnownSpellDefinitions.Find(new SpellId((SpellKind)spell)) is { } row
            ? (byte)MagicSpellRules.CalculateSpellRange(caster.Character, row, castByItem: castByItem, moon: session.RobeMoon)
            : (byte)0;

    public int CountEnemies(CombatantState creature, int range) =>
        TargetList(creature, range).Count(other => other.Side != creature.Side);

    public IReadOnlyList<CombatantState> TargetList(CombatantState seeker, int range) =>
    [
        .. session.CollectSpellTargets(seeker.Position, CombatSession.GetIconSize(seeker), range)
            .Select(entry => entry.Target)
            .Where(target => target.IsInPlay),
    ];

    // Port guard: CombatSpellCommand checks each pick's line of sight, which AcquireTarget's range scan does not; a pick it would refuse
    // counts as none.
    public bool AcquireTarget(CombatantState caster, byte range, bool allies) =>
        new CombatTargetAcquisitionService(random).Acquire(session, caster, range, relaxed: false, forceNew: true, allies: allies)
        && caster.TargetId is { } target
        && (target == caster.Character.Identity.Id
            || session.WalkLine(caster.Character.Identity.Id, session.GetCombatant(target).Position, range).Reached);

    public CombatantState? CureTarget(CombatantState caster) => FindCureTarget(session, caster);

    public IEnumerable<CombatantState> AreaCandidates => session.Combatants.Where(combatant => combatant.IsInPlay);

    public (int X, int Y) Cell(CombatantState creature) => (creature.Position.X, creature.Position.Y);

    public bool Reaches((int X, int Y) from, (int X, int Y) to, byte range) =>
        session.WalkLine(new CombatPosition(from.X, from.Y), new CombatPosition(to.X, to.Y), range).Reached;

    /// <summary>The cell the computer casts an area spell at, or null when none is worth it: cbtacts.pas:AimAreaSpell (DKK).</summary>
    public CombatPosition? AimArea(CombatantState caster, SpellId spell) =>
        ComputerSpells.AimArea(this, caster, (byte)spell.Kind, session.View3D, random) is { } cell
            ? new CombatPosition(cell.X, cell.Y)
            : null;

    /// <summary>The spell the computer would try for this caster, or 0: combatai.pas:PickCastableSpell.</summary>
    public byte Pick(CombatantState caster, Func<SpellId, bool>? canCast = null)
    {
        ArgumentNullException.ThrowIfNull(caster);
        var slots = caster.Character.Spells.Memorized
            .Take(MemorizedSlots)
            .Select(entry => entry is null ? (byte)0 : (byte)((byte)entry.Spell.Kind | (entry.Pending ? 0x80 : 0)))
            .ToArray();
        return ComputerSpells.Pick(
            slots,
            Spell,
            spell => (canCast?.Invoke(new SpellId((SpellKind)spell)) ?? true) && ComputerSpells.WorthCasting(this, caster, spell));
    }

    /// <summary>
    /// cbtacts.pas:1001-1047 FindCureTarget: scans the eight cells around
    /// the caster's upper-left cell, then that cell (gdconsts.pas
    /// dirDeltaX/dirDeltaY, directions 0 to 8). A wounded same-side
    /// creature there becomes the pick when its hit points are the
    /// lowest so far, or when it is the caster below half its maximum.
    /// On an empty corpse cell, the last body there that is not dead,
    /// stoned or gone is remembered. The body is preferred unless the
    /// best creature is below 8 hit points.
    /// </summary>
    public static CombatantState? FindCureTarget(
        CombatSession session,
        CombatantState caster)
    {
        ReadOnlySpan<int> deltaX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
        ReadOnlySpan<int> deltaY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];
        CombatantState? best = null;
        CombatantState? body = null;
        var lowestHitPoints = 255;
        for (var direction = 0; direction <= 8; direction++)
        {
            var x = caster.Position.X + deltaX[direction];
            var y = caster.Position.Y + deltaY[direction];
            if (x is < 0 or > CombatPosition.MaximumX ||
                y is < 0 or > CombatPosition.MaximumY)
            {
                continue;
            }
            var cell = new CombatPosition(x, y);
            if (session.GetInPlayAt(cell) is { } target)
            {
                var character = target.Character;
                if (target.Side == caster.Side &&
                    character.CurrentHitPoints <
                        character.MaximumHitPoints &&
                    (character.CurrentHitPoints < lowestHitPoints ||
                     ReferenceEquals(target, caster) &&
                     character.CurrentHitPoints <
                        character.MaximumHitPoints / 2))
                {
                    best = target;
                    lowestHitPoints = character.CurrentHitPoints;
                }
            }
            // SOURCE DEFECT (cbtacts.pas:1030, cbtmap.pas:558-559,
            // magic.pas:1500-1502): a body under a stinking cloud lies on
            // cloud terrain, so FindCureTarget skips it until the cloud
            // clears (see CombatTerrainState.MarkCorpse). Kept as in the
            // source.
            else if (session.Terrain.GetTerrain(cell) ==
                CombatTerrainKind.Corpse)
            {
                foreach (var downed in session.DownedBodies)
                {
                    var creature = session.GetCombatant(
                        downed.Creature);
                    if (downed.Position == cell &&
                        creature.Character.Status is not (
                            CreatureStatus.Dead or
                            CreatureStatus.Stoned or
                            CreatureStatus.Gone))
                    {
                        body = creature;
                    }
                }
            }
        }

        return lowestHitPoints < 8 || body is null
            ? best
            : body;
    }
}
