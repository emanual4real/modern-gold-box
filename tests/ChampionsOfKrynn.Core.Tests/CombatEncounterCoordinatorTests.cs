using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatEncounterCoordinatorTests
{
    [Fact]
    public void RunsMultiRoundEncounterThroughMoveAttackAndCleanup()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        player.SetPrimaryWeapon(new(2, 1, 4));
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy, 4);
        enemy.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(20)));

        var result = coordinator.Run(session, new(MaximumRounds: 3));

        Assert.Equal(CombatOutcome.PlayerVictory, result.Outcome.Outcome);
        Assert.Single(result.Rounds);
        Assert.Contains(
            result.Actions,
            action => action.Decision.Intent == CombatAiIntent.Move);
        Assert.Contains(
            result.Actions,
            action => action.Decision.Intent == CombatAiIntent.MeleeAttack);
        Assert.False(session.IsActive);
        Assert.Equal(10, player.Character.CurrentHitPoints);
    }

    // combat.pas:208-210: each creature's turn starts by marking the panel
    // dirty and printing that creature, before its first action.
    [Fact]
    public void EachTurnStartsByPrintingTheCreature()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        var enemy = CreateCombatant(2, new(20, 20), CombatSide.Enemy, 100);
        player.SetPrimaryWeapon(new(2, 1, 2));
        enemy.SetPrimaryWeapon(new(2, 1, 2));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        var turnStarts = result.Actions
            .Where(action => action.LeadingEvents.Count > 0)
            .ToArray();
        Assert.Equal(2, turnStarts.Length);
        foreach (var action in turnStarts)
        {
            var print = Assert.IsType<CombatCreatureInfoEvent>(
                Assert.Single(action.LeadingEvents));
            Assert.True(print.MarkDirty);
            Assert.Equal(action.Actor, print.Info.Creature);
            Assert.Equal(print, action.Events[0]);
        }
    }

    [Fact]
    public void StopsAtConfiguredRoundLimit()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        var enemy = CreateCombatant(2, new(20, 20), CombatSide.Enemy, 100);
        player.SetPrimaryWeapon(new(2, 1, 2));
        enemy.SetPrimaryWeapon(new(2, 1, 2));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        Assert.Equal(CombatOutcome.RoundLimit, result.Outcome.Outcome);
        Assert.Single(result.Rounds);
    }

    [Fact]
    public void AttemptsSweepBeforeOrdinaryMeleeAttack()
    {
        // combat.pas:514-520; cbtacts.pas:608-652.
        var attacker = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            20,
            iconDimensions: 1,
            level: 3);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
        attacker.Character.Runtime.AttackLevel = 2;
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        var weakTarget = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy,
            20,
            iconDimensions: 1);
        var secondWeakTarget = CreateCombatant(
            3,
            new(1, 2),
            CombatSide.Enemy,
            20,
            iconDimensions: 1);
        var veteran = CreateCombatant(
            4,
            new(0, 0),
            CombatSide.Enemy,
            20,
            iconDimensions: 1,
            level: 4);
        var session = new CombatSession(
            [attacker, weakTarget, secondWeakTarget, veteran],
            new FixedRandom(1));
        Assert.True(session.SetTarget(
            attacker.Character.Identity.Id,
            weakTarget.Character.Identity.Id));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == attacker.Character.Identity.Id &&
                candidate.Sweep is not null);
        Assert.NotNull(action.Sweep);
        Assert.Null(action.Attack);
        Assert.Equal(2, action.Sweep.Attacks.Count);
    }

    [Fact]
    public void RefreshesHostileHitPointPercentForMoraleFromCombatantState()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy, 1);
        enemy.Character.Identity.SetNpc(129);
        enemy.Character.MaximumHitPoints = 10;
        // combatai.pas:694-698: a failed check flees only when the
        // fastest enemy (6) moves at most half as far as the creature.
        enemy.Character.Progression.MovementBase = 24;
        enemy.Character.Abilities[Ability.Dexterity] = new(25, 25);
        enemy.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        // combatst.pas:863 initializes this value; combat.pas:375 refreshes
        // it each round before end-of-round processing.
        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 100,
                HostileMoraleBase: 60,
                MaximumRounds: 1));

        var enemyAction = Assert.Single(
            result.Actions,
            action => action.Actor == enemy.Character.Identity.Id);
        Assert.Equal(CombatAiIntent.Flee, enemyAction.Decision.Intent);
    }

    [Fact]
    public void UsesAndConsumesAiItemSpell()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            100);
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Enemy,
            100);
        var item = new Item(
            new(10),
            "Magic Device",
            new(1),
            new StandardItemData(1, 16, 0))
        {
            Equipped = true,
        };
        actor.Character.AddItem(item);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(
                    9,
                    0,
                    0,
                    0,
                    0,
                    1,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0xff,
                    0)),
        ]);
        var session = new CombatSession(
            [actor, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(7)),
            SourceCombatSpellCatalog.Create(),
            baseItems: baseItems);

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == actor.Character.Identity.Id &&
                candidate.Decision.Intent == CombatAiIntent.UseItem);
        Assert.Equal(new SpellId(SpellKind.ProtectionFromEvilMage), action.Decision.Spell);
        Assert.Same(item, action.Decision.Item);
        Assert.DoesNotContain(item, actor.Character.Inventory);
        // viewchar.pas:782-790: "uses an item" before CastSpell, whose
        // ClearBox of row 23 (magic.pas:984) follows the spell's steps.
        Assert.Equal(
            new CombatItemUsedEvent(actor.Character.Identity.Id, item),
            action.ItemUse);
        Assert.Equal(
            [
                .. action.LeadingEvents,
                action.ItemUse,
                .. action.SpellEvents,
                new CombatItemLineClearedEvent(),
                .. action.TrailingEvents,
            ],
            action.Events);
    }

    // viewchar.pas:770-775 sets usingItemFlag only for a non-scroll item
    // with an effect, so only it prints "uses an item" (lines 782-790).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayerItemUsePrintsUsesAnItemOnlyForANonScroll(bool scroll)
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var target = CreateCombatant(2, new(2, 1), CombatSide.Enemy, 100);
        var item = scroll
            ? new Item(
                new(10),
                "Scroll",
                new(40),
                new ScrollData(
                    new(new(SpellKind.CureLightWounds), false),
                    new(new(0), false),
                    new(new(0), false)))
            : new Item(
                new(10),
                "Wand",
                new(1),
                new StandardItemData(1, 3, 0))
            {
                Equipped = true,
            };
        caster.Character.AddItem(item);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        Assert.Same(caster, session.Current);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(9, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0xff, 0)),
        ]);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(7)),
            new CombatSpellCatalog([new(new(SpellKind.CureLightWounds), 0, 6)]),
            baseItems: baseItems);

        var action = coordinator.ExecutePlayerSpell(
            session,
            caster,
            target,
            new(SpellKind.CureLightWounds),
            SpellCastSource.FromItem(item));

        Assert.Equal(CombatAiIntent.UseItem, action.Decision.Intent);
        if (scroll)
        {
            Assert.Null(action.ItemUse);
            Assert.DoesNotContain(
                action.Events,
                combatEvent => combatEvent is
                    CombatItemUsedEvent or CombatItemLineClearedEvent);
        }
        else
        {
            Assert.Equal(
                new CombatItemUsedEvent(caster.Character.Identity.Id, item),
                action.ItemUse);
            Assert.IsType<CombatItemLineClearedEvent>(
                action.Events[^(1 + action.TrailingEvents.Count)]);
        }
    }

    [Fact]
    public void PlayerMiscastCarriesItsCastLineAndClearsRowTwentyThree()
    {
        // magic.pas:935-941: with effect 74 a roll of 1 prints
        // PrintCastSpellMsg(p, 'miscasts', spell) and CastSpell ends
        // without the handler; line 984 then clears row 23.
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        caster.Character.Abilities[Ability.Intelligence] = new(9, 9);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        caster.Character.AddEffect(
            new(KnownEffectIds.RandomDispelMagic, 10, 1, 0));
        var target = CreateCombatant(2, new(2, 1), CombatSide.Enemy, 100);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        Assert.Same(caster, session.Current);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)),
            new CombatSpellCatalog([new(new(SpellKind.MagicMissile), 0, 6)]));

        var action = coordinator.ExecutePlayerSpell(
            session,
            caster,
            target,
            new(SpellKind.MagicMissile));

        Assert.Null(action.Spell);
        var castLine = Assert.IsType<CombatSpellPresentationEvent>(
            Assert.Single(action.MiscastEvents));
        Assert.Equal(
            SpellPresentationEventKind.CastMessage,
            castLine.Presentation.Kind);
        Assert.Equal(new SpellId(SpellKind.MagicMissile), castLine.Presentation.Spell);
        Assert.Equal(
            [
                .. action.LeadingEvents,
                castLine,
                new CombatItemLineClearedEvent(),
                .. action.TrailingEvents,
            ],
            action.Events);
    }

    [Fact]
    public void AiDoesNotCastMemorizedSpellWithoutCombatProfile()
    {
        // Control: with a synthetic Slow profile the caster picks Slow
        // (combatai.pas:283-287 SelectSpellToCast), so the production run
        // below reaches the same choice.
        var (profiledSession, profiledCaster) = CreateUnprofiledSpellCaster();
        // A d5 of 4 meets Slow's AI priority, 4.
        var profiled = CreateUnprofiledSpellCoordinator(WithSyntheticUnprofiledSpellProfile(), roll: 4)
            .Run(profiledSession, new(MaximumRounds: 1));
        Assert.Contains(
            profiled.Actions,
            action =>
                action.Actor == profiledCaster.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.CastSpell &&
                action.Decision.Spell == new SpellId(SpellKind.Slow));

        // A catalog with no profile for 55 (the production catalog has one
        // since 2026-12-15, so an empty catalog stands in). Before,
        // CombatSpellCatalog.Get threw out of the combat loop; now the AI
        // turns the spell down and acts without it.
        var (session, caster) = CreateUnprofiledSpellCaster();
        var result = CreateUnprofiledSpellCoordinator(new CombatSpellCatalog([]))
            .Run(session, new(MaximumRounds: 1));

        Assert.Contains(
            result.Actions,
            action => action.Actor == caster.Character.Identity.Id);
        Assert.DoesNotContain(
            result.Actions,
            action =>
                action.Actor == caster.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.CastSpell);
    }

    [Fact]
    public void AiCastsFireShieldOnItselfAndFlipsTheCoin()
    {
        // combatai.pas:283-294: the AI casts Fire Shield (aiPriority 7,
        // offensive 0) aimed at its locked enemy. cbtacts.pas:1131-1135:
        // area 0 makes the caster the only target, so the range-0 cast is
        // not refused. When it resolves, SpellFireShield's quick-fight
        // branch rolls 1d10 (magic.pas:2179-2180): 7 is above 5, so Hot
        // adds effects 50 and 112 to the caster. combatai.pas:101-102 and
        // 95-98: the delayed cast keeps its spellCast and resolves when
        // its turn comes back in the same round.
        var caster = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Enemy,
            100);
        caster.Character.Identity.SetNpc(0xb3);
        caster.Character.Abilities[Ability.Intelligence] = new(9, 9);
        caster.Character.Spells.SetMemorized(1, new(SpellKind.FireShield));
        caster.Character.Runtime.QuickFight = 1;
        caster.CanCast = true;
        // Beyond one round's move, so the unarmed fixture never melees.
        var enemy = CreateCombatant(
            2,
            new(20, 1),
            CombatSide.Player,
            100);
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(7),
            arenaMap: new OpenArena());

        var result = CreateUnprofiledSpellCoordinator(
                SourceCombatSpellCatalog.Create())
            .Run(session, new(MaximumRounds: 1));

        var cast = Assert.Single(
            result.Actions,
            action =>
                action.Actor == caster.Character.Identity.Id &&
                action.Spell is not null);
        Assert.Equal(new SpellId(SpellKind.FireShield), cast.Spell!.Cast.Spell);
        Assert.Equal(caster.Character.Identity.Id, cast.Spell.Cast.Target);
        Assert.Equal(
            [50, 112],
            caster.Character.Effects.Select(effect => (int)effect.Id.ChampionsNumber));
        Assert.Empty(enemy.Character.Effects);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.FireShield));
    }

    [Fact]
    public void AiImmediateSpellIgnoresALockedTargetOutOfRange()
    {
        // magic.pas:946, cbtacts.pas:1087: CastSpell takes its own pick
        // within the spell's range. The locked target (combatai.pas:434,
        // range 255) may be far outside it.
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Enemy, 100, level: 1);
        caster.Character.Identity.SetNpc(0xb3);
        caster.Character.Abilities[Ability.Intelligence] = new(12, 12);
        caster.Character.Spells.SetMemorized(1, new(SpellKind.MagicMissile));
        caster.CanCast = true;
        var near = CreateCombatant(2, new(4, 1), CombatSide.Player, 100);
        var far = CreateCombatant(3, new(45, 1), CombatSide.Player, 100);
        caster.Target = far;
        var session = new CombatSession(
            [caster, near, far],
            new FixedRandom(7),
            arenaMap: new OpenArena());

        var result = CreateUnprofiledSpellCoordinator(
                SourceCombatSpellCatalog.Create())
            .Run(session, new(MaximumRounds: 1));

        var cast = Assert.Single(
            result.Actions,
            action =>
                action.Actor == caster.Character.Identity.Id &&
                action.Spell is not null);
        Assert.Equal(near.Character.Identity.Id, cast.Spell!.Cast.Target);
    }

    [Fact]
    public void AiItemSpellTakesARandomTargetInRange()
    {
        // viewchar.pas:795-806, cbtacts.pas:1087: an item cast picks with
        // AcquireTarget, a random enemy in range, not the nearest. The
        // fixed roll of 7 takes the last of the list.
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        var near = CreateCombatant(2, new(3, 1), CombatSide.Enemy, 100);
        var far = CreateCombatant(3, new(6, 1), CombatSide.Enemy, 100);
        // Acts before the enemies can move.
        actor.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var item = new Item(
            new(10),
            "Magic Device",
            new(1),
            new StandardItemData(2, 15, 0))
        {
            Equipped = true,
        };
        actor.Character.AddItem(item);
        var session = new CombatSession(
            [actor, near, far],
            new FixedRandom(1),
            arenaMap: new OpenArena());

        var result = CreateUnprofiledSpellCoordinator(
                SourceCombatSpellCatalog.Create())
            .Run(session, new(MaximumRounds: 1));

        var used = Assert.Single(
            result.Actions,
            action =>
                action.Actor == actor.Character.Identity.Id &&
                action.Spell is not null);
        Assert.Equal(far.Character.Identity.Id, used.Spell!.Cast.Target);
    }

    [Fact]
    public void AiDoesNotUseItemWhoseSpellHasNoCombatProfile()
    {
        // Control: with a synthetic Slow profile the device is used
        // (combatai.pas:199-243 SelectItemToUse).
        var (profiledSession, profiledActor, profiledItem) =
            CreateUnprofiledSpellDeviceUser();
        var profiled = CreateUnprofiledSpellCoordinator(WithSyntheticUnprofiledSpellProfile())
            .Run(profiledSession, new(MaximumRounds: 1));
        Assert.Contains(
            profiled.Actions,
            action =>
                action.Actor == profiledActor.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.UseItem &&
                ReferenceEquals(action.Decision.Item, profiledItem));

        // Without a profile for 55 (an empty catalog) the device is passed
        // over and kept.
        var (session, actor, item) = CreateUnprofiledSpellDeviceUser();
        var result = CreateUnprofiledSpellCoordinator(new CombatSpellCatalog([]))
            .Run(session, new(MaximumRounds: 1));

        Assert.DoesNotContain(
            result.Actions,
            action =>
                action.Actor == actor.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.UseItem);
        Assert.Contains(item, actor.Character.Inventory);
    }

    [Fact]
    public void AiHoldPersonDeviceMakesSeparatePicks()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            100);
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Enemy,
            100);
        var second = CreateCombatant(
            3,
            new(4, 1),
            CombatSide.Enemy,
            100);
        var item = new Item(
            new(10),
            "Magic Device",
            new(1),
            new StandardItemData(1, 23, 0))
        {
            Equipped = true,
        };
        actor.Character.AddItem(item);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(
                    9,
                    0,
                    0,
                    0,
                    0,
                    1,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0xff,
                    0)),
        ]);
        var session = new CombatSession(
            [actor, target, second],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        var coordinator = new CombatEncounterCoordinator(
            // Alternating rolls, so successive picks differ.
            new CombatAttackCommand(new AlternatingRandom()),
            // Synthetic profile, cast at once: the production profile for
            // 23 has cast time 5, which would delay the cast (HoldSpellTests).
            new CombatSpellCatalog([
                new(
                    new(SpellKind.HoldPersonCleric),
                    0,
                    6,
                    EffectMessage: "is held",
                    TargetMode: CombatSpellTargetMode.ResolvedSingle),
            ]),
            baseItems: baseItems);

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == actor.Character.Identity.Id &&
                candidate.Decision.Intent == CombatAiIntent.UseItem);
        // cbtacts.pas:1216-1241: Hold Person takes (6 and 3) + 1 = 3
        // picks; the computer's later picks are AcquireTarget's, a repeat
        // using a pick up (line 1236), so both enemies are targets, once.
        Assert.Equal(new SpellId(SpellKind.HoldPersonCleric), action.Decision.Spell);
        var cast = action.Spell!.Cast;
        Assert.NotNull(cast.AreaTargets);
        Assert.Equal(
            [target.Character.Identity.Id, second.Character.Identity.Id],
            cast.AreaTargets!.OrderBy(picked => picked.Value));
    }

    [Fact]
    public void PlayerAiBandagesDyingTeammateBeforeMoveAttack()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            100);
        actor.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var dying = CreateCombatant(
            2,
            new(1, 2),
            CombatSide.Player,
            0);
        dying.Character.Status = CreatureStatus.Dying;
        var enemy = CreateCombatant(
            3,
            new(5, 5),
            CombatSide.Enemy,
            100);
        actor.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession(
            [actor, dying, enemy],
            new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        Assert.Equal(
            CreatureStatus.Unconscious,
            dying.Character.Status);
        Assert.Equal(0, dying.DyingTurns);
        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == actor.Character.Identity.Id);
        Assert.Equal(CombatAiIntent.Done, action.Decision.Intent);
    }

    [Fact]
    public void FleeingAiUsesSourceFacingAndEscapesAtArenaEdge()
    {
        var actor = CreateCombatant(
            1,
            new(0, 0),
            CombatSide.Enemy,
            1);
        actor.Character.Identity.SetNpc(180);
        actor.Character.CurrentHitPoints = 0;
        actor.Character.Abilities[Ability.Dexterity] = new(25, 25);
        // combatai.pas:694-698: fast enough to flee in panic.
        actor.Character.Progression.MovementBase = 24;
        var target = CreateCombatant(
            2,
            new(10, 10),
            CombatSide.Player,
            10);
        var session = new CombatSession(
            [actor, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 0,
                HostileMoraleBase: 100,
                MaximumRounds: 1,
                PartyFacing: 1));

        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == actor.Character.Identity.Id);
        Assert.Equal(CombatAiIntent.Flee, action.Decision.Intent);
        Assert.NotNull(action.Flee);
        Assert.True(action.Flee.Escaped);
        Assert.Equal(CreatureStatus.Running, actor.Character.Status);
    }

    // combatai.pas:386 and 458-459: AiMoveStep needs movement div 2 > 0 and
    // otherwise finishes the round. A creature panicking at movement base 2
    // (round movement 4) against a party at base 1 (combatai.pas:694-698,
    // as in FleeingAiUsesSourceFacingAndEscapesAtArenaEdge) takes one
    // cardinal step (cost 2 < 4). With 2 left no step passes AiCanStep's
    // cost < movement test, so the next three steps are stuck (attempt 6,
    // lines 424-433); the third sets movement to 0. The burn loop (lines
    // 499-501) then stops, and the next step finishes the round instead of
    // counting a fourth stuck step.
    [Fact]
    public void FleeingAiStopsWhenItsMovementIsSpent()
    {
        var fleer = CreateCombatant(
            1,
            new(20, 10),
            CombatSide.Enemy,
            1);
        fleer.Character.Identity.SetNpc(180);
        fleer.Character.CurrentHitPoints = 0;
        fleer.Character.Abilities[Ability.Dexterity] = new(25, 25);
        fleer.Character.Progression.MovementBase = 2;
        var party = CreateCombatant(
            2,
            new(40, 20),
            CombatSide.Player,
            10);
        party.Character.Progression.MovementBase = 1;
        var session = new CombatSession(
            [fleer, party],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 0,
                HostileMoraleBase: 100,
                MaximumRounds: 1,
                PartyFacing: 0));

        var fleerActions = result.Actions
            .Where(action =>
                action.Actor == fleer.Character.Identity.Id)
            .ToList();
        Assert.All(
            fleerActions,
            action => Assert.Equal(
                CombatAiIntent.Flee,
                action.Decision.Intent));
        // One step, three stuck steps, and the finishing step.
        Assert.Equal(5, fleerActions.Count);
        // Party facing 0 gives direction 0 - (2 mod 4) div 2 + 1 = 0, north (DECIDED, CB-13: DKK adds the 1).
        Assert.Equal(
            new CombatPosition(20, 9),
            fleerActions[0].Movement!.To);
        Assert.All(
            fleerActions.Skip(1),
            action => Assert.False(action.Movement!.Moved));
        Assert.Equal(0, fleer.Movement);
        Assert.Equal(0, fleer.Initiative);
    }

    // combatai.pas:499-503 and 444: a fleeing creature's steps run before
    // the pass clears GDVars.inRange (line 515), so they read the value
    // the last AiMoveAttack pass left: here the party fighter's attack
    // (lines 555-562 leave it True).
    [Fact]
    public void FleeStepReadsInRangeLeftByAnEarlierAttack()
    {
        var (session, fighter, fleer) = CreateAttackThenFleeScenario(
            fighterAdjacent: true);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 0,
                HostileMoraleBase: 100,
                MaximumRounds: 1,
                PartyFacing: 1));

        Assert.Contains(
            result.Actions,
            action =>
                action.Actor == fighter.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.MeleeAttack);
        var steps = result.Actions
            .Where(action =>
                action.Actor == fleer.Character.Identity.Id &&
                action.Movement is { Moved: true })
            .ToList();
        Assert.NotEmpty(steps);
        Assert.All(steps, step => Assert.True(step.StaleInRange));
    }

    // combatai.pas:515 and 542: an approach step's pass clears inRange,
    // and the flee steps after it read False. The fighter ends its turn
    // still walking toward the enemy 30 cells away.
    [Fact]
    public void FleeStepReadsInRangeClearedByAnEarlierApproach()
    {
        var (session, fighter, fleer) = CreateAttackThenFleeScenario(
            fighterAdjacent: false);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 0,
                HostileMoraleBase: 100,
                MaximumRounds: 1,
                PartyFacing: 1));

        Assert.Contains(
            result.Actions,
            action =>
                action.Actor == fighter.Character.Identity.Id &&
                action.Decision.Intent == CombatAiIntent.Move);
        var steps = result.Actions
            .Where(action =>
                action.Actor == fleer.Character.Identity.Id &&
                action.Movement is { Moved: true })
            .ToList();
        Assert.NotEmpty(steps);
        Assert.All(steps, step => Assert.False(step.StaleInRange));
    }

    // combatai.pas:490: AiMoveAttack calls TriggerEffectsWithCondition(14)
    // once on entry, before its move/attack passes (lines 494-569), so a
    // creature approaching over several steps fires it once a turn. Effect
    // 74 (random dispel magic) rolls 1d20 each time it fires; the same
    // approach without the effect shows how many 1d20 rolls it added.
    [Fact]
    public void ConditionFourteenFiresOncePerTurnAcrossApproachSteps()
    {
        var (withEffectRolls, withEffectSteps) =
            RunApproachCountingD20(withDispelEffect: true);
        var (withoutEffectRolls, withoutEffectSteps) =
            RunApproachCountingD20(withDispelEffect: false);

        Assert.True(withEffectSteps > 1);
        Assert.Equal(withoutEffectSteps, withEffectSteps);
        Assert.Equal(1, withEffectRolls - withoutEffectRolls);
    }

    private static (int D20Rolls, int MoveSteps) RunApproachCountingD20(
        bool withDispelEffect)
    {
        var approacher = CreateCombatant(
            1,
            new(10, 10),
            CombatSide.Enemy,
            20);
        approacher.Character.Abilities[Ability.Dexterity] = new(25, 25);
        if (withDispelEffect)
        {
            approacher.Character.AddEffect(new(
                KnownEffectIds.RandomDispelMagic,
                0,
                1,
                0));
        }
        var party = CreateCombatant(
            2,
            new(40, 10),
            CombatSide.Player,
            20);
        var random = new CountingRandom(1);
        var session = new CombatSession(
            [approacher, party],
            random,
            arenaMap: new OpenArena());
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(random));
        session.Start();
        session.BeginRound(0);
        Assert.Same(approacher, session.Current);
        random.D20Rolls = 0;

        var turn = coordinator.BeginTurn(
            session,
            new(HostileHitPointPercent: 100, HostileMoraleBase: 100));
        var steps = 0;
        while (turn.Next() is { } action)
        {
            if (action.Decision.Intent == CombatAiIntent.Move)
            {
                steps++;
            }
        }
        return (random.D20Rolls, steps);
    }

    // A party fighter (acting first) next to, or far from, a badly wounded
    // enemy, and a panicked enemy (combatai.pas:694-698, as in
    // FleeingAiUsesSourceFacingAndEscapesAtArenaEdge) in open ground.
    private static (
        CombatSession Session,
        CombatantState Fighter,
        CombatantState Fleer) CreateAttackThenFleeScenario(
            bool fighterAdjacent)
    {
        var fighter = CreateCombatant(
            1,
            new(10, 10),
            CombatSide.Player,
            50);
        fighter.Character.Abilities[Ability.Dexterity] = new(25, 25);
        fighter.SetPrimaryWeapon(new(2, 1, 4));
        var wounded = CreateCombatant(
            2,
            fighterAdjacent ? new(11, 10) : new(40, 10),
            CombatSide.Enemy,
            1);
        // Keeps the enemies' hit-point percentage (and so group morale,
        // combatai.pas:684-690) at 0.
        wounded.Character.MaximumHitPoints = 100;
        var fleer = CreateCombatant(
            3,
            fighterAdjacent ? new(5, 12) : new(0, 22),
            CombatSide.Enemy,
            1);
        fleer.Character.Identity.SetNpc(180);
        fleer.Character.CurrentHitPoints = 0;
        fleer.Character.Abilities[Ability.Dexterity] = new(16, 16);
        fleer.Character.Progression.MovementBase = 24;
        var session = new CombatSession(
            [fighter, wounded, fleer],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        return (session, fighter, fleer);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints,
        byte iconDimensions = 0,
        sbyte level = 0) =>
        new(
            new Character(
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
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
                Appearance = new()
                {
                    IconDimensions = iconDimensions,
                },
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    HighestLevel = level,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    // An NPC enemy with Slow (55) memorized, two cells from a party
    // fighter.
    private static (CombatSession Session, CombatantState Caster)
        CreateUnprofiledSpellCaster()
    {
        var caster = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Enemy,
            100);
        caster.Character.Identity.SetNpc(0xb3);
        // Slow is cast class 3: Intelligence above 8, and unarmoured
        // (MagicSpellRules.ClassCanCastSpell).
        caster.Character.Abilities[Ability.Intelligence] = new(9, 9);
        caster.Character.Spells.SetMemorized(1, new(SpellKind.Slow));
        caster.CanCast = true;
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Player,
            100);
        return (
            new CombatSession(
                [caster, target],
                new FixedRandom(7),
                arenaMap: new OpenArena()),
            caster);
    }

    // A party fighter holding an equipped device that casts Slow (55),
    // two cells from an enemy, as in UsesAndConsumesAiItemSpell.
    private static (CombatSession Session, CombatantState Actor, Item Item)
        CreateUnprofiledSpellDeviceUser()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            100);
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Enemy,
            100);
        var item = new Item(
            new(10),
            "Magic Device",
            new(1),
            new StandardItemData(1, 55, 0))
        {
            Equipped = true,
        };
        actor.Character.AddItem(item);
        return (
            new CombatSession(
                [actor, target],
                new FixedRandom(1),
                arenaMap: new OpenArena()),
            actor,
            item);
    }

    private static CombatEncounterCoordinator CreateUnprofiledSpellCoordinator(
        CombatSpellCatalog spells,
        int roll = 7) =>
        new(
            new CombatAttackCommand(new FixedRandom(roll)),
            spells,
            baseItems: new BaseItemCatalog(
            [
                new(
                    new(1),
                    new(
                        9,
                        0,
                        0,
                        0,
                        0,
                        1,
                        0,
                        0,
                        0,
                        0,
                        0,
                        0,
                        0,
                        0xff,
                        0)),
            ]));

    // Synthetic, cast at once.
    private static CombatSpellCatalog WithSyntheticUnprofiledSpellProfile() =>
        new([
            new(
                new(SpellKind.Slow),
                0,
                6,
                EffectMessage: "is Slowed",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // A device's effect is priority-checked as effect - 23 above
            // 56 (combatai.pas:236-240), so the device test needs an
            // unprofiled offensive spell of 56 or below: Slow (55).
        ]);

    private sealed class AlternatingRandom : IRandom
    {
        private bool low;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            low = !low;
            return low ? minimumInclusive : maximumInclusive;
        }
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class CountingRandom(int value) : IRandom
    {
        public int D20Rolls { get; set; }

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (minimumInclusive == 1 && maximumInclusive == 20)
            {
                D20Rolls++;
            }
            return Math.Clamp(value, minimumInclusive, maximumInclusive);
        }
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;

        public int GetBlockingLevel(CombatPosition position) => 0;

        public int GetClearance(CombatPosition position) => 1;

        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
