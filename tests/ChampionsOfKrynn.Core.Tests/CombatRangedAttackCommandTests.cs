using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatRangedAttackCommandTests
{
    [Fact]
    public void HitsAtRangeAndConsumesAmmunition()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(4, 1, 6, 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        session.End();
        session.Start();
        session.BeginRound();
        var ammunition = CreateAmmunition(3);

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4, 1)))
            .Execute(session, attacker, defender, ammunition);

        Assert.True(result.Attack.Hit);
        Assert.Equal(1, result.Attack.Hits);
        Assert.Equal(4, result.Attack.DamageApplied);
        Assert.Equal(2, result.AmmunitionConsumed);
        Assert.Equal(1, ammunition.Quantity);
        // cbtacts.pas:910-916 and 955-958: MakeAttack's attack frame flies
        // the missile before the swings, and the normal frame returns after.
        Assert.Equal(
            new CombatAttackFrameEvent(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                Missile: true,
                MissileType: ammunition.Type),
            result.Attack.Events[1]);
        Assert.Equal(
            new CombatAttackFrameEndedEvent(attacker.Character.Identity.Id),
            result.Attack.Events[^1]);
    }

    // cbtacts.pas:967-985: THAC0 base 20 against AC 30 (stored 30). Four
    // cells with range 6 adds 5: 14 + 20 misses 35 and 15 + 20 reaches it.
    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void RangePenaltyRaisesTheRollNeeded(int roll, bool hits)
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        defender.Character.Progression = new() { BaseArmorClass = 30 };
        attacker.SetPrimaryWeapon(new(3, 1, 6, 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        session.End();
        session.Start();
        session.BeginRound();
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 0;

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(roll, 1, 1)))
            .Execute(session, attacker, defender, CreateAmmunition(1));

        Assert.Equal(5, result.RangePenalty);
        Assert.Equal(hits, result.Attack.Hit);
    }

    [Fact]
    public void SetAttackDamageAtRangeUsesTheReadiedWeaponPlus()
    {
        // effhndlr.pas:784-806 EffSetAttackDamage: two or more cells away it
        // rolls 1d4 + 1 + equipped[0]^.plus, the bow's 2, not the arrows' 3,
        // and sets thac0Adj to thac0Base 20 + the Dexterity 17 missile
        // adjustment 2. Draws: d20 20, condition-10 d4 (4), the bow's 1d6
        // (6), condition-4 d4 (2): 2 + 1 + 2 = 5.
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(3, 1, 6, 0, Range: 6, Ranged: true,
            ConsumesAmmunition: true, Plus: 2));
        attacker.Character.Abilities[Ability.Dexterity] = new(17, 17);
        attacker.Character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));
        session.End();
        session.Start();
        session.BeginRound();
        var ammunition = CreateAmmunition(1, plus: 3);

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4, 6, 2)))
            .Execute(session, attacker, defender, ammunition);

        Assert.True(result.Attack.Hit);
        Assert.Equal(5, result.Attack.DamageApplied);
        Assert.Equal((byte)22, attacker.Character.Runtime.AdjustedThac0);
    }

    // cbtacts.pas:829-858 RollAttacks swings phase 2 then phase 1 (round 1:
    // rates 4 and 2 give two phase-1 attacks and one phase-2 attack), but
    // MakeAttack spends the arrows by attacksMade[1] alone (line 926):
    // three swings, two arrows.
    [Fact]
    public void PhaseTwoSwingsDoNotSpendAmmunition()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(3, 1, 6, 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        session.End();
        session.Start();
        session.BeginRound();
        attacker.AttacksLeft1 = 2;
        attacker.AttacksLeft2 = 1;
        var ammunition = CreateAmmunition(3);

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(1, 1, 1)))
            .Execute(session, attacker, defender, ammunition);

        Assert.Equal(3, result.Attack.AttacksAttempted);
        Assert.Equal(2, result.Attack.PhaseOneAttacksAttempted);
        Assert.Equal(2, result.AmmunitionConsumed);
        Assert.Equal(1, ammunition.Quantity);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
    }

    // cbtacts.pas:921, 926: curAtt[2] alone still runs RollAttacks, and
    // attacksMade[1] = 0 spends no arrows.
    [Fact]
    public void OnlyPhaseTwoAttacksLeftStillFires()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(3, 1, 6, 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        session.End();
        session.Start();
        session.BeginRound();
        attacker.AttacksLeft1 = 0;
        attacker.AttacksLeft2 = 1;
        var ammunition = CreateAmmunition(3);

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(1)))
            .Execute(session, attacker, defender, ammunition);

        Assert.Equal(1, result.Attack.AttacksAttempted);
        Assert.Equal(0, result.AmmunitionConsumed);
        Assert.Equal(3, ammunition.Quantity);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
    }

    // charhlp.pas:1656 and cbtacts.pas:915-919: a sling fires with no
    // ammunition item, so MakeAttack flies no weapon missile, only the
    // type 28 missile of the readied sling.
    [Fact]
    public void SlingFiresWithoutAmmunitionAndFliesOnlyItsOwnMissile()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(
            2, 1, 4, Range: 21, Ranged: true, ItemType: new ItemTypeId(28)));
        session.End();
        session.Start();
        session.BeginRound();

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 3, 1)))
            .Execute(session, attacker, defender);

        Assert.Equal(0, result.AmmunitionConsumed);
        Assert.Equal(
            new CombatAttackFrameEvent(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                Missile: false,
                new ItemTypeId(28)),
            result.Attack.Events[1]);
    }

    // cbtacts.pas:838-848 RollAttacks: the hit sound, then CalcWeaponDamage's
    // condition-5 effects (line 280; fxengine.pas:392-395 fires effect 41),
    // then ProcessAttackResult with the zeroed damage. effhndlr.pas:1206-1218
    // AvoidMissile prints "Avoids it" at row 10 with the effect pause and
    // sets gAttackRoll to -1; anyHit stays set, so no miss line follows.
    // cbtacts.pas:925-927 still spends the arrow (attacksMade).
    [Fact]
    public void PlusZeroDistantMissileIsAvoidedWithSourceEvents()
    {
        var ammunition = CreateAmmunition(3);
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1), ammunition);
        attacker.SetPrimaryWeapon(new(
            2, 1, 6, Plus: 1, Range: 6, Ranged: true, ConsumesAmmunition: true));
        defender.Character.AddEffect(new(
            KnownEffectIds.ProtectionFromNormalMissiles,
            0,
            1,
            0));

        // d20 attack roll 20, d6 damage 4, d100 100 (<= chance 100).
        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4, 100)))
            .Execute(session, attacker, defender, ammunition);

        var attackerId = attacker.Character.Identity.Id;
        var defenderId = defender.Character.Identity.Id;
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(defenderId, "Avoids it", Pause: true),
                new CombatAttackEvent(
                    attackerId,
                    defenderId,
                    CombatAttackManner.Normal,
                    Hit: true,
                    ShownDamage: 0),
            },
            result.Attack.Events.Skip(2).SkipLast(1));
        Assert.Equal(
            new CombatAttackFrameEndedEvent(attackerId),
            result.Attack.Events[^1]);
        Assert.Equal(1, result.Attack.MissilesAvoided);
        Assert.Equal(0, result.Attack.Hits);
        Assert.False(result.Attack.Hit);
        Assert.Equal(-1, result.Attack.AttackRoll);
        Assert.Equal(0, result.Attack.DamageApplied);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
        Assert.Equal(1, result.AmmunitionConsumed);
        Assert.Equal(2, ammunition.Quantity);
    }

    // fxengine.pas:392-395 fires effect 28 (Mirror Image) before effect 41,
    // and AvoidMissile (effhndlr.pas:1206-1218) does not test the damage,
    // so a lost image prints 'lost an image' (effhndlr.pas:1007-1008) and
    // the missile is still avoided with 'Avoids it'.
    [Fact]
    public void MirrorImageLossPrecedesMissileAvoidance()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(
            2, 1, 6, Plus: 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        defender.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 16, 0));
        defender.Character.AddEffect(new(
            KnownEffectIds.ProtectionFromNormalMissiles,
            0,
            1,
            0));
        var ammunition = CreateAmmunition(3);

        // d20 20, d6 4, mirror roll 2 of 1..2, d100 100.
        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4, 2, 100)))
            .Execute(session, attacker, defender, ammunition);

        var attackerId = attacker.Character.Identity.Id;
        var defenderId = defender.Character.Identity.Id;
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(defenderId, "lost an image", Pause: true),
                new CombatCreatureMessageEvent(defenderId, "Avoids it", Pause: true),
                new CombatAttackEvent(
                    attackerId,
                    defenderId,
                    CombatAttackManner.Normal,
                    Hit: true,
                    ShownDamage: 0),
            },
            result.Attack.Events.Skip(2).SkipLast(1));
        Assert.Equal(1, result.Attack.MissilesAvoided);
        Assert.Equal(15, defender.Character.Effects
            .Single(effect => effect.Id == KnownEffectIds.MirrorImage)
            .Strength);
    }

    // effhndlr.pas:2053 EffZapAttacker acts only for CalcDistance < 2, so a
    // distant archer is neither zapped nor told so.
    [Fact]
    public void ZapAttackerIgnoresDistantAttacker()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Plus: 1, Range: 6, Ranged: true));
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 3)))
            .Execute(session, attacker, defender);

        Assert.Equal(10, attacker.Character.CurrentHitPoints);
        Assert.Equal(3, result.Attack.DamageApplied);
        Assert.DoesNotContain(
            result.Attack.Events,
            item => item is CombatCreatureMessageEvent or CombatNonWeaponDamageEvent);
    }

    // effhndlr.pas:1234-1238 tests the plus of FindDamagingWeapon's item
    // (lines 1223-1232): the arrows, not the bow. A plus-one arrow is not
    // avoided, so no d100 is rolled and the full damage lands.
    [Fact]
    public void MagicalAmmunitionIsNotAvoided()
    {
        var ammunition = CreateAmmunition(3, plus: 1);
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1), ammunition);
        attacker.SetPrimaryWeapon(new(
            2, 1, 6, Plus: 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        defender.Character.AddEffect(new(
            KnownEffectIds.ProtectionFromNormalMissiles,
            0,
            1,
            0));

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4)))
            .Execute(session, attacker, defender, ammunition);

        Assert.Equal(0, result.Attack.MissilesAvoided);
        Assert.Equal(1, result.Attack.Hits);
        Assert.DoesNotContain(
            result.Attack.Events,
            item => item is CombatCreatureMessageEvent);
        Assert.Equal(
            10 - result.Attack.DamageApplied,
            defender.Character.CurrentHitPoints);
        Assert.True(result.Attack.DamageApplied > 0);
    }

    // cbtacts.pas:838-858: CalcWeaponDamage, and so AvoidMissile, runs only
    // for a hit; a miss rolls no d100 and prints the single miss line.
    [Fact]
    public void MissedMissileIsNotAvoided()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Plus: 0, Range: 6, Ranged: true));
        defender.Character.AddEffect(new(
            KnownEffectIds.ProtectionFromNormalMissiles,
            0,
            1,
            0));

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(1)))
            .Execute(session, attacker, defender);

        Assert.Equal(0, result.Attack.MissilesAvoided);
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Miss),
                new CombatAttackEvent(
                    attacker.Character.Identity.Id,
                    defender.Character.Identity.Id,
                    CombatAttackManner.Normal,
                    Hit: false,
                    ShownDamage: 0),
            },
            result.Attack.Events.Skip(2).SkipLast(1));
    }

    [Fact]
    public void RejectsBlockedLineOfSight()
    {
        var (session, attacker, defender) =
            CreateEncounter(new BlockingArenaMap(new(3, 1)), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 6, Ranged: true));

        Assert.Throws<InvalidOperationException>(() =>
            new CombatRangedAttackCommand(
                new CombatAttackCommand(new FixedRandom(20)))
                .Execute(session, attacker, defender));
    }

    [Fact]
    public void RejectsInsufficientAmmunition()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(3, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 6, Ranged: true, ConsumesAmmunition: true));
        var ammunition = CreateAmmunition(0);

        Assert.Throws<InvalidOperationException>(() =>
            new CombatRangedAttackCommand(
                new CombatAttackCommand(new FixedRandom(20)))
                .Execute(session, attacker, defender, ammunition));
    }

    [Theory]
    [InlineData(2, 6, 0)]
    [InlineData(4, 6, 2)]
    [InlineData(6, 6, 5)]
    [InlineData(8, 6, 5)]
    public void AppliesSourceRangeBands(
        int doubledDistance,
        byte range,
        int expected)
    {
        Assert.Equal(
            expected,
            AttackRules<CombatantState>.RangePenalty(doubledDistance / 2, range));
    }

    private static (CombatSession, CombatantState, CombatantState) CreateEncounter(
        ICombatArenaMap arena,
        CombatPosition playerPosition,
        CombatPosition enemyPosition,
        Item? ammunition = null)
    {
        var player = CreateCombatant(1, playerPosition, CombatSide.Player);
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, enemyPosition, CombatSide.Enemy);
        ReadiedItemQuery? items = null;
        if (ammunition is not null)
        {
            // A bow (type 2) that fires the arrows (type 1) from slot 11: FindDamagingWeapon (effhndlr.pas:1223-1232) is then the arrows.
            items = new(new BaseItemCatalog(
            [
                new(new(1), new(11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
                new(new(2), new(0, 2, 0, 0, 0, 4, 0, 0, 0, 1, 6, 0, 6, 0, 0x09)),
            ]));
            ammunition.Equipped = true;
            player.Character.AddItem(new Item(new(2), "Synthetic bow", new(2), new StandardItemData(0, 0, 0)) { Equipped = true });
            player.Character.AddItem(ammunition);
        }

        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: arena,
            readiedItemQuery: items);
        session.Start();
        session.BeginRound();
        return (session, player, enemy);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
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

    private static Item CreateAmmunition(byte quantity, sbyte plus = 0) =>
        new(
            new(1),
            "Synthetic arrows",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Quantity = quantity,
            Plus = plus,
        };

    private sealed class OpenArenaMap : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class BlockingArenaMap(CombatPosition blocked) : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) =>
            position == blocked ? 2 : 0;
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

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
