using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSpellCommandTests
{
    [Fact]
    public void ImmediateCastConsumesSpellAndEndsActions()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var command = CreateCommand(new(new(SpellKind.CureLightWounds), 0, 4));

        var result = command.Begin(session, caster, target, new(SpellKind.CureLightWounds));

        Assert.True(result.Completed);
        Assert.False(result.Delayed);
        Assert.Equal(
            new MemorizedSpell(new(SpellKind.CureLightWounds), true),
            caster.Character.Spells.Memorized[0]);
        Assert.Equal(0, caster.Initiative);
        Assert.Collection(
            Assert.IsAssignableFrom<IReadOnlyList<SpellPresentationEvent>>(
                result.PresentationEvents),
            message => Assert.Equal(
                SpellPresentationEventKind.CastMessage,
                message.Kind),
            facing => Assert.Equal(
                SpellPresentationEventKind.CasterFacesTarget,
                facing.Kind),
            projectile => Assert.Equal(
                SpellPresentationEventKind.ProjectileAnimation,
                projectile.Kind));
        Assert.Equal(caster.Position, result.PresentationEvents![2].Origin);
        Assert.Equal(target.Position, result.PresentationEvents[2].Destination);
    }

    [Fact]
    public void MemorizedCastUsesSourceCalculatedRange()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        target.MoveTo(new(19, 1));

        var result = CreateCommand(new(new(SpellKind.MagicMissile), 0, 1)).Begin(
            session,
            caster,
            target,
            new(SpellKind.MagicMissile));

        Assert.True(result.Completed);
    }

    [Fact]
    public void GroundCastRetainsPositionAndAreaTargets()
    {
        // cbtacts.pas:1128-1212; area nibbles 8..14 select a ground
        // position and collect creatures within the low-three-bit radius.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            5);
        caster.Character.Spells.SetMemorized(
            0,
            new(SpellKind.Fireball));
        var command = CreateCommand(
            new(
                new(SpellKind.Fireball),
                0,
                20,
                EffectKind: CombatSpellEffectKind.Damage));

        var result = command.BeginAtPosition(
            session,
            caster,
            target.Position,
            new(SpellKind.Fireball));

        Assert.True(result.Completed);
        Assert.Equal(
            target.Position,
            result.TargetPosition);
        Assert.Equal(
            [
                target.Character.Identity.Id,
                caster.Character.Identity.Id,
            ],
            result.AreaTargets);
        Assert.Equal(
            target.Position,
            result.PresentationEvents![2].Destination);
        Assert.Equal(
            new MemorizedSpell(new(SpellKind.Fireball), true),
            caster.Character.Spells.Memorized[0]);
    }

    // cbtacts.pas:1286-1291 CastSpellCombat: castTime div 3 = 0 casts at
    // once; otherwise PrintCreatureMessage(caster, 'Begins Casting', 10,
    // True). Every castTime 0-9 is checked.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void CastWithACastingTimeRecordsBeginsCasting(byte castTime)
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var command = CreateCommand(new(new(SpellKind.MagicMissile), castTime, 6));

        var begun = command.Begin(session, caster, target, new(SpellKind.MagicMissile));

        var delayed = castTime / 3 > 0;
        Assert.Equal(delayed, begun.Delayed);
        Assert.Equal(
            delayed
                ? [new CombatCreatureMessageEvent(
                    caster.Character.Identity.Id,
                    "Begins Casting",
                    Pause: true)]
                : Array.Empty<CombatEvent>(),
            session.TakeEvents());
    }

    [Fact]
    public void DelayedGroundCastIsAimedWhenItResolves()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            5);
        caster.Character.Spells.SetMemorized(
            0,
            new(SpellKind.Fireball));
        var command = CreateCommand(
            new(
                new(SpellKind.Fireball),
                6,
                20,
                EffectKind: CombatSpellEffectKind.Damage));

        var begun = command.BeginAtPosition(
            session,
            caster,
            target.Position,
            new(SpellKind.Fireball));
        Assert.True(begun.Delayed);
        // cbtacts.pas:1291.
        Assert.Equal(
            [new CombatCreatureMessageEvent(
                caster.Character.Identity.Id,
                "Begins Casting",
                Pause: true)],
            session.TakeEvents());
        // cbtacts.pas:1288-1300: no aim and no list when the cast begins.
        Assert.Null(begun.TargetPosition);
        Assert.Null(begun.AreaTargets);

        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        // magic.pas:946: the cell is aimed, and the radius list built
        // (cbtacts.pas:1201-1210), when the spell resolves.
        var completed =
            command.CompleteAtPosition(session, caster, target.Position);

        Assert.Equal(
            target.Position,
            completed.TargetPosition);
        Assert.Equal(
            [
                target.Character.Identity.Id,
                caster.Character.Identity.Id,
            ],
            completed.AreaTargets);
        Assert.Null(caster.QueuedSpell);
    }

    [Fact]
    public void GroundCastRejectsSingleCreatureSpell()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(
            0,
            new(SpellKind.MagicMissile));

        Assert.Throws<InvalidOperationException>(
            () => CreateCommand(
                    new(new(SpellKind.MagicMissile), 0, 6))
                .BeginAtPosition(
                    session,
                    caster,
                    target.Position,
                    new(SpellKind.MagicMissile)));
    }

    [Fact]
    public void ArmoredHumanMageCannotCastClassThreeSpellInCombat()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        caster.Character.Runtime.SetEquipped(
            2,
            new(
                new(10),
                "Armor",
                new(1),
                new StandardItemData(0, 0, 0)));
        caster.Character.Spells.SetMemorized(0, new(SpellKind.BurningHands));

        var exception = Assert.Throws<InvalidOperationException>(
            () => CreateCommand(new(new(SpellKind.BurningHands), 0, 6)).Begin(
                session,
                caster,
                target,
                new(SpellKind.BurningHands)));

        Assert.Equal(
            "This character cannot cast that spell in combat.",
            exception.Message);
        Assert.NotNull(caster.Character.Spells.Memorized[0]);
    }

    /// <summary>
    /// combatai.pas:266-272 gathers every memorized spell and line 294
    /// calls CastSpellCombat(chosenItem, 1), which skips SpellMenu's
    /// GenerateSpellList class filter (magic.pas:733-737) and calls
    /// magic.pas:907 CastSpell, which never checks ClassCanCastSpell.
    /// </summary>
    [Fact]
    public void ComputerCasterSkipsTheClassCheckForAMemorizedSpell()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        caster.Character.Runtime.SetEquipped(
            2,
            new(
                new(10),
                "Armor",
                new(1),
                new StandardItemData(0, 0, 0)));
        caster.Character.Spells.SetMemorized(0, new(SpellKind.BurningHands));
        Assert.False(MagicSpellRules.ClassCanCastSpell(
            caster.Character,
            new(SpellKind.BurningHands),
            inCombat: true));

        var outcome = CreateCommand(new(new(SpellKind.BurningHands), 0, 6)).Begin(
            session,
            caster,
            target,
            new(SpellKind.BurningHands),
            computerCaster: true);

        Assert.True(outcome.Succeeded);
        Assert.True(outcome.Completed);
        Assert.Equal(new SpellId(SpellKind.BurningHands), outcome.Spell);
    }

    [Fact]
    public void DelayedCastQueuesReordersAndCompletesLater()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var command = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6));

        var combatTarget = caster.Target;
        var begun = command.Begin(session, caster, target, new(SpellKind.MagicMissile));

        Assert.True(begun.Delayed);
        Assert.False(begun.Completed);
        Assert.Equal(new SpellId(SpellKind.MagicMissile), caster.QueuedSpell);
        // cbtacts.pas:1291 sets only spellCast; the aim waits for CastSpell.
        Assert.Equal(combatTarget, caster.Target);
        Assert.Equal(4, caster.Initiative);

        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        Assert.Null(command.ResumeQueued(session, caster));
        caster.Target = null;
        var completed = command.Complete(session, caster, target);

        Assert.True(completed.Completed);
        // cbtacts.pas:1072: the aim leaves the pick in the combat target.
        Assert.Equal(target.Character.Identity.Id, caster.TargetId);
        Assert.Null(caster.QueuedSpell);
        Assert.Equal(
            new MemorizedSpell(new(SpellKind.MagicMissile), true),
            caster.Character.Spells.Memorized[0]);
    }

    // magic.pas:935-941: the effect-74 miscast is rolled in CastSpell,
    // which a delayed cast reaches only when it resolves (cbtacts.pas:
    // 1284-1300, combat.pas:238-242): no roll when it begins, then a
    // miscast before the aim that keeps the spell memorized.
    [Fact]
    public void DelayedCastRollsTheMiscastWhenItResolves()
    {
        var (session, caster, _) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        caster.Character.AddEffect(
            new(KnownEffectIds.RandomDispelMagic, 10, 1, 0));
        var random = new SequenceRandom(1);
        var command = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6), random);

        var begun = command.BeginDelayed(session, caster, new(SpellKind.MagicMissile));

        Assert.True(begun.Delayed);
        Assert.Equal(1, random.Remaining);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var miscast = command.ResumeQueued(session, caster);

        Assert.NotNull(miscast);
        Assert.False(miscast!.Succeeded);
        Assert.Equal("The spell miscasts.", miscast.FailureReason);
        Assert.Equal(0, random.Remaining);
        Assert.Null(caster.QueuedSpell);
        Assert.Equal(0, caster.Initiative);
        Assert.Contains(
            caster.Character.Spells.Memorized,
            slot => slot?.Spell == new SpellId(SpellKind.MagicMissile));
    }

    // magic.pas:983-988: 'Spell Aborted' on the bottom line, and the
    // memorized spell is lost.
    [Fact]
    public void AbortedQueuedCastLosesTheSpell()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var command = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6));
        command.Begin(session, caster, target, new(SpellKind.MagicMissile));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        _ = session.TakeEvents();

        var aborted = command.AbortQueued(session, caster);

        Assert.True(aborted.Aborted);
        Assert.Equal(
            [new CombatBottomLineEvent("Spell Aborted")],
            session.TakeEvents());
        Assert.Null(caster.QueuedSpell);
        Assert.Equal(0, caster.Initiative);
        Assert.Equal(
            new MemorizedSpell(new(SpellKind.MagicMissile), true),
            caster.Character.Spells.Memorized[0]);
    }

    // cbtacts.pas:1201-1210 runs when the spell resolves (magic.pas:946):
    // a creature that walks into the radius during the delay is hit.
    [Fact]
    public void DelayedAreaListIsBuiltWhenTheSpellResolves()
    {
        var (session, caster, target) = CreateEncounter();
        var passer = CreateCombatant(3, new(20, 10), CombatSide.Enemy);
        session = Restart(caster, target, passer);
        caster.Initiative = 10;
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            5);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Fireball));
        var command = CreateCommand(
            new(
                new(SpellKind.Fireball),
                6,
                20,
                EffectKind: CombatSpellEffectKind.Damage));
        command.Begin(session, caster, target, new(SpellKind.Fireball));
        passer.MoveTo(new(target.Position.X, target.Position.Y + 1));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var completed = command.Complete(session, caster, target);

        Assert.Contains(passer.Character.Identity.Id, completed.AreaTargets!);
    }

    [Fact]
    public void RandomDispelMagicCanMiscastWithoutConsumingSource()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        caster.Character.AddEffect(
            new(KnownEffectIds.RandomDispelMagic, 10, 1, 0));

        var result = CreateCommand(
            new(new(SpellKind.MagicMissile), 0, 6),
            new FixedRandom(1))
            .Begin(session, caster, target, new(SpellKind.MagicMissile));

        Assert.False(result.Succeeded);
        Assert.False(result.Completed);
        Assert.NotNull(caster.Character.Spells.Memorized[0]);
        Assert.Contains("miscasts", result.PresentationEvents![0].Text);
    }

    [Fact]
    public void AcceptedCombatCastRemovesEveryInvisibilityCopy()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        caster.Character.AddEffect(
            new(KnownEffectIds.Invisibility, 10, 1, 0));
        caster.Character.AddEffect(
            new(KnownEffectIds.Invisibility, 10, 1, 0));

        var command = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6));
        command.Begin(session, caster, target, new(SpellKind.MagicMissile));

        // cbtacts.pas:1288-1300: a delayed cast only begins; CastSpell's
        // RemoveInvisibility (magic.pas:963) runs when it resolves.
        Assert.Equal(
            2,
            caster.Character.Effects.Count(
                effect => effect.Id == KnownEffectIds.Invisibility));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        command.Complete(session, caster, target);

        Assert.DoesNotContain(
            caster.Character.Effects,
            effect => effect.Id == KnownEffectIds.Invisibility);
    }

    [Fact]
    public void CanceledTargetCanRetryOrAbortWithSourceConsumption()
    {
        var (_, caster, _) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var command = CreateCommand(new(new(SpellKind.MagicMissile), 0, 6));

        var retry = command.ResolveCanceledTarget(
            caster,
            new(SpellKind.MagicMissile),
            SpellCastSource.Memorized);
        Assert.True(retry.RetryTargetSelection);
        Assert.NotNull(caster.Character.Spells.Memorized[0]);

        var aborted = command.ResolveCanceledTarget(
            caster,
            new(SpellKind.MagicMissile),
            SpellCastSource.Memorized,
            abortConfirmed: true);

        Assert.True(aborted.Aborted);
        Assert.True(caster.Character.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void ScrollCastUsesItemRangeAndDoesNotRequireMemorization()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        target.MoveTo(new(21, 1));
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)));
        caster.Character.AddItem(scroll);

        var result = CreateCommand(new(new(SpellKind.MagicMissile), 0, 6)).Begin(
            session,
            caster,
            target,
            new(SpellKind.MagicMissile),
            SpellCastSource.FromItem(scroll));

        Assert.True(result.Completed);
        Assert.Empty(caster.Character.Inventory);
        Assert.Equal(
            SpellCastSourceKind.Item,
            result.Source!.Kind);
        // magic.pas:943-944 prints "casts" only while usingItemFlag is 0;
        // UseItem sets it before CastSpell (viewchar.pas:791), and the
        // facing and moving icon still run (magic.pas:946-962).
        Assert.Collection(
            Assert.IsAssignableFrom<IReadOnlyList<SpellPresentationEvent>>(
                result.PresentationEvents),
            facing => Assert.Equal(
                SpellPresentationEventKind.CasterFacesTarget,
                facing.Kind),
            projectile => Assert.Equal(
                SpellPresentationEventKind.ProjectileAnimation,
                projectile.Kind));
    }

    [Fact]
    public void SpellOnTheCastersOwnCellHasNoProjectile()
    {
        // charhlp.pas CombatAnimateMovingIcon exits before drawing when the
        // path has fewer than two steps, as from a cell to itself.
        var (session, caster, _) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));

        var result = CreateCommand(new(new(SpellKind.CureLightWounds), 0, 4)).Begin(
            session,
            caster,
            caster,
            new(SpellKind.CureLightWounds));

        Assert.DoesNotContain(
            result.PresentationEvents!,
            presentation => presentation.Kind ==
                SpellPresentationEventKind.ProjectileAnimation);
        Assert.Contains(
            result.PresentationEvents!,
            presentation => presentation.Kind ==
                SpellPresentationEventKind.CastMessage);
    }

    [Fact]
    public void DelayedScrollCastQueuesItemUntilCompletion()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)));
        caster.Character.AddItem(scroll);
        var source = SpellCastSource.FromItem(scroll);

        var begun = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6)).Begin(
            session,
            caster,
            target,
            new(SpellKind.MagicMissile),
            source);

        Assert.True(begun.Delayed);
        Assert.Same(scroll, caster.QueuedSpellSource!.Item);
        Assert.Single(caster.Character.Inventory);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var completed = CreateCommand(new(new(SpellKind.MagicMissile), 6, 6))
            .Complete(session, caster, target);

        Assert.True(completed.Completed);
        Assert.Empty(caster.Character.Inventory);
        Assert.Null(caster.QueuedSpellSource);
    }

    [Fact]
    public void InterruptedDelayedScrollCastKeepsScrollButClearsQueuedSource()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)));
        caster.Character.AddItem(scroll);
        CreateCommand(new(new(SpellKind.MagicMissile), 6, 6)).Begin(
            session,
            caster,
            target,
            new(SpellKind.MagicMissile),
            SpellCastSource.FromItem(scroll));

        var interruption = CombatDamageService.Apply(caster, 1);

        Assert.Equal(new SpellId(SpellKind.MagicMissile), interruption.SpellInterrupted);
        Assert.Null(caster.QueuedSpell);
        Assert.Null(caster.QueuedSpellSource);
        Assert.Single(caster.Character.Inventory);
    }

    [Fact]
    public void RejectsCampOnlySpell()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var command = CreateCommand(new(new(SpellKind.CureLightWounds), 0, 4, false));

        Assert.Throws<InvalidOperationException>(
            () => command.Begin(session, caster, target, new(SpellKind.CureLightWounds)));
    }

    [Fact]
    public void DamageInterruptsPendingCastAndConsumesSpell()
    {
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        CreateCommand(new(new(SpellKind.MagicMissile), 6, 6))
            .Begin(session, caster, target, new(SpellKind.MagicMissile));
        target.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 10,
            MovementBase = 12,
        };
        target.SetPrimaryWeapon(new(2, 1, 4));
        var attack = new CombatAttackCommand(new SequenceRandom(20, 1));

        var result = attack.ExecuteOpportunity(session, target, caster);

        Assert.Equal(new SpellId(SpellKind.MagicMissile), result.SpellInterrupted);
        Assert.Null(caster.QueuedSpell);
        Assert.False(caster.CanCast);
        Assert.Equal(
            new MemorizedSpell(new(SpellKind.MagicMissile), true),
            caster.Character.Spells.Memorized[0]);
    }

    // cbtacts.pas:1216-1247: the separate picks are the spell's targets in
    // pick order, aimed at the last pick (lines 1228-1229).
    [Fact]
    public void PickedTargetsBecomeTheCastsTargetsInOrder()
    {
        var (session, caster, first) = CreateEncounter();
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        session = Restart(caster, first, second);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));

        var result = CreateCommand(new(new(SpellKind.MagicMissile), 0, 1)).Begin(
            session,
            caster,
            first,
            new(SpellKind.MagicMissile),
            pickedTargets: [second, first]);

        Assert.True(result.Completed);
        Assert.Equal(
            [second.Character.Identity.Id, first.Character.Identity.Id],
            result.AreaTargets);
        Assert.Equal(first.Position, result.PresentationEvents![2].Destination);
    }

    // magic.pas:946: a delayed cast takes its picks when it resolves;
    // picks offered when it begins are not used.
    [Fact]
    public void DelayedCastTakesItsPicksWhenItResolves()
    {
        var (session, caster, first) = CreateEncounter();
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        session = Restart(caster, first, second);
        caster.Initiative = 10;
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var command = CreateCommand(new(new(SpellKind.MagicMissile), 9, 1));

        var begun = command.Begin(
            session,
            caster,
            second,
            new(SpellKind.MagicMissile),
            pickedTargets: [first, second]);
        Assert.True(begun.Delayed);
        Assert.Null(begun.AreaTargets);

        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var completed = command.Complete(
            session,
            caster,
            first,
            [second, first]);
        Assert.Equal(
            [second.Character.Identity.Id, first.Character.Identity.Id],
            completed.AreaTargets);
    }

    // Type 5 casts with no pick (line 1124): an empty target list.
    [Fact]
    public void EmptyPickListCastsOnNothing()
    {
        var (session, caster, _) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));

        var result = CreateCommand(new(new(SpellKind.MagicMissile), 0, 1)).Begin(
            session,
            caster,
            caster,
            new(SpellKind.MagicMissile),
            pickedTargets: []);

        Assert.True(result.Completed);
        Assert.Empty(result.AreaTargets!);
    }

    private static CombatSession Restart(params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatSpellCommand CreateCommand(
        CombatSpellProfile profile,
        IRandom? random = null) =>
        new(new CombatSpellCatalog([profile]), random);

    private static (CombatSession, CombatantState, CombatantState) CreateEncounter()
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var target = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return (session, caster, target);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var character =
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Mage,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new() { MovementBase = 12 },
            };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Remaining => values.Length - index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
