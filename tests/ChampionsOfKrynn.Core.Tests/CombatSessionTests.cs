using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSessionTests
{
    [Fact]
    public void TurnOnAutoSetsQuickFightAndDropsOnlySameSideTarget()
    {
        var actor = CreateCombatant(1, new(1, 1));
        var ally = CreateCombatant(2, new(2, 1));
        var enemy = CreateCombatant(
            3,
            new(3, 1),
            CombatSide.Enemy);
        var session = new CombatSession(
            [actor, ally, enemy],
            new FixedRandom(1));
        Assert.True(session.SetTarget(
            actor.Character.Identity.Id,
            ally.Character.Identity.Id,
            allowSameSide: true));

        session.TurnOnAuto(actor.Character.Identity.Id);

        Assert.Equal((byte)1, actor.Character.Runtime.QuickFight);
        Assert.Null(actor.Target);
        Assert.True(session.SetTarget(
            actor.Character.Identity.Id,
            enemy.Character.Identity.Id));
        session.TurnOnAuto(actor.Character.Identity.Id);
        Assert.Equal(enemy.Character.Identity.Id, actor.TargetId);
    }

    [Theory]
    [InlineData(CreatureStatus.Running, 10)]
    [InlineData(CreatureStatus.Gone, 0)]
    public void PutOutOfPlayUsesSourceStatusHpAndActionRules(
        CreatureStatus status,
        int expectedHitPoints)
    {
        // fxengine.pas:658-677: non-Running statuses zero HP and
        // EndActions triggers HP-zero effect removal.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.CurrentHitPoints = 10;
        combatant.Character.AddEffect(new(
            KnownEffectIds.Silence,
            0,
            1,
            1));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Start();
        combatant.Initiative = 5;
        combatant.Movement = 10;
        combatant.Guarding = true;

        var changed = session.PutOutOfPlayWithStatus(
            combatant,
            status);

        Assert.True(changed);
        Assert.False(combatant.IsInPlay);
        Assert.Equal(status, combatant.Character.Status);
        Assert.Equal(
            expectedHitPoints,
            combatant.Character.CurrentHitPoints);
        Assert.Equal(0, combatant.Initiative);
        Assert.Equal(0, combatant.Movement);
        Assert.False(combatant.Guarding);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Silence));
        Assert.False(session.PutOutOfPlayWithStatus(
            combatant,
            status));
    }

    [Fact]
    public void PartyMemberPlacedOutOfPlayBecomesABodyUnlessDueling()
    {
        // combatst.pas:776-787: an out-of-play party member becomes a
        // body on its cell unless duelFlag is set; nonparty creatures
        // leave none.
        var fallen = CreateCombatant(1, new(3, 3));
        var standing = CreateCombatant(2, new(4, 3));
        var enemy = CreateCombatant(3, new(9, 3), CombatSide.Enemy);
        fallen.Character.Status = CreatureStatus.Dying;
        fallen.Character.InPlay = false;
        enemy.Character.Status = CreatureStatus.Dead;
        enemy.Character.InPlay = false;
        var dueling = new CombatSession(
            [fallen, standing, enemy],
            new FixedRandom(1));
        dueling.RecordStartingBodies(duel: true);
        Assert.Empty(dueling.DownedBodies);

        var session = new CombatSession(
            [fallen, standing, enemy],
            new FixedRandom(1));
        session.RecordStartingBodies();

        var body = Assert.Single(session.DownedBodies);
        Assert.Equal(fallen.Character.Identity.Id, body.Creature);
        Assert.Equal(
            CombatTerrainKind.Corpse,
            session.Terrain.GetTerrain(fallen.Position));
    }

    [Fact]
    public void DownedBodyIsFoundOnItsCorpseCellAndMayBeTargeted()
    {
        var caster = CreateCombatant(1, new(3, 3));
        var fallen = CreateCombatant(2, new(4, 3));
        var session = new CombatSession(
            [caster, fallen],
            new FixedRandom(1));
        session.Start();
        fallen.Character.Status = CreatureStatus.Dead;
        fallen.Character.InPlay = false;
        session.ResolveHitPointZeroEffects(fallen);

        // cbtacts.pas:1646-1653: an empty corpse cell names its body.
        Assert.Same(fallen, session.FindDownedBodyAt(new(4, 3)));
        Assert.Null(session.FindDownedBodyAt(new(5, 3)));
        Assert.Null(session.FindDownedBodyAt(new(3, 3)));
        // cbtacts.pas:654-674: CanTarget has no in-play test.
        Assert.False(session.CanTarget(
            caster.Character.Identity.Id,
            fallen.Character.Identity.Id,
            allowSameSide: true));
        Assert.True(session.CanTarget(
            caster.Character.Identity.Id,
            fallen.Character.Identity.Id,
            allowSameSide: true,
            allowDownedBody: true));

        // A creature standing on the cell hides the body.
        caster.MoveTo(new(4, 3));
        Assert.Null(session.FindDownedBodyAt(new(4, 3)));
    }

    [Fact]
    public void ResolveHitPointZeroRecordsPartyBodyAndCorpseTerrainOnce()
    {
        var combatant = CreateCombatant(1, new(3, 3));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Start();
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Movement = 8;
        combatant.Initiative = 4;
        combatant.Guarding = true;
        combatant.QueuedSpell = new(SpellKind.MagicMissile);

        session.ResolveHitPointZeroEffects(combatant);
        session.ResolveHitPointZeroEffects(combatant);

        var body = Assert.Single(session.DownedBodies);
        Assert.Equal(combatant.Character.Identity.Id, body.Creature);
        Assert.Equal(combatant.Position, body.Position);
        Assert.Equal(CombatTerrainKind.Normal, body.UnderlyingTerrain);
        Assert.Equal(
            CombatTerrainKind.Corpse,
            session.Terrain.GetTerrain(combatant.Position));
        Assert.Equal(0, combatant.Initiative);
        Assert.Equal(0, combatant.Movement);
        Assert.False(combatant.Guarding);
        // Decision CM-6 (user, 2026-12-24): as in DKK, the queued spell is kept.
        Assert.Equal(new SpellId(SpellKind.MagicMissile), combatant.QueuedSpell);
    }

    [Fact]
    public void ABodyInAStinkingCloudCoversTheGroundBeneath()
    {
        var combatant = CreateCombatant(1, new(3, 3));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Start();
        session.Terrain.CreateCloud(combatant.Character.Identity.Id, CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;

        session.ResolveHitPointZeroEffects(combatant);

        // Decision CM-5 (user, 2026-12-24): as in DKK, the ground beneath is saved; the cell still shows the cloud.
        var body = Assert.Single(session.DownedBodies);
        Assert.Equal(
            CombatTerrainKind.Normal,
            body.UnderlyingTerrain);
        Assert.Equal(
            CombatTerrainKind.StinkingCloud,
            session.Terrain.GetTerrain(combatant.Position));
    }

    [Fact]
    public void BeginsRoundInDescendingInitiativeOrder()
    {
        var random = new SequenceRandom(5, 2);
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        first.Character.Abilities[Ability.Dexterity] = new(10, 10);
        second.Character.Abilities[Ability.Dexterity] = new(10, 10);
        var session = new CombatSession([first, second], random);
        session.Start();

        session.BeginRound();

        Assert.Same(first, session.Order[0]);
        Assert.Same(second, session.Order[1]);
        Assert.Equal(1, session.Round);
    }

    [Fact]
    public void InitiativeInsertionSearchPreservesSourceFirstSixtyFourDefect()
    {
        // combat.pas:140-181 seeks an insertion point only in slots 1..64,
        // then shifts the displaced tail through slot 72.
        var combatants = Enumerable
            .Range(1, 66)
            .Select(id => CreateCombatant(
                id,
                new((id - 1) % 50, (id - 1) / 50)))
            .ToArray();
        var session = new CombatSession(
            combatants,
            new FixedRandom(2));

        session.Start();
        session.BeginRound();

        Assert.Equal(66, session.Order[64].Character.Identity.Id.Value);
        Assert.Equal(65, session.Order[65].Character.Identity.Id.Value);
    }

    [Fact]
    public void ResolvesInitiativeTiesThroughInjectedRandomness()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, second], new SequenceRandom(4, 4, 1));
        session.Start();

        session.BeginRound();

        Assert.Same(second, session.Order[0]);
    }

    // cbtacts.pas:232, "(hostile + 1) and surpriseMask": bit 0 is the party's side, bit 1 the enemies'.
    [Fact]
    public void SurpriseCanRemovePlayerInitiative()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        player.Character.Abilities[Ability.Dexterity] = new(10, 10);
        enemy.Character.Abilities[Ability.Dexterity] = new(10, 10);
        var session = new CombatSession([player, enemy], new FixedRandom(2));
        session.Start();

        session.BeginRound(surpriseMask: 1);

        Assert.Equal(0, player.Initiative);
        Assert.Equal(2, enemy.Initiative);
    }

    [Fact]
    public void EnemySurpriseUsesTheSecondBit()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        player.Character.Abilities[Ability.Dexterity] = new(10, 10);
        enemy.Character.Abilities[Ability.Dexterity] = new(10, 10);
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(2));
        session.Start();

        session.BeginRound(surpriseMask: 2);

        Assert.Equal(2, player.Initiative);
        Assert.Equal(0, enemy.Initiative);
    }

    [Fact]
    public void InitializesCombatRuntimeFromMappedCharacterFields()
    {
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.CurrentMovement = 9;
        character.Runtime.FrontArmorClass = 15;
        character.Runtime.RearArmorClass = 13;
        character.Runtime.AdjustedThac0 = 14;
        character.Runtime.Attacks = 3;
        character.Runtime.SecondaryAttacks = 2;
        character.Runtime.AttackLevel = 4;
        character.Runtime.LevelUndead = 2;
        var combatant = new CombatantState(
            character,
            CombatSide.Enemy,
            new(1, 1),
            false);

        Assert.Equal(18, combatant.Movement);
        Assert.Equal(15, combatant.FrontArmorClass);
        Assert.Equal(13, combatant.RearArmorClass);
        Assert.Equal(14, combatant.EffectiveThac0);
        Assert.Equal(3, combatant.PrimaryHalfAttackRate);
        Assert.Equal(2, combatant.Character.Runtime.SecondaryAttacks);
        Assert.Equal(4, combatant.SweepTargets);
        Assert.Equal(2, combatant.UndeadLevel);
    }

    [Fact]
    public void BeginRoundResetsSweepBudgetFromRuntimeAttackLevel()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Runtime.AttackLevel = 4;
        combatant.SweepTargets = 1;
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();

        session.BeginRound();

        Assert.Equal(4, combatant.SweepTargets);
    }

    [Fact]
    public void StartInitializesCombatRecordStateButPreservesPlacement()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Initiative = 5;
        combatant.AttackForm = 2;
        combatant.SweepTargets = 3;
        combatant.Movement = 10;
        combatant.Guarding = true;
        combatant.Attacked = true;
        combatant.Target = CombatSessionTestCreatures.Absent(99);
        combatant.DyingTurns = 8;
        combatant.AttacksTaken = 2;
        combatant.Panicked = true;
        combatant.TurnAttempts = 3;
        combatant.AttackAngles = 4;
        combatant.Fleeing = true;
        combatant.AiStance = 7;
        combatant.Facing = GridDirection.West;
        var session = new CombatSession([combatant], new FixedRandom(1));

        session.Start();

        Assert.Equal(0, combatant.Initiative);
        Assert.Equal(0, combatant.AttackForm);
        Assert.Equal(0, combatant.SweepTargets);
        Assert.Equal(0, combatant.Movement);
        Assert.False(combatant.Guarding);
        Assert.False(combatant.Attacked);
        Assert.Null(combatant.Target);
        Assert.Equal(0, combatant.DyingTurns);
        Assert.Equal(0, combatant.AttacksTaken);
        Assert.False(combatant.Panicked);
        Assert.Equal(0, combatant.TurnAttempts);
        Assert.Equal(0, combatant.AttackAngles);
        Assert.False(combatant.Fleeing);
        Assert.Equal(0, combatant.AiStance);
        Assert.Equal(GridDirection.West, combatant.Facing);
        Assert.Equal(new CombatPosition(1, 1), combatant.Position);
    }

    [Fact]
    public void StartDispatchesConditionEightForEveryCombatant()
    {
        // combatst.pas:857-861 runs condition 8 once for every party-list
        // creature before combat UI initialization.
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        player.Character.AddEffect(new(
            KnownEffectIds.Displaced,
            0,
            0x10,
            0));
        player.Character.AddEffect(new(
            KnownEffectIds.RenewInvisibility,
            0,
            1,
            0));
        enemy.Character.AddEffect(new(
            KnownEffectIds.FrightenAllEnemies,
            0,
            1,
            0));
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1));

        session.Start();

        Assert.Equal(
            0,
            Assert.Single(
                player.Character.Effects,
                effect =>
                    effect.Id == KnownEffectIds.Displaced).Strength);
        Assert.True(player.Character.HasEffect(
            KnownEffectIds.Invisibility));
        Assert.True(player.Character.HasEffect(KnownEffectIds.Fear));
        Assert.True(player.Panicked);
    }

    [Fact]
    public void StartRepeatsFrightenAllEnemiesForConditionTwentyFour()
    {
        // combatst.pas:859 calls condition 8, then combat.pas:108-113
        // calls condition 24 after CombatStart completes.
        var emitter = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        emitter.Character.AddEffect(new(
            KnownEffectIds.FrightenAllEnemies,
            0,
            1,
            0));
        enemy.Character.Progression.HighestLevel = 4;
        enemy.Character.SavingThrows.Set(4, 20);
        var session = new CombatSession(
            [emitter, enemy],
            new SequenceRandom(20, 1));

        session.Start();

        Assert.True(enemy.Character.HasEffect(
            KnownEffectIds.AttackPenaltyOne));
    }

    [Theory]
    [InlineData(0, 3, 3, true)]
    [InlineData(1, 3, 3, false)]
    [InlineData(1, 4, 4, true)]
    [InlineData(2, 3, 4, false)]
    [InlineData(3, 4, 3, false)]
    [InlineData(4, 4, 4, false)]
    [InlineData(130, 3, 4, false)]
    public void BeginRoundDisablesCastingWhenIconFootprintHasStinkingCloud(
        byte iconDimensions,
        int cloudX,
        int cloudY,
        bool expectedCanCast)
    {
        var combatant = CreateCombatant(1, new(3, 3));
        combatant.Character.Appearance = new()
        {
            IconDimensions = iconDimensions,
        };
        var arena = new FixedArenaMap(
            new(20, 20),
            1,
            new(cloudX, cloudY));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            arenaMap: arena);
        session.Start();

        session.BeginRound();

        Assert.Equal(expectedCanCast, combatant.CanCast);
    }

    [Fact]
    public void BeginRoundRejectsUnsupportedIconSizeForTerrainProbe()
    {
        var combatant = CreateCombatant(1, new(3, 3));
        combatant.Character.Appearance = new()
        {
            IconDimensions = 5,
        };
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            arenaMap: new FixedArenaMap(new(20, 20), 1));
        session.Start();

        Assert.Throws<ArgumentOutOfRangeException>(() => session.BeginRound());
    }

    [Fact]
    public void BeginRoundUsesOwnedTerrainOverlayForCloudCastingVeto()
    {
        var combatant = CreateCombatant(1, new(3, 3));
        combatant.Character.Appearance = new()
        {
            IconDimensions = 1,
        };
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Terrain.CreateCloud(new(2), CombatTerrainKind.StinkingCloud, combatant.Position, 3);

        session.Start();
        session.BeginRound();

        Assert.False(combatant.CanCast);
    }

    [Fact]
    public void BeginRoundDoesNotProbeOutOfPlayCombatantFootprints()
    {
        var combatant = CreateCombatant(1, new(3, 3));
        combatant.Character.InPlay = false;
        combatant.Character.Appearance = new()
        {
            IconDimensions = 5,
        };
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            arenaMap: new FixedArenaMap(new(20, 20), 1));
        session.Start();

        session.BeginRound();

        Assert.True(combatant.CanCast);
    }

    [Fact]
    public void OutOfPlayCombatantReceivesNoInitiative()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.InPlay = false;
        var session = new CombatSession([combatant], new FixedRandom(6));
        session.Start();

        session.BeginRound();

        Assert.Equal(0, combatant.Initiative);
    }

    [Fact]
    public void RejectsDuplicateCombatantCells()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(1, 1));

        Assert.Throws<ArgumentException>(
            () => new CombatSession([first, second], new FixedRandom(1)));
    }

    [Fact]
    public void PositionEnforcesArenaBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(50, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(0, 25));
    }

    [Fact]
    public void TargetEligibilityRequiresInPlayOppositionExceptForSelf()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession([player, enemy], new FixedRandom(1));

        Assert.True(session.CanTarget(player.Character.Identity.Id, enemy.Character.Identity.Id));
        Assert.True(session.CanTarget(player.Character.Identity.Id, player.Character.Identity.Id));
        enemy.Character.InPlay = false;
        Assert.False(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));
    }

    [Fact]
    public void SelfTargetingBypassesInPlayAndEffectVetoChecks()
    {
        var player = CreateCombatant(1, new(1, 1));
        player.Character.InPlay = false;
        player.Character.AddEffect(new(KnownEffectIds.Blinking, 0, 1, 0));
        var session = new CombatSession([player], new FixedRandom(1));

        // cbtacts.pas:658-663 returns true for attacker == target first.
        Assert.True(session.CanTarget(
            player.Character.Identity.Id,
            player.Character.Identity.Id));
    }

    [Fact]
    public void HostileHitPointPercentUsesLiveHpAndAllHostileMaximumHp()
    {
        var active = CreateCombatant(1, new(1, 1), CombatSide.Enemy);
        active.Character.CurrentHitPoints = 3;
        active.Character.MaximumHitPoints = 10;
        var disabled = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        disabled.Character.CurrentHitPoints = 10;
        disabled.Character.MaximumHitPoints = 10;
        disabled.Character.InPlay = false;
        var session = new CombatSession([active, disabled], new FixedRandom(1));

        // cbtacts.pas:1415-1434 includes all hostile max HP but current HP
        // only for creatures still in play, flooring the percentage to 5s.
        Assert.Equal(15, session.CalculateHostileHitPointPercent(100));
    }

    [Fact]
    public void HostileHitPointPercentRetainsPreviousValueWithoutHostileMaximumHp()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var session = new CombatSession([player], new FixedRandom(1));

        Assert.Equal(47, session.CalculateHostileHitPointPercent(47));
    }

    [Fact]
    public void HostileHitPointPercentUsesSourceWordProductWrap()
    {
        var hostiles = new List<CombatantState>();
        for (var index = 0; index < 13; index++)
        {
            var hostile = CreateCombatant(
                index + 1,
                new(index, 1),
                CombatSide.Enemy);
            hostile.Character.CurrentHitPoints = byte.MaxValue;
            hostile.Character.MaximumHitPoints = byte.MaxValue;
            hostiles.Add(hostile);
        }

        var session = new CombatSession(hostiles, new FixedRandom(1));

        // cbtacts.pas:163-165 documents Word overflow above 3276 HP.
        Assert.Equal(0, session.CalculateHostileHitPointPercent(100));
    }

    [Fact]
    public void InvisibilityVetoesTargetingUnlessActorCanDetectInvisible()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        enemy.Character.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var session = new CombatSession([player, enemy], new FixedRandom(1));

        // cbtacts.pas:654-673 invokes TARGET_VETO; EffInvisible checks
        // Detect Invisibility before setting the veto (effhndlr.pas:985-992).
        Assert.False(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));

        player.Character.AddEffect(new(KnownEffectIds.DetectInvisibility, 0, 1, 0));
        Assert.True(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));
    }

    [Fact]
    public void ReadiedDetectInvisibilityItemChangesTargetEligibility()
    {
        // viewchar.pas:598-603,621-628,658-665; effhndlr.pas:985-992,2111-2119.
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        player.Character.Runtime.ClassMask = 0x08;
        var item = new Item(new(1), "Detect invisible", new(3),
            new StandardItemData(0, KnownEffectIds.DetectInvisibility.ChampionsNumber, 0x80));
        player.Character.AddItem(item);
        enemy.Character.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var equipment = new EquipmentCommand(new([
            new(new(3), new(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x08, 0)),
        ]));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var actorId = player.Character.Identity.Id;
        var targetId = enemy.Character.Identity.Id;

        Assert.False(session.CanTarget(actorId, targetId));
        Assert.True(equipment.Toggle(player.Character, item).Succeeded);
        Assert.True(session.CanTarget(actorId, targetId));
        Assert.True(equipment.Toggle(player.Character, item).Succeeded);
        Assert.False(session.CanTarget(actorId, targetId));
    }

    [Fact]
    public void BlinkVetoesTargetingOnlyWhenTargetHasNoInitiative()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        enemy.Character.AddEffect(new(KnownEffectIds.Blinking, 0, 1, 0));
        var session = new CombatSession([player, enemy], new FixedRandom(1));

        // EffBlinking uses a byte cast of initiative to set TARGET_VETO
        // only at zero (effhndlr.pas:1116-1121).
        Assert.False(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));

        // initiative is a ShortInt (types.pas:247), so Byte(initiative) is 0 only for 0: -1 reads as 255 and does not
        // veto. (The C# field was an int, so the old test checked that 256 wrapped to 0; a ShortInt cannot hold 256.)
        enemy.Initiative = -1;
        Assert.True(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));

        enemy.Initiative = 1;
        Assert.True(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));
    }

    [Fact]
    public void SetsTargetOnlyWhenEligible()
    {
        var player = CreateCombatant(1, new(1, 1));
        var ally = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([player, ally], new FixedRandom(1));

        Assert.False(session.SetTarget(
            player.Character.Identity.Id,
            ally.Character.Identity.Id));
        Assert.Null(player.Target);
        Assert.True(session.SetTarget(
            player.Character.Identity.Id,
            ally.Character.Identity.Id,
            allowSameSide: true));
        Assert.Equal(ally.Character.Identity.Id, player.TargetId);
    }

    [Fact]
    public void MovesOnlyToUnoccupiedCells()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, second], new FixedRandom(1));

        Assert.False(session.TryMove(first.Character.Identity.Id, new(2, 1)));
        Assert.True(session.TryMove(first.Character.Identity.Id, new(1, 2)));
        Assert.Equal(new CombatPosition(1, 2), first.Position);
    }

    [Fact]
    public void MovesOntoDownedCreatureCell()
    {
        // cbtmap.pas:468 ProbeDirection reads the creature grid, from which
        // CreatureDowned removes the downed creature's icon.
        var first = CreateCombatant(1, new(1, 1));
        var downed = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, downed], new FixedRandom(1));
        Assert.True(session.PutOutOfPlayWithStatus(downed, CreatureStatus.Dead));

        Assert.True(session.TryMove(first.Character.Identity.Id, new(2, 1)));
        Assert.Equal(new CombatPosition(2, 1), first.Position);
    }

    [Fact]
    public void MovementConsumesArenaTerrainCost()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(3, 1));
        var session = new CombatSession(
            [first, second],
            new FixedRandom(1),
            arenaMap: new FixedArenaMap(new CombatPosition(1, 2), 3));
        first.Movement = 3;

        Assert.True(session.TryMove(first.Character.Identity.Id, new(1, 2)));
        Assert.Equal(0, first.Movement);
        Assert.True(session.TryMove(first.Character.Identity.Id, new(2, 2)));
        Assert.Equal(0, first.Movement);
    }

    [Fact]
    public void ReachableCellsRespectMovementAndOccupancy()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        first.Movement = 2;
        var session = new CombatSession([first, second], new FixedRandom(1));

        var reachable = session.ReachableCells(
            first.Character.Identity.Id,
            position => 1);

        Assert.Contains(new CombatPosition(1, 0), reachable);
        Assert.DoesNotContain(second.Position, reachable);
        Assert.DoesNotContain(new CombatPosition(1, 3), reachable);
    }

    [Fact]
    public void BeginRoundInitializesBothAttackPhases()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.PrimaryHalfAttackRate = 3;
        combatant.Character.Runtime.SecondaryAttacks = 1;
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();

        // cbtacts.pas:594-606: roundNumber is 0 in the first round, so the half attack counts in the second.
        session.BeginRound();
        Assert.Equal(1, combatant.GetAttacksRemaining(1));
        Assert.Equal(0, combatant.GetAttacksRemaining(2));

        while (session.AdvanceTurn()) { }
        session.EndRound();
        session.BeginRound();

        Assert.Equal(2, combatant.GetAttacksRemaining(1));
        Assert.Equal(1, combatant.GetAttacksRemaining(2));
    }

    [Fact]
    public void BeginRoundCapsRangedAttacksByReadiedAmmunitionQuantity()
    {
        var baseItems = CreateRangedItemCatalog();
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.Attacks = 2;
        character.AddItem(CreateRangedItem(1, 3, equipped: true));
        character.AddItem(CreateRangedItem(2, 30, equipped: true, quantity: 1));
        var weapon = CombatWeaponProfileFactory.Create(
            new(3),
            baseItems.Require(new(3)));
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.SetPrimaryWeapon(weapon);
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            readiedItemQuery: new(baseItems));
        session.Start();

        session.BeginRound();

        // cbtacts.pas:566-590 caps the ranged attack count by positive ammo quantity.
        Assert.Equal(1, combatant.GetAttacksRemaining(1));
    }

    [Fact]
    public void BeginRoundUsesCharacterAttackRateWhenRangedWeaponHasNoDamagingItem()
    {
        var baseItems = CreateRangedItemCatalog();
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.Attacks = 2;
        character.AddItem(CreateRangedItem(1, 3, equipped: true));
        var weapon = CombatWeaponProfileFactory.Create(
            new(3),
            baseItems.Require(new(3)));
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.SetPrimaryWeapon(weapon);
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            readiedItemQuery: new(baseItems));
        session.Start();

        session.BeginRound();

        Assert.Equal(1, combatant.GetAttacksRemaining(1));
    }

    [Fact]
    public void BeginRoundUsesWeaponRateForTheSourceNoAmmunitionException()
    {
        var baseItems = CreateRangedItemCatalog(weaponProperties: 0x0A);
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.Attacks = 2;
        character.AddItem(CreateRangedItem(1, 3, equipped: true));
        var weapon = CombatWeaponProfileFactory.Create(
            new(3),
            baseItems.Require(new(3)));
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.SetPrimaryWeapon(weapon);
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            readiedItemQuery: new(baseItems));
        session.Start();

        session.BeginRound();

        // charhlp.pas:1660 allows properties $0A without an ammunition item.
        Assert.Equal(3, combatant.GetAttacksRemaining(1));
    }

    [Fact]
    public void RefreshPrimaryAttackBudgetUsesNewAmmunitionAndKeepsStaleCacheOut()
    {
        var baseItems = CreateRangedItemCatalog();
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.Attacks = 2;
        var bow = CreateRangedItem(1, 3, equipped: true);
        var oldArrows = CreateRangedItem(2, 30, equipped: true, quantity: 3);
        character.AddItem(bow);
        character.AddItem(oldArrows);
        character.Runtime.SetEquipped(0, bow);
        character.Runtime.SetEquipped(11, oldArrows);
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.SetPrimaryWeapon(CombatWeaponProfileFactory.Create(
            new(3),
            baseItems.Require(new(3))));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            readiedItemQuery: new(baseItems));
        session.Start();
        session.BeginRound();
        Assert.Equal(3, combatant.GetAttacksRemaining(1));
        Assert.True(combatant.ConsumeAttack(1));
        combatant.Attacked = true;
        oldArrows.Equipped = false;
        var newArrows = CreateRangedItem(3, 30, equipped: true, quantity: 1);
        character.AddItem(newArrows);

        // combat.pas:253-260 recalculates after view/use-item actions.
        session.RefreshPrimaryAttackBudget(character.Identity.Id);

        Assert.Equal(1, combatant.GetAttacksRemaining(1));
    }

    [Fact]
    public void HasteDoesNotCompoundAcrossRounds()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.PrimaryHalfAttackRate = 2;
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 1, 0));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();

        session.BeginRound();
        Assert.Equal(2, combatant.GetAttacksRemaining(1));
        while (session.AdvanceTurn())
        {
        }
        session.EndRound();
        session.BeginRound();

        Assert.Equal(2, combatant.GetAttacksRemaining(1));
        Assert.Equal(48, combatant.Movement);
    }

    [Fact]
    public void EndRoundAgesTimedEffectsOneMinute()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(new(EffectKind.Silence), 1, 1, 0));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Empty(combatant.Character.Effects);
        Assert.Equal(new EffectId(EffectKind.Silence), Assert.Single(result.ExpiredEffects).Id);
    }

    [Fact]
    public void EndRoundSilenceExpiryCompletesCombatActionAdapter()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Silence,
            1,
            1,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        while (session.AdvanceTurn())
        {
        }

        var expired = Assert.Single(session.EndRound().ExpiredEffects);

        Assert.False(combatant.CanCast);
        Assert.False(combatant.CanUseItem);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void EndRoundCoughingExpiryCompletesActionAndArmorAdapter()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Coughing,
            1,
            1,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        while (session.AdvanceTurn())
        {
        }

        var expired = Assert.Single(session.EndRound().ExpiredEffects);

        Assert.False(combatant.CanCast);
        Assert.False(combatant.CanUseItem);
        // effhndlr.pas:1027-1031: armor class 0 is acCur 60, above 52, so
        // it drops by 2 to 58 (armor class 2) and acCur[0] takes it.
        Assert.Equal(2, combatant.Character.Runtime.FrontArmorClass);
        Assert.Equal(2, combatant.Character.Runtime.RearArmorClass);
        Assert.Equal(2, combatant.RearArmorClass);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    public void EndRoundActionEndingExpiryCompletesCombatAdapter(byte effectId)
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(EffectId.FromChampions(effectId), 1, 1, 1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        combatant.Movement = 12;
        combatant.Guarding = true;
        while (session.AdvanceTurn())
        {
        }

        var expired = Assert.Single(session.EndRound().ExpiredEffects);

        Assert.Equal(0, combatant.Movement);
        Assert.False(combatant.Guarding);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void EndRoundFearExpiryClearsCombatTurnedState()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Identity.SetNpc(0xB3);
        combatant.Character.Runtime.QuickFight = 1;
        combatant.Panicked = true;
        combatant.Character.AddEffect(new(
            KnownEffectIds.Fear,
            1,
            1,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        combatant.Panicked = true;
        while (session.AdvanceTurn())
        {
        }

        var expired = Assert.Single(session.EndRound().ExpiredEffects);

        Assert.False(combatant.Panicked);
        Assert.Equal(0, combatant.Character.Identity.Npc);
        Assert.Equal(0, combatant.Character.Runtime.QuickFight);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void EndRoundDiseaseExpiryRenewsBothHalvesAndHurtsInCombat()
    {
        // effhndlr.pas:1064-1068, 1245-1268: effect 34 runs the Strength
        // half (43, 60 minutes, 'is weakened') then the hit-point half (44,
        // 10 minutes, InflictNonWeaponDamage 1).
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Diseased,
            1,
            7,
            1));
        combatant.Character.Abilities[Ability.Strength] =
            combatant.Character.Abilities[Ability.Strength].With(_w => {
                _w.Current = 10;
             });
        combatant.Character.MaximumHitPoints = 20;
        combatant.Character.CurrentHitPoints = 20;
        var strength = combatant.Character.Abilities[Ability.Strength].Current;
        var hitPoints = combatant.Character.CurrentHitPoints;
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var round = session.EndRound();

        var expired = Assert.Single(round.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
        Assert.Equal(
            strength - 1,
            combatant.Character.Abilities[Ability.Strength].Current);
        Assert.Equal(hitPoints - 1, combatant.Character.CurrentHitPoints);
        var renewedStrength = Assert.Single(
            combatant.Character.Effects,
            effect => effect.Id == KnownEffectIds.DiseaseStrength);
        Assert.Equal(60, renewedStrength.Duration);
        Assert.Equal(7, renewedStrength.Strength);
        Assert.Equal(1, renewedStrength.OnRemove);
        Assert.Equal(
            10,
            Assert.Single(
                combatant.Character.Effects,
                effect => effect.Id == KnownEffectIds.DiseaseHitPoints)
                .Duration);
        Assert.Contains(
            round.Events,
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is weakened",
                Pause: true,
            });
        Assert.Contains(
            round.Events,
            evt => evt is CombatNonWeaponDamageEvent);
    }

    [Fact]
    public void EndRoundDiseaseHitPointsExpiryGoesHelplessAtOneHitPoint()
    {
        // effhndlr.pas:1259-1266: hpCur 1 or below adds effect 31 instead
        // of damage.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.CurrentHitPoints = 1;
        combatant.Character.AddEffect(new(
            KnownEffectIds.DiseaseHitPoints,
            1,
            0,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        session.EndRound();

        Assert.Equal(1, combatant.Character.CurrentHitPoints);
        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void EndRoundEffectWithoutAHandlerJustEnds()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.AddEffect(new(new((EffectKind)254), 1, 1, 1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var expired = Assert.Single(session.EndRound().ExpiredEffects);

        Assert.False(expired.HandlerIncomplete);
        Assert.Empty(combatant.Character.Effects);
    }

    [Fact]
    public void EndRoundRegenerationRenewAndRestoresOneHitPoint()
    {
        // effhndlr.pas:1395-1399 renews effect 62 for 60 minutes
        // at Constitution 20+ and restores 1 HP; fxengine.pas:1055-1083
        // stands nobody up while a fight goes on.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Abilities[Ability.Constitution] = new(20, 20);
        combatant.Character.MaximumHitPoints = 10;
        combatant.Character.CurrentHitPoints = 9;
        combatant.Character.Status = CreatureStatus.Unconscious;
        combatant.Character.InPlay = false;
        combatant.Character.AddEffect(new(
            KnownEffectIds.Regeneration,
            1,
            255,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Equal(10, combatant.Character.CurrentHitPoints);
        Assert.False(combatant.Character.InPlay);
        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Regeneration));
        Assert.Equal(
            KnownEffectIds.Regeneration,
            Assert.Single(result.ExpiredEffects).Id);
    }

    [Fact]
    public void EndRoundRecalculatesKnightLevelBucket()
    {
        // effhndlr.pas:2028-2031 recalculates the Knight bucket on removal.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Progression.SetClassLevel(
            (int)CharacterClass.Knight,
            8);
        combatant.Character.AddEffect(new(
            KnownEffectIds.RecalcLevelBucket,
            1,
            255,
            1));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Equal(2, combatant.Character.Progression.LevelBucket);
        Assert.Equal(
            KnownEffectIds.RecalcLevelBucket,
            Assert.Single(result.ExpiredEffects).Id);
    }

    [Fact]
    public void EndRoundDrainsExpiredAcidPoolNode()
    {
        // effhndlr.pas:1767-1815 drains the matching pool node when
        // timed effect 80 expires during combat.
        var combatant = CreateCombatant(1, new(2, 2));
        combatant.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            1,
            0,
            1));
        var terrain = new CombatTerrainState();
        terrain.CreateAcidPool(
            combatant.Character.Identity.Id,
            0,
            combatant.Position);
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            terrain: terrain);
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Empty(terrain.AcidPools);
        Assert.Equal(
            KnownEffectIds.RemoveAcidPool,
            Assert.Single(result.ExpiredEffects).Id);
    }

    [Fact]
    public void ActionPolicyBlocksHelplessActionsAndSilenceOnlyThroughItsFlags()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Movement = 10;
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        combatant.Character.AddEffect(new(new(EffectKind.Helpless), 0, 1, 0));

        Assert.True(CombatActionPolicy.IsHelpless(combatant));
        Assert.False(CombatActionPolicy.CanMove(combatant));
        Assert.False(CombatActionPolicy.CanAttack(combatant));
        Assert.False(CombatActionPolicy.CanCast(combatant));
        Assert.False(CombatActionPolicy.CanUseItem(combatant));

        combatant.Character.RemoveEffect(new(EffectKind.Helpless));
        combatant.Character.AddEffect(new(new(EffectKind.Silence), 0, 1, 0));
        Assert.True(CombatActionPolicy.CanMove(combatant));
        // combat.pas:340, combatai.pas:219, 267: only castOk and
        // itemUseAllowed gate casting and item use; EffSilence
        // (effhndlr.pas:916-922) clears them when it runs.
        Assert.True(CombatActionPolicy.CanCast(combatant));
        Assert.True(CombatActionPolicy.CanUseItem(combatant));

        CombatEffectLifecycleService.ApplyAddition(combatant, new(EffectKind.Silence));
        Assert.False(CombatActionPolicy.CanCast(combatant));
        Assert.False(CombatActionPolicy.CanUseItem(combatant));
    }

    [Fact]
    public void TurnedCombatantEndsActionsWithoutGuarding()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Panicked = true;
        combatant.Initiative = 4;
        combatant.QueuedSpell = new(SpellKind.CureLightWounds);
        combatant.Movement = 6;

        Assert.True(combatant.TryGuard());
        Assert.False(combatant.Guarding);
        Assert.Equal(0, combatant.Initiative);
        Assert.Null(combatant.QueuedSpell);
        Assert.Equal(0, combatant.Movement);
    }

    [Theory]
    [InlineData(1, 0, 1, 1, GridDirection.South)]
    [InlineData(1, 1, 1, 0, GridDirection.North)]
    [InlineData(1, 1, 0, 1, GridDirection.West)]
    public void ResolvesCompassDirection(
        int fromX,
        int fromY,
        int toX,
        int toY,
        GridDirection expected)
    {
        Assert.Equal(
            expected,
            CombatPositionGeometry.DirectionToward(new(fromX, fromY), new(toX, toY)));
    }

    [Fact]
    public void RecordsFlankAngleAndTurnsAttackerTowardDefender()
    {
        var attacker = CreateCombatant(1, new(0, 0));
        var defender = CreateCombatant(2, new(1, 0), CombatSide.Enemy);
        defender.Facing = GridDirection.South;
        AttackFacing.Note(attacker, defender);
        AttackFacing.Turn(attacker, defender, fromBehind: false, defenderVisible: true);

        Assert.Equal(1, defender.AttacksTaken);
        Assert.Equal(2, defender.AttackAngles);
        Assert.Equal(GridDirection.East, attacker.Facing);
    }

    // charhlp.pas:1421-1436 CalcDistance measures between the nearest cells of the icons, and halves a doubled
    // distance in which a diagonal step counts 3.
    [Theory]
    [InlineData(1, 5, 5, 4)]
    [InlineData(1, 5, 8, 5)]
    [InlineData(4, 5, 5, 3)]
    public void DistanceIsBetweenTheNearestCells(byte iconDimensions, int x, int y, int expected)
    {
        var large = CreateCombatant(1, new(1, 5));
        large.Character.Appearance = new() { IconDimensions = iconDimensions };
        var other = CreateCombatant(2, new(x, y), CombatSide.Enemy);
        var session = new CombatSession([large, other], new FixedRandom(1));

        Assert.Equal(expected, session.Distance(large, other));
        Assert.Equal(expected, session.Distance(other, large));
    }

    [Fact]
    public void FindsOpportunityAttackerOnlyWhenMoverLeavesAdjacency()
    {
        var mover = CreateCombatant(1, new(2, 2));
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        enemy.Facing = GridDirection.East;
        enemy.Initiative = 5;
        var session = new CombatSession([mover, enemy], new FixedRandom(1));

        var leaving = session.OpportunityAttackers(mover.Character.Identity.Id, new(3, 2));
        var movingAround = session.OpportunityAttackers(mover.Character.Identity.Id, new(2, 3));

        Assert.Same(enemy, Assert.Single(leaving));
        Assert.Empty(movingAround);
    }

    // cbtacts.pas:464-471: IsHelpless covers four effects (CH-11), and CB-6 adds Entangled (user, 2026-12-24).
    [Theory]
    [InlineData(EffectKind.Helpless)]
    [InlineData(EffectKind.Effect51)]
    [InlineData(EffectKind.Held)]
    [InlineData(EffectKind.Sleep)]
    [InlineData(EffectKind.Entangled)]
    public void AHelplessOrEntangledEnemyGetsNoFreeAttack(EffectKind effect)
    {
        var mover = CreateCombatant(1, new(2, 2));
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        enemy.Initiative = 5;
        enemy.Character.AddEffect(new(new(effect), 0, 1, 0));
        var session = new CombatSession([mover, enemy], new FixedRandom(1));

        Assert.Empty(session.OpportunityAttackers(mover.Character.Identity.Id, new(3, 2)));
    }

    // CountTargets measures from every cell of the icons (charhlp.pas:1389-1390): a 2x2 enemy is still beside the mover.
    [Fact]
    public void ALargeEnemyStillBesideTheMoverGetsNoFreeAttack()
    {
        var mover = CreateCombatant(1, new(3, 2));
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        enemy.Character.Appearance = new() { IconDimensions = 4 };
        enemy.Initiative = 5;
        var session = new CombatSession([mover, enemy], new FixedRandom(1));

        Assert.Empty(session.OpportunityAttackers(mover.Character.Identity.Id, new(3, 3)));
        Assert.Same(enemy, Assert.Single(session.OpportunityAttackers(mover.Character.Identity.Id, new(4, 2))));
    }

    [Fact]
    public void OpportunityAttacksRequireRangedWeaponsToBeThrowable()
    {
        var mover = CreateCombatant(1, new(2, 2));
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        enemy.SetPrimaryWeapon(new(2, 1, 4, Range: 6, Ranged: true));
        var session = new CombatSession([mover, enemy], new FixedRandom(1));

        Assert.Empty(session.OpportunityAttackers(
            mover.Character.Identity.Id,
            new(3, 2)));

        enemy.SetPrimaryWeapon(new(
            2,
            1,
            4,
            Range: 6,
            Ranged: true,
            Throwable: true));

        Assert.Same(
            enemy,
            Assert.Single(session.OpportunityAttackers(
                mover.Character.Identity.Id,
                new(3, 2))));
    }

    [Fact]
    public void OpportunityAttackUsesExpandedFrontArcAfterInitiativeEnds()
    {
        var mover = CreateCombatant(1, new(2, 2));
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        enemy.Facing = GridDirection.NorthEast;
        enemy.Initiative = 0;
        enemy.AttacksTaken = 1;
        var session = new CombatSession([mover, enemy], new FixedRandom(1));

        Assert.Single(session.OpportunityAttackers(
            mover.Character.Identity.Id,
            new(3, 3)));
    }

    [Fact]
    public void EndRoundReportsPlayerVictoryWhenEnemiesAreDown()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        enemy.Character.InPlay = false;
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Equal(CombatOutcome.PlayerVictory, result.Outcome);
        Assert.True(result.Complete);
    }

    [Fact]
    public void EndRoundBleedsDyingCombatantsRegardlessOfSide()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Status = CreatureStatus.Dying;
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        enemy.Character.Status = CreatureStatus.Dying;
        var session = new CombatSession([combatant, enemy], new FixedRandom(1));
        session.Start();
        combatant.DyingTurns = 9;
        enemy.DyingTurns = 9;
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        session.EndRound();

        Assert.Equal(CreatureStatus.Dead, combatant.Character.Status);
        Assert.Equal(10, combatant.DyingTurns);
        Assert.Equal(CreatureStatus.Dead, enemy.Character.Status);
        Assert.Equal(10, enemy.DyingTurns);
    }

    [Fact]
    public void EndRoundReportsRoundLimit()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession([player, enemy], new FixedRandom(1), roundLimit: 1);
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.Equal(CombatOutcome.RoundLimit, result.Outcome);
        Assert.Equal(1, result.Round);
    }

    [Fact]
    public void EndRoundReportsDyingPartyMemberWithoutApplyingBandage()
    {
        // combat.pas:366-388 calls BandageDying(False) for the warning path.
        var player = CreateCombatant(1, new(1, 1));
        player.Character.Status = CreatureStatus.Dying;
        player.Character.CurrentHitPoints = 0;
        player.Character.InPlay = false;
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var result = session.EndRound();

        Assert.True(result.DyingPartyMember!.Found);
        Assert.Null(result.DyingPartyMember.Bandaged);
        Assert.Equal(
            CreatureStatus.Dying,
            player.Character.Status);
    }

    [Fact]
    public void EndAndCleanupRestoresBankedDisarmedWeapon()
    {
        // BankPoolClone, postcbt.pas:617-638.
        var attacker = CreateCombatant(1, new(1, 1));
        var defender = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var weapon = new Item(
            new(1),
            "Sword",
            new(3),
            new StandardItemData(0, 0, 0))
        {
            Equipped = false,
            Plus = 1,
        };
        var session = new CombatSession(
            [attacker, defender],
            new FixedRandom(1));
        session.Start();
        session.BankDisarmedWeapon(attacker.Character.Identity.Id, weapon);

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.Contains(weapon, attacker.Character.Inventory);
        Assert.False(Assert.Single(result.BankReturns).Failed);
        Assert.Equal(attacker.Character.Identity.Id, result.LastBankOwner);
    }

    [Fact]
    public void BankPoolReturnsWeaponsInDisarmOrderAndLeavesLastOwnerCurrent()
    {
        // effhndlr.pas:1481-1494 appends each node to GDVars.bankHead;
        // postcbt.pas:626-636 walks it in that order and sets curChar to
        // each owner (line 629), leaving it on the last.
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var enemy = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        var catalog = new BaseItemCatalog([]);
        var session = new CombatSession(
            [first, second, enemy],
            new FixedRandom(1),
            readiedItemQuery: new ReadiedItemQuery(catalog));
        session.Start();
        session.BankDisarmedWeapon(first.Character.Identity.Id, CreateBankItem(10));
        session.BankDisarmedWeapon(second.Character.Identity.Id, CreateBankItem(11));
        session.BankDisarmedWeapon(first.Character.Identity.Id, CreateBankItem(12));

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.Equal(
            [
                first.Character.Identity.Id,
                second.Character.Identity.Id,
                first.Character.Identity.Id,
            ],
            result.BankReturns.Select(bankReturn => bankReturn.OwnerId));
        Assert.Equal(first.Character.Identity.Id, result.LastBankOwner);
        Assert.Equal(2, first.Character.Inventory.Count);
        Assert.Single(second.Character.Inventory);
    }

    [Fact]
    public void BankPoolLosesWeaponTheOwnerCannotCarry()
    {
        // postcbt.pas:632-636: Shop.GiveItemCopyToCreature refuses an owner
        // holding 16 items (viewchar.pas:CannotCarryItem; shop.pas:105-107),
        // and the bank node is freed regardless, so the weapon is gone.
        var owner = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        for (var index = 0; index < 16; index++)
        {
            owner.Character.AddItem(CreateBankItem(index));
        }
        var weapon = CreateBankItem(40);
        var session = new CombatSession(
            [owner, enemy],
            new FixedRandom(1),
            readiedItemQuery: new ReadiedItemQuery(new BaseItemCatalog([])));
        session.Start();
        session.BankDisarmedWeapon(owner.Character.Identity.Id, weapon);

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        var bankReturn = Assert.Single(result.BankReturns);
        Assert.True(bankReturn.Failed);
        Assert.Same(weapon, bankReturn.Item);
        Assert.Equal(16, owner.Character.Inventory.Count);
        Assert.DoesNotContain(
            owner.Character.Inventory,
            item => item.Id == weapon.Id);
        // The failed owner is still left as curChar (line 629).
        Assert.Equal(owner.Character.Identity.Id, result.LastBankOwner);
    }

    [Fact]
    public void EmptyBankPoolLeavesNoBankOwner()
    {
        var player = CreateCombatant(1, new(1, 1));
        var session = new CombatSession([player], new FixedRandom(1));
        session.Start();

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.Empty(result.BankReturns);
        Assert.Null(result.LastBankOwner);
    }

    private static Item CreateBankItem(int id) =>
        new(
            new(id),
            $"Bank item {id}",
            new(3),
            new StandardItemData(0, 0, 0));

    [Fact]
    public void EndAndCleanupClearsOnlyTransientCombatState()
    {
        var player = CreateCombatant(1, new(1, 1));
        player.Character.AddEffect(new(new(EffectKind.Charm), 0, 1, 0));
        player.Character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var session = new CombatSession([player], new FixedRandom(1));
        session.Start();
        player.QueuedSpell = new(SpellKind.CureLightWounds);
        player.Initiative = 5;
        player.Guarding = true;
        player.Target = CombatSessionTestCreatures.Absent(99);
        player.AttacksTaken = 3;
        player.Movement = 10;
        player.DyingTurns = 8;
        player.TurnAttempts = 2;

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.False(session.IsActive);
        Assert.Null(player.QueuedSpell);
        Assert.Equal(0, player.Initiative);
        Assert.False(player.Guarding);
        Assert.Null(player.Target);
        Assert.Equal(0, player.AttacksTaken);
        Assert.Equal(0, player.Movement);
        Assert.Equal(0, player.DyingTurns);
        Assert.Equal(0, player.TurnAttempts);
        Assert.Equal(CombatOutcome.PlayerVictory, result.Outcome);
        Assert.True(player.Character.InPlay);
        Assert.Empty(result.EffectsRemoved[player.Character.Identity.Id]);
        Assert.False(player.Character.HasEffect(KnownEffectIds.Charm));
        Assert.True(player.Character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void EndAndCleanupAppliesSourceCharmAndHpZeroCleanup()
    {
        var player = CreateCombatant(1, new(1, 1));
        player.Character.AddEffect(new(KnownEffectIds.Charm, 0, 1, 0));
        player.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 1, 0));
        var first = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [player, first, second],
            new FixedRandom(1));
        session.Start();
        session.Terrain.CreateCloud(player.Character.Identity.Id, CombatTerrainKind.StinkingCloud, player.Position, 3);
        session.Terrain.CreateAcidPool(
            first.Character.Identity.Id,
            0,
            first.Position);

        session.EndAndCleanup(CombatOutcome.RoundLimit);

        Assert.Equal(CreatureStatus.Running, player.Character.Status);
        Assert.False(player.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.Empty(session.Terrain.Clouds);
        Assert.Empty(session.Terrain.AcidPools);
    }

    [Fact]
    public void EndAndCleanupLeavesPostCombatOnlyEffectsForResultDetermination()
    {
        // CombatDoneCleanup, combat.pas:81-89; DetermineCombatResults, postcbt.pas:184-193.
        var player = CreateCombatant(1, new(1, 1));
        player.Character.AddEffect(new(KnownEffectIds.Confusion, 1, 1, 0));
        var session = new CombatSession([player], new FixedRandom(1));
        session.Start();

        session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.True(player.Character.HasEffect(KnownEffectIds.Confusion));
        var result = PostCombatResolver.Resolve(
            new Party([player.Character]), false, false, [player]);
        Assert.Contains(KnownEffectIds.Confusion, result.EffectsRemoved[player.Character.Identity.Id]);
        Assert.False(player.Character.HasEffect(KnownEffectIds.Confusion));
    }

    [Fact]
    public void PrepareTurnRecalculatesStatsBeforeConditionFifteen()
    {
        // combat.pas:200-208 CreatureAction: a creature with initiative
        // left runs CharHlp.RecalcStats. charhlp.pas:723-726: with no
        // primary weapon thac0Adj is thac0Base plus the Strength to-hit
        // adjustment; line 738: acCur[1] is armorAdjustments[4] + [2] +
        // [3] - 2, which with no armor is the base armor class worsened
        // by 2.
        var combatant = CreateCombatant(1, new(1, 1));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            readiedItemQuery: new(new BaseItemCatalog([])));
        session.Start();
        session.BeginRound();
        Assert.NotEqual(0, combatant.Initiative);
        combatant.Character.Runtime.AdjustedThac0 = 99;
        combatant.RearArmorClass = -7;

        _ = session.PrepareTurn(combatant);

        var character = combatant.Character;
        Assert.Equal(
            character.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(character),
            (int)character.Runtime.AdjustedThac0!);
        Assert.Equal(
            character.Progression.BaseArmorClass + 2,
            combatant.RearArmorClass);
    }

    [Theory]
    [InlineData(10, 9, true)]
    [InlineData(4, 3, true)]
    [InlineData(1, 0, false)]
    public void SticksToSnakesConsumesRoundAttacksAndEndsActions(
        byte strength,
        byte expectedStrength,
        bool remains)
    {
        // combat.pas:200 CreatureAction fires condition 7 at the turn
        // start; fxengine.pas:406 TriggerEffect(cr, 3) runs
        // EffSticksToSnakes (effhndlr.pas:767-781): phase-one plus
        // phase-two attacks come off the strength, the effect goes at
        // exhaustion, 'is fighting with snakes', and EndActions.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.PrimaryHalfAttackRate = 2;
        combatant.Character.Runtime.SecondaryAttacks = 0;
        combatant.Character.AddEffect(new(
            KnownEffectIds.SticksToSnakes,
            0,
            strength,
            0));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Start();

        session.BeginRound();
        // cbtacts.pas:206-239 BeginRound does not run effect 3: the
        // creature keeps its rolled initiative and its strength.
        Assert.NotEqual(0, combatant.Initiative);
        Assert.Equal(strength, Assert.Single(
            combatant.Character.Effects,
            effect => effect.Id == KnownEffectIds.SticksToSnakes).Strength);
        _ = session.TakeEvents();

        var preparation = session.PrepareTurn(combatant);

        Assert.False(preparation.CanAct);
        var message = Assert.IsType<CombatEffectMessageEvent>(
            Assert.Single(session.TakeEvents()));
        Assert.Equal(combatant.Character.Identity.Id, message.Creature);
        Assert.Equal("is fighting with snakes", message.Text);
        Assert.Equal(remains, combatant.Character.HasEffect(
            KnownEffectIds.SticksToSnakes));
        if (remains)
        {
            Assert.Equal(expectedStrength, Assert.Single(
                combatant.Character.Effects,
                effect => effect.Id == KnownEffectIds.SticksToSnakes).Strength);
        }
        Assert.Equal(0, combatant.Initiative);
        Assert.Equal(0, combatant.Movement);
    }

    [Theory]
    [InlineData(1, 29)]
    [InlineData(6, 24)]
    public void EndRoundProcessesQueuedExplosionAs1d6AndDownsOwner(
        int die,
        int expectedHp)
    {
        // fxengine.pas:1106-1143: queued explosions deal 1d6 to adjacent
        // creatures, mark the owner dead/down, and clear the queue.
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
        var random = new FixedRandom(die);
        var session = new CombatSession(
            [exploded, nearby],
            random,
            roundLimit: 15);
        session.Start();
        // Condition 13 queues it when it goes down (effhndlr.pas:1508-1515).
        session.ResolveHitPointZeroEffects(exploded);
        session.BeginRound();
        session.EndCurrentTurn();
        session.AdvanceTurn();
        session.EndCurrentTurn();
        session.AdvanceTurn();

        session.EndRound();

        Assert.Empty(session.ExplosionQueue);
        Assert.Equal(CreatureStatus.Dead, exploded.Character.Status);
        Assert.False(exploded.Character.InPlay);
        Assert.Equal(expectedHp, nearby.Character.CurrentHitPoints);
        Assert.False(nearby.Character.HasEffect(KnownEffectIds.EndActions));
    }

    [Fact]
    public void EndRoundProcessesRemovalExplosionAs3d6AndStun()
    {
        // effhndlr.pas:1356-1378: effect 60 removal explodes the owner,
        // deals 3d6 to adjacent targets, and stuns failed type-4 saves.
        var owner = CreateCombatant(1, new(1, 1), CombatSide.Player);
        owner.Character.AddEffect(new(
            KnownEffectIds.ExplodeOnRemoval,
            1,
            255,
            1));
        var nearby = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        nearby.Character.MaximumHitPoints = 30;
        nearby.Character.CurrentHitPoints = 30;
        nearby.Character.SavingThrows.Set(4, 30);
        var session = new CombatSession(
            [owner, nearby],
            new FixedRandom(1),
            roundLimit: 15);
        session.Start();
        session.BeginRound();
        session.EndCurrentTurn();
        session.AdvanceTurn();
        session.EndCurrentTurn();
        session.AdvanceTurn();

        session.EndRound();

        Assert.Equal(CreatureStatus.Gone, owner.Character.Status);
        Assert.False(owner.Character.InPlay);
        Assert.Equal(27, nearby.Character.CurrentHitPoints);
        Assert.True(nearby.Character.HasEffect(KnownEffectIds.EndActions));
    }

    [Fact]
    public void EndRoundDoesNotQueueAnOutOfPlayFeeblemindedCreature()
    {
        // combat.pas:366-389 EndOfRound fires condition 19 and terrain
        // effects only; Feebleminded (68) is queued by condition 13
        // (fxengine.pas:437-438) when a creature goes down, not at the
        // round's end.
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Character.AddEffect(new(
            KnownEffectIds.ExplodeWhenDowned,
            0,
            255,
            0));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            roundLimit: 15);
        session.Start();
        session.BeginRound();
        session.EndCurrentTurn();
        session.AdvanceTurn();

        var round = session.EndRound();

        Assert.Equal(CreatureStatus.Dead, combatant.Character.Status);
        Assert.Empty(session.ExplosionQueue);
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.ExplodeWhenDowned));
        Assert.Empty(round.Events);
    }

    [Fact]
    public void WalkLineUsesArenaClearanceAndCanIgnoreTerrain()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        var arena = new BlockingArenaMap(new CombatPosition(2, 1));
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1),
            arenaMap: arena);

        var blocked = session.WalkLine(
            combatant.Character.Identity.Id,
            new(4, 1),
            4);
        var ignored = session.WalkLine(
            combatant.Character.Identity.Id,
            new(4, 1),
            4,
            ignoreTerrain: true);

        Assert.False(blocked.Reached);
        Assert.Equal(new GridPoint(2, 1), blocked.StoppedAt);
        Assert.True(ignored.Reached);
    }

    // DECIDED (user, 2026-12-25, CB-10): DKK combat.pas:116, 123-185: a fight in which Haste aged someone ends with the aging deaths.
    [Theory]
    [InlineData(true, CreatureStatus.Gone, 4)]
    [InlineData(false, CreatureStatus.Okay, 0)]
    public void EndAndCleanupRunsTheAgingDeathsOnlyAfterHasteAgedSomeone(
        bool aged, CreatureStatus expected, int pages)
    {
        var old = CreateCombatant(1, new(1, 1));
        old.Character.Identity.Age = 121;
        old.Character.AgedSinceFight = aged;
        var session = new CombatSession([old], new FixedRandom(1));
        session.Start();

        var result = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.Equal(expected, old.Character.Status);
        Assert.Equal(pages, result.AgingPages.Count);
        Assert.False(old.Character.AgedSinceFight);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side = CombatSide.Player)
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
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private static BaseItemCatalog CreateRangedItemCatalog(
        byte weaponProperties = 0x09) =>
        new(
        [
            new(
                new(3),
                new(
                    0, 1, 0, 0, 0, 6, 0, 0, 0, 1, 6, 0, 6, 0xff,
                    weaponProperties)),
            new(
                new(30),
                new(11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
        ]);

    private static Item CreateRangedItem(
        int id,
        byte type,
        bool equipped,
        byte quantity = 1) =>
        new(
            new(id),
            $"Synthetic item {id}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Equipped = equipped,
            Quantity = quantity,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                return minimumInclusive;
            }

            return Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
        }
    }

    private sealed class FixedArenaMap(
        CombatPosition costly,
        int cost,
        CombatPosition? stinkingCloud = null) : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) =>
            position == costly ? cost : 1;

        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) =>
            position == stinkingCloud;
    }

    private sealed class BlockingArenaMap(CombatPosition blocked) : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) =>
            position == blocked ? 2 : 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
