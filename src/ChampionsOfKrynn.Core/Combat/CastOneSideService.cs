using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CastOneSideService
{
    private readonly IRandom random;
    private readonly CastOneSideTargetSelector selector = new();

    public CastOneSideService(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public IReadOnlyList<ResolveSpellApplication> Apply(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        string message,
        SpellCastSource? source = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var sourceValue = source ?? SpellCastSource.Memorized;
        var side = spell.ChampionsNumber == 2
            ? CombatTeamRules.Enemy(caster.Side)
            : caster.Side;
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var range = MagicSpellRules.CalculateSpellRange(
            caster.Character,
            definition,
            castByItem:
                sourceValue.Kind == SpellCastSourceKind.Item,
            moon: session.RobeMoon);
        var collected = session.Combatants
            .Where(target =>
                target.IsInPlay &&
                CombatPositionGeometry.ChebyshevDistance(
                    caster.Position,
                    target.Position) <= range)
            .ToArray();
        var targets = selector.Select(
            session,
            collected,
            spell,
            side)
            .Select(target =>
                target is not null &&
                definition.Level < 4 &&
                target.Character.HasEffect(KnownEffectIds.MinorGlobe)
                    ? null
                    : target)
            .ToArray();
        // The session records each target's message in the ordered stream.
        return new ResolveSpellService(random, session: session).Resolve(
                caster,
                spell,
                targets,
                targetMessage: message,
                usedItem:
                    sourceValue.Kind == SpellCastSourceKind.Item)
            .Applications;
    }

}
