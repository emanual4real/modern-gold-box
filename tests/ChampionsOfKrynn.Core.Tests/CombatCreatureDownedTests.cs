using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtmap.pas:516-574 CreatureDowned, fxengine.pas:245-262 KillCreature
/// and fxengine.pas:658-677 PutOutOfPlayWithStatus as recorded by
/// <see cref="CombatSession"/>, and the events they leave for
/// presentation.
/// </summary>
public sealed class CombatCreatureDownedTests
{
    private static readonly CharacterId First = new(1);
    private static readonly CharacterId Second = new(2);

    // cbtmap.pas:555-572: a party member (nonPartyMember = 0) gets a body
    // over the cell's terrain and corpse terrain; initiative, movement,
    // the queued spell and guarding are cleared for every creature.
    [Theory]
    [InlineData(CombatSide.Player, true)]
    [InlineData(CombatSide.Enemy, false)]
    public void CreatureDownedRecordsEventBodyAndClearsActions(
        CombatSide side,
        bool body)
    {
        var creature = CreateCombatant(1, new(3, 3), side);
        var session = CreateSession(creature);
        creature.Initiative = 4;
        creature.Movement = 8;
        creature.Guarding = true;
        creature.QueuedSpell = new(SpellKind.MagicMissile);

        session.CreatureDowned(creature);

        Assert.Equal(
            [new CombatCreatureDownedEvent(First)],
            session.TakeEvents());
        Assert.Equal(body ? 1 : 0, session.DownedBodies.Count);
        Assert.Equal(
            body ? CombatTerrainKind.Corpse : CombatTerrainKind.Normal,
            session.Terrain.GetTerrain(creature.Position));
        Assert.Equal(0, creature.Initiative);
        Assert.Equal(0, creature.Movement);
        Assert.False(creature.Guarding);
        // Decision CM-6 (user, 2026-12-24): as in DKK, the queued spell is kept.
        Assert.Equal(new SpellId(SpellKind.MagicMissile), creature.QueuedSpell);
        Assert.Empty(session.TakeEvents());
    }

