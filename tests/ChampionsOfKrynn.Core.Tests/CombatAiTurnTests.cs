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

/// <summary>
/// combatai.pas:67-113 CombatAiControl run one pass at a time: the
/// CheckKeystroke calls (lines 72, 105, 384), the opening's morale
/// messages and surrender.
/// </summary>
public sealed class CombatAiTurnTests
{
    // Lines 72 and 91-92: Space before anything else hands a quick-fight
    // party member back and its turn ends with no action (initiative 20,
    // lines 635-638).
    [Fact]
    public void SpaceAtTheOpeningEndsAQuickFightTurnWithoutActing()
    {
        var (session, player, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 1
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Empty(actions);
        Assert.True(turn.TookControl);
        Assert.Equal(1, reads);
        Assert.Equal(CombatSession.TurnFinishedInitiative, player.Initiative);
        Assert.Equal(0, player.Character.Runtime.QuickFight);
        Assert.Equal(new CombatPosition(1, 1), player.Position);
        Assert.False(player.Guarding);
    }

    // Reads: the opening (line 72), before the move/attack loop (105) and
    // AiMoveStep (384) precede the first step; the second step's AiMoveStep
    // check reads Space and returns without moving, and the loop stops at
    // initiative 20 (lines 505-506) without FinishRound.
    [Fact]
    public void SpaceDuringTheMovesStopsBeforeTheNextStep()
    {
        var (session, player, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 4
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Equal(2, actions.Count);
        Assert.Equal(CombatAiIntent.Move, actions[0].Decision.Intent);
        var step = Assert.IsType<CombatMoveResult>(actions[0].Movement);
        Assert.True(step.Moved);
        Assert.Equal(new CombatPosition(1, 1), step.From);
        Assert.Equal(new CombatPosition(2, 1), step.To);
        Assert.Equal(CombatAiIntent.Done, actions[1].Decision.Intent);
        Assert.Null(actions[1].Movement);
        Assert.All(actions, action => Assert.True(action.ComputerControlled));
        Assert.Equal(4, reads);
        Assert.True(turn.TookControl);
        Assert.Equal(new CombatPosition(2, 1), player.Position);
        Assert.Equal(CombatSession.TurnFinishedInitiative, player.Initiative);
        Assert.False(player.Guarding);
    }

    // Lines 628-638: during a computer creature's turn Space releases the
    // party, but the creature's own quick fight byte is untouched, so it
    // keeps acting.
    [Fact]
    public void SpaceDuringAnEnemyTurnReleasesThePartyAndTheEnemyActs()
    {
        var (session, player, enemy) = Create(enemyX: 10, enemyFirst: true);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(ReadKey: () =>
                    ++reads == 1
                        ? CombatAiKey.ReturnToManual
                        : CombatAiKey.None));

        var actions = Drain(turn);

        Assert.Same(enemy, turn.Creature);
        Assert.False(turn.TookControl);
        Assert.Equal(0, player.Character.Runtime.QuickFight);
        Assert.Contains(
            actions,
            action => action.Movement is { Moved: true });
    }

    // Lines 619-626: Alt-M toggles quick magic and prints its state on the
    // bottom line, before the turn's first action.
    [Fact]
    public void AltMTogglesMagicAndPrintsTheBottomLine()
    {
        var (session, _, _) = Create(enemyX: 10);
        var reads = 0;
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(
                session,
                new(
                    MagicEnabled: false,
                    ReadKey: () =>
                        ++reads == 1
                            ? CombatAiKey.ToggleMagic
                            : CombatAiKey.None));

        var first = turn.Next()!;

        Assert.True(turn.MagicEnabled);
        Assert.False(turn.TookControl);
        Assert.IsType<CombatCreatureInfoEvent>(first.LeadingEvents[0]);
        Assert.Equal(
            new CombatBottomLineEvent("Magic On"),
            first.LeadingEvents[1]);
    }

    // Lines 668-671 and 89: a turned creature is forced to flee; "flees in
    // panic" is not printed for it.
    [Fact]
    public void TurnedCreatureIsForcedToFlee()
    {
        var (session, _, enemy) = Create(enemyX: 10, enemyFirst: true);
        enemy.Panicked = true;

        var first = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session)
            .Next()!;

        Assert.True(enemy.Fleeing);
        var messages = first.LeadingEvents
            .OfType<CombatCreatureMessageEvent>()
            .ToArray();
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    enemy.Character.Identity.Id,
                    "is forced to flee",
                    Pause: true),
            ],
            messages);
    }

    // Lines 694-698 and 89-90: a failed check by a creature twice as fast
    // as the fastest enemy flees, and "flees in panic" is printed.
    [Fact]
    public void FailedMoraleFleesInPanic()
    {
        // combatst.pas:863: the hostile percentage the turn reads is the one
        // sampled at the start, so the wound is taken before it.
        var (session, _, enemy) = Create(
            enemyX: 10,
            enemyFirst: true,
            enemyHitPoints: 5);
        enemy.Character.Identity.SetNpc(0x80);
        enemy.Character.Progression.MovementBase = 24;

        var first = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session)
            .Next()!;

        Assert.True(enemy.Fleeing);
        Assert.Contains(
            new CombatCreatureMessageEvent(
                enemy.Character.Identity.Id,
                "flees in panic",
                Pause: true),
            first.LeadingEvents);
    }

    // Lines 699-701 and 91-92: an intelligent creature too slow to flee
    // (line 694: the player's 12 exceeds its 11) surrenders through
    // PutOutOfPlayWithStatus and its turn ends.
    [Fact]
    public void SlowIntelligentCreatureSurrenders()
    {
        // combatst.pas:863: the hostile percentage the turn reads is the one
        // sampled at the start, so the wound is taken before it.
        var (session, _, enemy) = Create(
            enemyX: 10,
            enemyFirst: true,
            enemyHitPoints: 5);
        enemy.Character.Progression.MovementBase = 11;
        enemy.Character.Identity.SetNpc(0x80);
        enemy.Character.Abilities[Ability.Intelligence] = new(10, 10);
        var turn = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session);

        var actions = Drain(turn);

        var action = Assert.Single(actions);
        Assert.Equal(CombatAiIntent.Done, action.Decision.Intent);
        Assert.Equal(
            [
                new CombatCreatureRemovedEvent(
                    enemy.Character.Identity.Id,
                    "Surrenders"),
            ],
            action.LeadingEvents.Skip(1));
        Assert.False(enemy.IsInPlay);
        Assert.Equal(CreatureStatus.Unconscious, enemy.Character.Status);
        Assert.Equal(0, enemy.Character.CurrentHitPoints);
        Assert.False(enemy.Fleeing);
    }

    // Lines 87-94: CheckMorale only sets the flee flag; SelectItemToUse is
    // still tried before the move/attack loop, so a creature forced to
    // flee uses its item instead of running.
    [Fact]
    public void FleeingCreatureStillUsesItsItemFirst()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player);
        player.Character.Runtime.QuickFight = 1;
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        var item = new Item(
            new(10),
            "Magic Device",
            new(1),
            new StandardItemData(1, 16, 0))
        {
            Equipped = true,
        };
        player.Character.AddItem(item);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(9, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0xff, 0)),
        ]);
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        player.Panicked = true;

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(7)),
                SourceCombatSpellCatalog.Create(),
                baseItems: baseItems)
            .BeginTurn(session));

        Assert.True(player.Fleeing);
        var action = Assert.Single(actions);
        Assert.Equal(CombatAiIntent.UseItem, action.Decision.Intent);
        Assert.Same(item, action.Decision.Item);
        Assert.Equal(new CombatPosition(1, 1), player.Position);
    }

    // Lines 491-503: AiMoveAttack lets a party creature bandage a dying
    // teammate (initiative 0) before its flee steps, so it does not run.
    [Fact]
    public void FleeingPartyCreatureBandagesBeforeRunning()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player);
        player.Character.Runtime.QuickFight = 1;
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var dying = CreateCombatant(3, new(1, 2), CombatSide.Player);
        var enemy = CreateCombatant(2, new(10, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [player, dying, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        dying.Character.CurrentHitPoints = 0;
        dying.Character.Status = CreatureStatus.Dying;
        player.Panicked = true;

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)))
            .BeginTurn(session, new(PartyFacing: 0)));

        Assert.True(player.Fleeing);
        Assert.Equal(CreatureStatus.Unconscious, dying.Character.Status);
        var action = Assert.Single(actions);
        Assert.Equal(CombatAiIntent.Done, action.Decision.Intent);
        Assert.Equal(new CombatPosition(1, 1), player.Position);
    }

    // combatai.pas:95-98: a queued spell resolves through CastSpell, whose
    // SelectCombatTargets (magic.pas:946) picks the target now, after the
    // delay: AcquireTarget(curChar, range, 0, 1) (cbtacts.pas:1087)
    // ignores the combat target the creature had when it began.
    [Fact]
    public void DelayedComputerCastPicksItsTargetWhenItResolves()
    {
        var (session, caster, gone, present) = DelayedFireball(
            presentAt: new(6, 1));
        caster.Target = gone;
        gone.Character.CurrentHitPoints = 0;
        gone.Character.Status = CreatureStatus.Dead;
        gone.Character.InPlay = false;

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var cast = Assert.Single(actions).Spell!.Cast;
        Assert.Equal(present.Character.Identity.Id, cast.Target);
        Assert.Contains(present.Character.Identity.Id, cast.AreaTargets!);
        // Decision CB-8e: the area aim (DKK cbtacts.pas:2063) picks a cell and leaves the combat target alone.
        Assert.Equal(gone.Character.Identity.Id, caster.TargetId);
        Assert.NotNull(cast.TargetPosition);
        Assert.Null(caster.QueuedSpell);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.Fireball));
    }

    // magic.pas:983-988: with no pick a computer caster (b nonzero)
    // prints 'Spell Aborted' and loses the spell; EndActions follows
    // (combatai.pas:98).
    [Fact]
    public void DelayedComputerCastWithNoTargetInRangeIsAborted()
    {
        var (session, caster, _, _) = DelayedFireball(
            presentAt: new(40, 1),
            goneAt: new(41, 1));

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var action = Assert.Single(actions);
        Assert.Null(action.Spell);
        Assert.Contains(
            action.Events,
            combatEvent => combatEvent is CombatBottomLineEvent
            {
                Text: "Spell Aborted",
            });
        Assert.Null(caster.QueuedSpell);
        Assert.Equal(0, caster.Initiative);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.Fireball));
    }

    /// <summary>
    /// A level-5 mage (Fireball range 10 + 5) on quick fight whose
    /// Fireball (47, castTime 3) began on an earlier action: spellCast is
    /// set and the turn comes back.
    /// </summary>
    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Gone,
        CombatantState Present) DelayedFireball(
            CombatPosition presentAt,
            CombatPosition? goneAt = null)
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        caster.Character.Runtime.QuickFight = 1;
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            5);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Fireball));
        var gone = CreateCombatant(2, goneAt ?? new(3, 1), CombatSide.Enemy);
        var present = CreateCombatant(3, presentAt, CombatSide.Enemy);
        var session = new CombatSession(
            [caster, gone, present],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        Assert.Same(caster, session.Current);
        caster.QueuedSpell = new(SpellKind.Fireball);
        caster.QueuedSpellSource = SpellCastSource.Memorized;
        return (session, caster, gone, present);
    }

    // 66 Cause Serious Wounds (gdconsts.pas:801-803: castTime 7, offensive
    // 1, range base 0, area 4). When the queued cast resolves,
    // SelectSpellTarget's computer branch (cbtacts.pas:1084-1098) takes
    // AcquireTarget(curChar, CalcSpellRange = 1, 0, 1): only an enemy
    // beside the caster. Effect 0 is not in helplessFx, so a helpless pick
    // is kept. SpellCauseSeriousWounds (magic.pas:1994-2002) then deals
    // RollDamageDice(2, 8) + 1 (deity not 4): 1 + 1 + 1 with every draw 1.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DelayedCauseSeriousWoundsStrikesTheEnemyBesideTheCaster(
        bool helpless)
    {
        var (session, caster, enemy) = DelayedCauseSeriousWounds(new(2, 1));
        if (helpless)
        {
            enemy.Character.AddEffect(
                new(KnownEffectIds.Paralyzed, 1, 9, 0));
            Assert.True(enemy.Character.IsHelpless());
        }

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var spell = Assert.Single(actions).Spell!;
        Assert.Equal(enemy.Character.Identity.Id, spell.Cast.Target);
        Assert.Equal(3, spell.AmountApplied);
        Assert.Equal(7, enemy.Character.CurrentHitPoints);
        Assert.Null(caster.QueuedSpell);
    }

    // The enemy stepped back during the delay: AcquireTarget finds no one
    // within range 1, so CastSpell (b nonzero) prints 'Spell Aborted' and
    // loses the spell (magic.pas:983-988).
    [Fact]
    public void DelayedCauseSeriousWoundsWithNoEnemyBesideIsAborted()
    {
        var (session, caster, enemy) = DelayedCauseSeriousWounds(new(3, 1));

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var action = Assert.Single(actions);
        Assert.Null(action.Spell);
        Assert.Contains(
            action.Events,
            combatEvent => combatEvent is CombatBottomLineEvent
            {
                Text: "Spell Aborted",
            });
        Assert.Equal(10, enemy.Character.CurrentHitPoints);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.CauseSeriousWounds));
    }

    /// <summary>
    /// A level-7 cleric on quick fight whose Cause Serious Wounds (66,
    /// castTime 7) began on an earlier action: spellCast is set and the
    /// turn comes back.
    /// </summary>
    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy) DelayedCauseSeriousWounds(
            CombatPosition enemyAt)
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        caster.Character.Runtime.QuickFight = 1;
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            7);
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CauseSeriousWounds));
        var enemy = CreateCombatant(2, enemyAt, CombatSide.Enemy);
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        Assert.Same(caster, session.Current);
        caster.QueuedSpell = new(SpellKind.CauseSeriousWounds);
        caster.QueuedSpellSource = SpellCastSource.Memorized;
        return (session, caster, enemy);
    }

    // 70 Sticks to Snakes (gdconsts.pas:813-815: castTime 7, offensive 1,
    // range base 3, area 4, effect 3). When the queued cast resolves,
    // SelectSpellTarget's computer branch (cbtacts.pas:1084-1098) takes
    // AcquireTarget(curChar, CalcSpellRange = 3, 0, 1). Effect 3 is not in
    // helplessFx (gdconsts.pas:561-562), so a helpless pick is kept.
    // SpellSticksToSnakes (magic.pas:2040-2049) adds effect 3 to a target
    // below level 6 and runs EffSticksToSnakes on it at once.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DelayedSticksToSnakesTakesTheEnemyWithinThree(bool helpless)
    {
        var (session, caster, enemy) = DelayedSticksToSnakes(new(4, 1));
        if (helpless)
        {
            enemy.Character.AddEffect(
                new(KnownEffectIds.Paralyzed, 1, 9, 0));
            Assert.True(enemy.Character.IsHelpless());
        }

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var action = Assert.Single(actions);
        Assert.Equal(enemy.Character.Identity.Id, action.Spell!.Cast.Target);
        Assert.True(enemy.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        Assert.Contains(
            action.Events,
            combatEvent => combatEvent is CombatEffectMessageEvent
            {
                Text: "is fighting with snakes",
            } message && message.Creature == enemy.Character.Identity.Id);
        Assert.Equal(0, enemy.Initiative);
        Assert.Null(caster.QueuedSpell);
    }

    // The enemy moved out of range 3 during the delay: AcquireTarget finds
    // no one, so CastSpell (b nonzero) prints 'Spell Aborted' and loses
    // the spell (magic.pas:983-988).
    [Fact]
    public void DelayedSticksToSnakesWithNoEnemyWithinThreeIsAborted()
    {
        var (session, caster, enemy) = DelayedSticksToSnakes(new(5, 1));

        var actions = Drain(new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(1)),
                SourceCombatSpellCatalog.Create())
            .BeginTurn(session));

        var action = Assert.Single(actions);
        Assert.Null(action.Spell);
        Assert.Contains(
            action.Events,
            combatEvent => combatEvent is CombatBottomLineEvent
            {
                Text: "Spell Aborted",
            });
        Assert.False(enemy.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.SticksToSnakes));
    }

    /// <summary>
    /// A level-7 cleric on quick fight whose Sticks to Snakes (70,
    /// castTime 7) began on an earlier action: spellCast is set and the
    /// turn comes back.
    /// </summary>
    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy) DelayedSticksToSnakes(
            CombatPosition enemyAt)
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        caster.Character.Runtime.QuickFight = 1;
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            7);
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.SticksToSnakes));
        var enemy = CreateCombatant(2, enemyAt, CombatSide.Enemy);
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        Assert.Same(caster, session.Current);
        caster.QueuedSpell = new(SpellKind.SticksToSnakes);
        caster.QueuedSpellSource = SpellCastSource.Memorized;
        return (session, caster, enemy);
    }

    private static List<CombatEncounterAction> Drain(CombatAiTurn turn)
    {
        var actions = new List<CombatEncounterAction>();
        while (turn.Next() is { } action)
        {
            actions.Add(action);
        }
        Assert.True(turn.Completed);
        return actions;
    }

    private static (CombatSession Session, CombatantState Player, CombatantState Enemy)
        Create(
            int enemyX,
            bool enemyFirst = false,
            byte? enemyHitPoints = null)
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player);
        player.Character.Runtime.QuickFight = 1;
        var enemy = CreateCombatant(2, new(enemyX, 1), CombatSide.Enemy);
        enemy.Character.Identity.SetNpc(0xB2);
        enemy.Character.Runtime.QuickFight = 1;
        (enemyFirst ? enemy : player).Character.Abilities[Ability.Dexterity] = new(25, 25);
        if (enemyHitPoints is { } hitPoints)
        {
            enemy.Character.CurrentHitPoints = hitPoints;
        }
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound(0);
        Assert.Same(enemyFirst ? enemy : player, session.Current);
        return (session, player, enemy);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var combatant = new CombatantState(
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
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);
        combatant.SetPrimaryWeapon(new(2, 1, 4));
        return combatant;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;

        public int GetBlockingLevel(CombatPosition position) => 0;

        public int GetClearance(CombatPosition position) => 1;

        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
