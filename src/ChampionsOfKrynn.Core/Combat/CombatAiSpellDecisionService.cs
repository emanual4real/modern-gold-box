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

        var candidates = session.CollectSpellTargets(
                caster.Position,
                1,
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

    private static CombatantState? FindCureTarget(
        CombatSession session,
        CombatantState caster)
    {
        var adjacent = session.Combatants
            .Where(target =>
                target.IsInPlay &&
                target.Side == caster.Side &&
                CombatGeometry.ChebyshevDistance(
                    caster.Position,
                    target.Position) <= 1 &&
                target.Character.CurrentHitPoints <
                    target.Character.MaximumHitPoints)
            .ToArray();
        var self = adjacent.FirstOrDefault(target =>
            ReferenceEquals(target, caster));
        if (self is not null &&
            self.Character.CurrentHitPoints * 2 <
                self.Character.MaximumHitPoints)
        {
            return self;
        }

        return adjacent
            .Where(target => !ReferenceEquals(target, caster))
            .OrderBy(target =>
                target.Character.CurrentHitPoints)
            .FirstOrDefault() ?? self;
    }
}
