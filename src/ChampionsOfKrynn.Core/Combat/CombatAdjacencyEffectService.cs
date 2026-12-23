using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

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
            CombatPositionGeometry.ChebyshevDistance(
                emitter.Position,
                candidate.Position) <= 1);
        if (target is null)
        {
            return (null, 0);
        }

        // effhndlr.pas:1465: 'gets zapped!' with the pause.
        session.RecordEvent(new CombatCreatureMessageEvent(
            target.Character.Identity.Id,
            "gets zapped!",
            Pause: true));
        var damage = Roll(2, 6);
        // effhndlr.pas:1466: InflictNonWeaponDamage(target, 2d6, 0, False).
        // Unimplemented: conditions 6 and 20 on the target before the damage
        // (fxengine.pas:978-986).
        // PORT DEFECT: the source words the damage with whatever
        // GDVars.elementMask the last writer left; the port uses mask 0, the value
        // cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
        var result = CombatNonWeaponDamageService.Inflict(
            session,
            target,
            damage,
            elementMask: 0,
            attacker: emitter);
        // Line 1467: EndActions on the emitter.
        emitter.EndActions();
        return (
            target.Character.Identity.Id,
            result?.Applied ?? 0);
    }

    public IReadOnlyDictionary<CharacterId, int> ApplyImmolate(
        CombatSession session,
        CombatantState emitter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(emitter);
        var damageById =
            new Dictionary<CharacterId, int>();
        // effhndlr.pas:1287: 'immolates' with the pause, before the
        // neighbours are hit.
        session.RecordEvent(new CombatCreatureMessageEvent(
            emitter.Character.Identity.Id,
            "immolates",
            Pause: true));
        // Lines 1284-1286: the neighbour list is built before any damage.
        var neighbours = session.Combatants.Where(candidate =>
                candidate.IsInPlay &&
                !ReferenceEquals(candidate, emitter) &&
                CombatPositionGeometry.ChebyshevDistance(
                    emitter.Position,
                    candidate.Position) <= 1)
            .ToArray();
        // Line 1292: each listed creature still in play.
        foreach (var nearby in neighbours.Where(candidate =>
                     candidate.IsInPlay))
        {
            var damage = Roll(1, 6);
            // Line 1293: InflictNonWeaponDamage(nearby, 1d6, 0, False).
            // Unimplemented: conditions 6 and 20 on the target before the damage
            // (fxengine.pas:978-986).
            // PORT DEFECT: the source words the damage with whatever
            // GDVars.elementMask the last writer left; the port uses mask 0, the value
            // cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
            var result = CombatNonWeaponDamageService.Inflict(
                session,
                nearby,
                damage,
                elementMask: 0,
                attacker: emitter);
            damageById[nearby.Character.Identity.Id] =
                result?.Applied ?? 0;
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
