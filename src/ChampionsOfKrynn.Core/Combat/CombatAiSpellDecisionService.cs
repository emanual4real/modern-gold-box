using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiSpellDecisionService
{
    private readonly IRandom random;

    public CombatAiSpellDecisionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public bool Decide(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        int minimumPriority,
        bool castByItem = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell) ??
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                "The spell has no source definition.");
        if (definition.AiPriority < minimumPriority)
        {
            return false;
        }

        if (definition.Id.Value == 3)
        {
            return FindCureTarget(session, caster) is not null;
        }
        if (definition.Offensive == 0)
        {
            return true;
        }

        // charhlp.pas:1389-1390 CountTargets: BuildTargetList from the
        // caster's cell with GetIconSize(character), so a large caster
        // measures the range from every cell its icon covers.
        var candidates = session.CollectSpellTargets(
                caster.Position,
                CombatSession.GetIconSize(caster),
                MagicSpellRules.CalculateSpellRange(
                    caster.Character,
                    definition,
                    castByItem))
            .Select(entry => entry.Target)
            .Where(target =>
                target.IsInPlay &&
                target.Side != caster.Side)
            .ToArray();
        if (candidates.Length == 0)
        {
            return false;
        }
        if (definition.AiRadius == 0)
        {
            return true;
        }

        var friendlySaveModifier =
            caster.IsPartyMember ? -2 : 8;
        foreach (var candidate in candidates)
        {
            var affected = session.CollectSpellTargets(
                candidate.Position,
                1,
                definition.AiRadius);
            foreach (var friendly in affected
                         .Select(entry => entry.Target)
                         .Where(target =>
                             target.IsInPlay &&
                             target.Side == caster.Side))
            {
                if (definition.SaveEffect != 1 &&
                    !new SavingThrowService(random).Roll(
                        friendly.Character,
                        definition.SaveType,
                        friendlySaveModifier,
                        caster.Character).Saved)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public CombatantState? SelectTarget(
        CombatSession session,
        CombatantState caster,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell) ??
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                "The spell has no source definition.");
        if (definition.Id.Value == 3)
        {
            return FindCureTarget(session, caster);
        }
        if (definition.Offensive == 0)
        {
            return caster;
        }

        return session.CollectSpellTargets(
                caster.Position,
                1,
                MagicSpellRules.CalculateSpellRange(
                    caster.Character,
                    definition,
                    castByItem: true))
            .Select(entry => entry.Target)
            .FirstOrDefault(target =>
                target.IsInPlay &&
                target.Side != caster.Side);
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
    private static CombatantState? FindCureTarget(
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
