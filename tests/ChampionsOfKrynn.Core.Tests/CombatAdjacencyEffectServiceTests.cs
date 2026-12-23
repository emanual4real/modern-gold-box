using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAdjacencyEffectServiceTests
{
    private static readonly CharacterId EmitterId = new(1);
    private static readonly CharacterId NeighbourId = new(2);

    // effhndlr.pas:1287-1293 EffImmolate: 'immolates' with the pause, then
    // InflictNonWeaponDamage(1d6) on each neighbour still in play: the
    // damage line (fxengine.pas:991-1003, mask 0 in the port) and the
    // clear (line 1031).
    [Fact]
    public void ImmolateRecordsMessageThenNeighbourDamageEvents()
    {
        var (session, _, neighbour) = Encounter(neighbourHitPoints: 20);
        var emitter = session.GetCombatant(EmitterId);

        var damage = new CombatAdjacencyEffectService(new FixedRandom(2))
            .ApplyImmolate(session, emitter);

        Assert.Equal(2, damage[NeighbourId]);
        Assert.Equal(18, neighbour.Character.CurrentHitPoints);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    EmitterId,
                    "immolates",
                    Pause: true),
                new CombatNonWeaponDamageEvent(NeighbourId, 2, 0),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    // effhndlr.pas:1287: the message prints even with no neighbour.
    [Fact]
    public void ImmolateWithoutNeighboursRecordsOnlyTheMessage()
    {
        var (session, emitter, neighbour) = Encounter(neighbourHitPoints: 20);
        neighbour.Character.InPlay = false;

        var damage = new CombatAdjacencyEffectService(new FixedRandom(2))
            .ApplyImmolate(session, emitter);

        Assert.Empty(damage);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    EmitterId,
                    "immolates",
                    Pause: true),
            ],
            session.TakeEvents());
    }

    // effhndlr.pas:1465-1467 EffZapNearbyEnemy: 'gets zapped!' with the
    // pause, InflictNonWeaponDamage(2d6), then EndActions on the emitter.
    [Fact]
    public void ZapRecordsMessageThenDamageEventsAndEndsEmitterActions()
    {
        var (session, emitter, neighbour) = Encounter(neighbourHitPoints: 20);

        var (target, applied) =
            new CombatAdjacencyEffectService(new FixedRandom(2))
                .ApplyZapNearbyEnemy(session, emitter);

        Assert.Equal(NeighbourId, target);
        Assert.Equal(4, applied);
        Assert.Equal(16, neighbour.Character.CurrentHitPoints);
        Assert.Equal(0, emitter.Initiative);
        Assert.Equal(0, emitter.Movement);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    NeighbourId,
                    "gets zapped!",
                    Pause: true),
                new CombatNonWeaponDamageEvent(NeighbourId, 4, 0),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    // fxengine.pas:1013-1031: a zap that downs the target prints
    // "Goes Down" before CreatureDowned, then clears the window.
    [Fact]
    public void ZapThatDownsRecordsGoesDownBeforeCreatureDowned()
    {
        var (session, emitter, neighbour) = Encounter(neighbourHitPoints: 4);

        new CombatAdjacencyEffectService(new FixedRandom(2))
            .ApplyZapNearbyEnemy(session, emitter);

        Assert.False(neighbour.IsInPlay);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    NeighbourId,
                    "gets zapped!",
                    Pause: true),
                new CombatNonWeaponDamageEvent(NeighbourId, 4, 0),
                new CombatNonWeaponGoesDownEvent(
                    NeighbourId,
                    neighbour.Character.Status),
                new CombatCreatureDownedEvent(NeighbourId),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    private static (
        CombatSession Session,
        CombatantState Emitter,
        CombatantState Neighbour) Encounter(byte neighbourHitPoints)
    {
        var emitter = Combatant(EmitterId, new(2, 2), CombatSide.Enemy, 20);
        var neighbour = Combatant(
            NeighbourId,
            new(3, 2),
            CombatSide.Player,
            neighbourHitPoints);
        var session = new CombatSession(
            [emitter, neighbour],
            new FixedRandom(1));
        session.Start();
        session.TakeEvents();
        return (session, emitter, neighbour);
    }

    private static CombatantState Combatant(
        CharacterId id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints) =>
        new(
            new Character(
                new CharacterIdentity(
                    id,
                    $"C{id.Value}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = 20,
                Appearance = new()
                {
                    IconDimensions = 1,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