    // SOURCE DEFECT (cbtmap.pas:533-536): the already-downed check reads
    // an uninitialized index, so the port takes it as never matching. A
    // second CreatureDowned flashes again and records a second body whose
    // terrain is the corpse.
    [Fact]
    public void RepeatedCreatureDownedRecordsSecondBodyOverCorpse()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Player);
        var session = CreateSession(creature);

        session.CreatureDowned(creature);
        session.CreatureDowned(creature);

        Assert.Equal(
            [
                new CombatCreatureDownedEvent(First),
                new CombatCreatureDownedEvent(First),
            ],
            session.TakeEvents());
        Assert.Equal(
            [CombatTerrainKind.Normal, CombatTerrainKind.Corpse],
            session.DownedBodies.Select(entry => entry.UnderlyingTerrain));
    }

    // cbtacts.pas:356-361 and fxengine.pas:1022-1027 reach CreatureDowned
    // only as a creature leaves play; the port's resolve skips a creature
    // whose icon is already off the arena until it is restored.
    [Fact]
    public void ResolveHitPointZeroDownsOnceUntilTheIconIsRestored()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);
        creature.Character.Status = CreatureStatus.Dead;
        creature.Character.InPlay = false;

        session.ResolveHitPointZeroEffects(creature);
        session.ResolveHitPointZeroEffects(creature);
        Assert.Single(session.TakeEvents());

        session.RestoreArenaIcon(creature);
        session.ResolveHitPointZeroEffects(creature);
        Assert.Equal(
            [new CombatCreatureDownedEvent(First)],
            session.TakeEvents());
    }

    // cbtacts.pas:358-359: an Exploded creature waits for
    // ProcessExplodingCreatures instead.
    [Fact]
    public void ResolveHitPointZeroSkipsExplodedCreatures()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);
        creature.Character.Status = CreatureStatus.Exploded;
        creature.Character.InPlay = false;

        session.ResolveHitPointZeroEffects(creature);

        Assert.Empty(session.TakeEvents());
    }

    // combatst.pas:776: a creature placed out of play has no icon.
    [Fact]
    public void CreatureStartingOutOfPlayIsNotDownedByResolve()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Player);
        creature.Character.Status = CreatureStatus.Dead;
        creature.Character.InPlay = false;
        var session = CreateSession(creature);

        session.ResolveHitPointZeroEffects(creature);

        Assert.Empty(session.TakeEvents());
    }

    // fxengine.pas:662-673: the message prints while the icon is drawn,
    // then the icon leaves the arena, so no later CreatureDowned follows.
    [Fact]
    public void PutOutOfPlayRecordsTheRemovalMessage()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);

        Assert.True(session.PutOutOfPlayWithStatus(
            creature,
            CreatureStatus.Running,
            "Got Away"));
        session.ResolveHitPointZeroEffects(creature);

        Assert.Equal(
            [new CombatCreatureRemovedEvent(First, "Got Away")],
            session.TakeEvents());
        Assert.False(session.PutOutOfPlayWithStatus(
            creature,
            CreatureStatus.Running,
            "Got Away"));
        Assert.Empty(session.TakeEvents());
    }

    // fxengine.pas:247-259: message, status, out of play, zero hit points,
    // CreatureDowned, PauseOnly, ClearMessageWindow.
    [Fact]
    public void KillCreatureRecordsMessageDownPauseAndClear()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);

        session.KillCreature(creature, CreatureStatus.Gone, "explodes!");

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(First, "explodes!"),
                new CombatCreatureDownedEvent(First),
                new CombatPauseEvent(),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
        Assert.Equal(CreatureStatus.Gone, creature.Character.Status);
        Assert.False(creature.IsInPlay);
        Assert.Equal(0, creature.Character.CurrentHitPoints);
    }

    // fxengine.pas:248-249: a Stoned, Dead or Gone creature gets only the
    // message, with no pause.
    [Theory]
    [InlineData(CreatureStatus.Stoned)]
    [InlineData(CreatureStatus.Dead)]
    [InlineData(CreatureStatus.Gone)]
    public void KillCreatureOnAFinishedCreaturePrintsOnlyTheMessage(
        CreatureStatus status)
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);
        creature.Character.Status = status;
        creature.Character.InPlay = false;

        session.KillCreature(creature, CreatureStatus.Dead, "is killed");

        Assert.Equal(
            [new CombatCreatureMessageEvent(First, "is killed")],
            session.TakeEvents());
        Assert.Equal(status, creature.Character.Status);
    }

    // fxengine.pas:248-257 with the cbtmap.pas:533-536 SOURCE DEFECT: a
    // Dying party member passes KillCreature's guard and is downed again.
    [Fact]
    public void KillCreatureDownsADyingPartyMemberAgain()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Player);
        var session = CreateSession(creature);
        creature.Character.Status = CreatureStatus.Dying;
        creature.Character.InPlay = false;
        session.ResolveHitPointZeroEffects(creature);
        session.TakeEvents();

        session.KillCreature(creature, CreatureStatus.Dead, "dies from poison");

        Assert.Contains(
            new CombatCreatureDownedEvent(First),
            session.TakeEvents());
        Assert.Equal(2, session.DownedBodies.Count);
        Assert.Equal(CreatureStatus.Dead, creature.Character.Status);
    }

    // fxengine.pas:1123-1135 ProcessExplodingCreatures: "explodes." with
    // the pause, the neighbours' damage, then CreatureDowned.
    [Fact]
    public void EndRoundRecordsQueuedExplosionThenDown()
    {
        var exploded = CreateCombatant(1, new(1, 1), CombatSide.Player);
        exploded.Character.Status = CreatureStatus.Dead;
        exploded.Character.InPlay = false;
        exploded.Character.AddEffect(new(
            KnownEffectIds.ExplodeWhenDowned,
            0,
            255,
            0));
        var nearby = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        nearby.Character.MaximumHitPoints = 30;
        nearby.Character.CurrentHitPoints = 30;
        var session = CreateSession(exploded, nearby);
        // Condition 13 queues it when it goes down (effhndlr.pas:1508-1515).
        session.ResolveHitPointZeroEffects(exploded);

        var round = EndFirstRound(session);

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(First, "explodes.", Pause: true),
                // Line 1129 InflictNonWeaponDamage with the elementMask of
                // 0 from line 1115 (fxengine.pas:991-1004, 1031).
                new CombatNonWeaponDamageEvent(Second, 1, 0),
                new CombatMessageWindowClearedEvent(),
                new CombatCreatureDownedEvent(First),
            ],
            round.Events);
    }

    // fxengine.pas:1105-1130: a creature felled by an explosion that is
    // itself feebleminded joins the queue and explodes in the same pass.
    [Fact]
    public void AnExplosionSetsOffTheNextOne()
    {
        var first = CreateCombatant(1, new(1, 1), CombatSide.Player);
        first.Character.Status = CreatureStatus.Dead;
        first.Character.InPlay = false;
        first.Character.AddEffect(new(KnownEffectIds.ExplodeWhenDowned, 0, 255, 0));
        var second = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        second.Character.MaximumHitPoints = 1;
        second.Character.CurrentHitPoints = 1;
        second.Character.AddEffect(new(KnownEffectIds.ExplodeWhenDowned, 0, 255, 0));
        var session = CreateSession(first, second);
        session.ResolveHitPointZeroEffects(first);

        var round = EndFirstRound(session);

        Assert.Equal(
            [First, Second],
            round.Events
                .OfType<CombatCreatureMessageEvent>()
                .Where(message => message.Text == "explodes.")
                .Select(message => message.Creature));
    }

    // EH-12 (user, 2026-12-25): "immolates", then DKK's burst, then fire
    // damage: a creature that resists fire takes half (elementMask 1).
    [Theory]
    [InlineData(false, 6)]
    [InlineData(true, 3)]
    public void ImmolateBurstsAndDealsFireDamageAtTheTurnStart(
        bool resistsFire,
        int damage)
    {
        var burning = CreateCombatant(1, new(1, 1), CombatSide.Player);
        burning.Character.AddEffect(new(KnownEffectIds.Immolate, 0, 255, 0));
        var nearby = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        nearby.Character.MaximumHitPoints = 30;
        nearby.Character.CurrentHitPoints = 30;
        if (resistsFire)
        {
            nearby.Character.AddEffect(new(new(EffectKind.ResistFire), 0, 255, 0));
        }
        var session = new CombatSession([burning, nearby], new HighRandom());
        session.Start();
        session.BeginRound();
        while (session.Current != burning)
        {
            Assert.True(session.AdvanceTurn());
        }
        session.TakeEvents();

        session.PrepareTurn(burning);

        Assert.Equal(30 - damage, nearby.Character.CurrentHitPoints);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(First, "immolates", Pause: true),
                new CombatFireBurstEvent(First),
            ],
            session.TakeEvents().Take(2));
    }

    private sealed class HighRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    // effhndlr.pas:1365-1371: KillCreature(Gone, 'explodes!') before the
    // neighbours' 3d6 through InflictNonWeaponDamage; a neighbour downed by
    // it goes down after.
    [Fact]
    public void EndRoundRecordsRemovalExplosionKillThenNeighbourDown()
    {
        var owner = CreateCombatant(1, new(1, 1), CombatSide.Player);
        owner.Character.AddEffect(new(
            KnownEffectIds.ExplodeOnRemoval,
            1,
            255,
            1));
        var nearby = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        nearby.Character.MaximumHitPoints = 3;
        nearby.Character.CurrentHitPoints = 3;
        var session = CreateSession(owner, nearby);

        var round = EndFirstRound(session);

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(First, "explodes!"),
                new CombatCreatureDownedEvent(First),
                new CombatPauseEvent(),
                new CombatMessageWindowClearedEvent(),
                // Line 1371 InflictNonWeaponDamage: the damage line, then
                // "Goes Down" and CreatureDowned (fxengine.pas:991-1031).
                new CombatNonWeaponDamageEvent(Second, 3, 0),
                new CombatNonWeaponGoesDownEvent(
                    Second,
                    CreatureStatus.Unconscious),
                new CombatCreatureDownedEvent(Second),
                new CombatMessageWindowClearedEvent(),
                // Lines 1372-1376: the save against stunning follows for a
                // neighbour that fell too.
                new CombatCreatureMessageEvent(Second, "is stunned", Pause: true),
            ],
            round.Events);
        Assert.Equal(CreatureStatus.Gone, owner.Character.Status);
    }

    // The coordinator and screen session attach what no command took to
    // the action, after its own events.
    [Fact]
    public void ActionTakesTheSessionsLeftoverEventsLast()
    {
        var creature = CreateCombatant(1, new(3, 3), CombatSide.Enemy);
        var session = CreateSession(creature);
        session.PutOutOfPlayWithStatus(
            creature,
            CreatureStatus.Running,
            "Got Away");
        var turn = new CombatTurnResult(1, 0, false, [], [])
        {
            Events = [new CombatPauseEvent()],
        };

        var action = new CombatEncounterAction(
                1,
                First,
                new(CombatAiIntent.Flee),
                TurnUndead: turn)
            .WithSessionEvents(session);

        Assert.Equal(
            [
                new CombatPauseEvent(),
                new CombatCreatureRemovedEvent(First, "Got Away"),
            ],
            action.Events);
        Assert.Same(action, action.WithSessionEvents(session));
    }

    private static CombatRoundResult EndFirstRound(CombatSession session)
    {
        session.BeginRound();
        while (session.Current is not null)
        {
            session.EndCurrentTurn();
            session.AdvanceTurn();
        }
        return session.EndRound();
    }

    private static CombatSession CreateSession(params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            roundLimit: 15);
        session.Start();
        return session;
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new() { MovementBase = 12 },
            MaximumHitPoints = 10,
            CurrentHitPoints = 10,
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
