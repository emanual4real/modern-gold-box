using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAdjacencyEffectService
{
    private readonly IRandom random;

    public CombatAdjacencyEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public (CharacterId? Target, int Damage) ApplyZapNearbyEnemy(
        CombatSession session,
        CombatantState emitter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(emitter);
        var target = session
            .GetAdjacentEnemyTargets(
                emitter.Character.Identity.Id)
            .FirstOrDefault()
            ?.Target;
        target ??= session.Combatants.FirstOrDefault(candidate =>
            candidate.IsInPlay &&
            !ReferenceEquals(candidate, emitter) &&
            candidate.Side != emitter.Side &&
            CombatGeometry.ChebyshevDistance(
                emitter.Position,
                candidate.Position) <= 1);
        if (target is null)
        {
            return (null, 0);
        }

        var damage = Roll(2, 6);
        // PORT DEFECT: effhndlr.pas:1466 deals this through
        // InflictNonWeaponDamage; the port applies it directly, without
        // the CombatNonWeaponDamageService events.
        var result = CombatDamageService.Apply(
            target,
            damage);
        session.ResolveHitPointZeroEffects(target, emitter);
        emitter.EndActions();
        return (
            target.Character.Identity.Id,
            result.Applied);
    }

    public IReadOnlyDictionary<CharacterId, int> ApplyImmolate(
        CombatSession session,
        CombatantState emitter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(emitter);
        var damageById =
            new Dictionary<CharacterId, int>();
        foreach (var nearby in session.Combatants.Where(candidate =>
                     candidate.IsInPlay &&
                     !ReferenceEquals(candidate, emitter) &&
                     CombatGeometry.ChebyshevDistance(
                         emitter.Position,
                         candidate.Position) <= 1))
        {
            var damage = Roll(1, 6);
            // PORT DEFECT: effhndlr.pas:1293 deals this through
            // InflictNonWeaponDamage; the port applies it directly,
            // without the CombatNonWeaponDamageService events.
            var result = CombatDamageService.Apply(
                nearby,
                damage);
            session.ResolveHitPointZeroEffects(nearby, emitter);
            damageById[nearby.Character.Identity.Id] =
                result.Applied;
        }
        return damageById;
    }

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total += random.Next(1, sides);
        }
        return total;
    }
}
