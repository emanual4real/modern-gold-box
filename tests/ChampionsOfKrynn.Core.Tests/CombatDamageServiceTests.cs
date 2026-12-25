using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatDamageServiceTests
{
    [Theory]
    [InlineData((byte)0x01, true)]
    [InlineData((byte)0x09, false)]
    [InlineData((byte)0x00, false)]
    public void RingFireReportsNonmagicalFireCancellation(
        byte elementMask,
        bool expectedCancelled)
    {
        // effhndlr.pas:1382-1392: fire $01 is resisted;
        // $08 denotes magical fire and does not use nullification.
        var defender = CreateDefender(20);
        defender.Character.AddEffect(new(
            KnownEffectIds.RingFireRes,
            0,
            1,
            0));

        var result = CombatDamageService.Apply(
            defender,
            12,
            ringFireElementMask: elementMask);

        Assert.Equal(expectedCancelled, result.RingFireDamageCancelled);
        Assert.Equal(expectedCancelled ? 0 : 12, result.Applied);
    }

    [Theory]
    [InlineData((byte)0x20, true)]
    [InlineData((byte)0x00, false)]
    [InlineData((byte)0x08, false)]
    public void BreathDamageReportsImmuneBreathCancellation(
        byte elementMask,
        bool expectedCancelled)
    {
        // effhndlr.pas:1624-1629: element mask $20 is nullified.
        var defender = CreateDefender(20);
        defender.Character.AddEffect(new(
            KnownEffectIds.ImmuneBreath,
            0,
            1,
            0));

        var result = CombatDamageService.Apply(
            defender,
            12,
            breathElementMask: elementMask);

        Assert.Equal(expectedCancelled, result.BreathDamageCancelled);
        Assert.Equal(expectedCancelled ? 0 : 12, result.Applied);
    }

    [Theory]
    [InlineData(10, 3, CreatureStatus.Okay, true, 7, 0)]
    [InlineData(10, 10, CreatureStatus.Unconscious, false, 0, 0)]
    [InlineData(10, 15, CreatureStatus.Dying, false, 0, 5)]
    [InlineData(10, 20, CreatureStatus.Dead, false, 0, 0)]
    public void AppliesPascalDamageStateSequence(
        byte current,
        int damage,
        CreatureStatus expectedStatus,
        bool expectedInPlay,
        byte expectedHp,
        byte expectedOverkill)
    {
        var defender = CreateDefender(current);

        var result = CombatDamageService.Apply(defender, damage);

        Assert.Equal(Math.Min(current, damage), result.Applied);
        Assert.Equal(expectedStatus, defender.Character.Status);
        Assert.Equal(expectedInPlay, defender.Character.InPlay);
        Assert.Equal(expectedHp, defender.Character.CurrentHitPoints);
        Assert.Equal(expectedOverkill, defender.DyingTurns);
    }

    [Fact]
    public void ZapAttackerDamagesAdjacentAttackerTwice()
    {
        // effhndlr.pas:2048-2062 doubles the scratch damage and harms curChar.
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));
        var attacker = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(2),
                    "Attacker",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            },
            CombatSide.Player,
            new(1, 0),
            true);

        var result = CombatDamageService.ApplyZapAttacker(attacker, defender, 4);

        Assert.NotNull(result);
        Assert.Equal(8, result!.Applied);
        Assert.Equal(2, attacker.Character.CurrentHitPoints);
    }

    [Fact]
    public void ZapAttackerIgnoresDistantAttacker()
    {
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));
        var attacker = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(2),
                    "Attacker",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            },
            CombatSide.Player,
            new(3, 0),
            true);

        Assert.Null(CombatDamageService.ApplyZapAttacker(attacker, defender, 4));
        Assert.Equal(10, attacker.Character.CurrentHitPoints);
    }

    [Fact]
    public void ZapAttackerWrapsReflectedByteDamageForEveryDomainValue()
    {
        // effhndlr.pas:2048-2062 doubles the saved byte-sized currentDamage.
        for (var damage = 0; damage <= byte.MaxValue; damage++)
        {
            var defender = CreateDefender(255);
            defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));
            var attacker = new CombatantState(
                new Character(
                    new CharacterIdentity(
                        new(2),
                        "Attacker",
                        Race.Human,
                        CharacterClass.Fighter,
                        0,
                        0),
                    new(),
                    new())
                {
                    CurrentHitPoints = 255,
                    MaximumHitPoints = 255,
                },
                CombatSide.Player,
                new(1, 0),
                true);

            var result = CombatDamageService.ApplyZapAttacker(
                attacker,
                defender,
                damage);

            Assert.NotNull(result);
            Assert.Equal(
                unchecked((byte)(damage * 2)),
                result!.Applied);
        }
    }

    [Theory]
    [InlineData(59, 59, 0)]
    [InlineData(59, 0, 0)]
    [InlineData(59, 58, 8)]
    public void CharacterNullifyAttackClearsMatchingPendingEffect(
        byte pendingEffectId,
        byte effectId,
        int expected)
    {
        // effhndlr.pas:710-716: ID zero or matching currentEffectId
        // nullifies damage and clears the pending effect.
        var defender = CreateDefender(20);
        defender.Character.Runtime.PendingEffectId = pendingEffectId;

        var result = CombatDamageService.NullifyAttack(
            defender.Character,
            8,
            effectId);

        Assert.Equal(expected, result);
        if (effectId == 0 || pendingEffectId == effectId)
        {
            Assert.Equal(0, defender.Character.Runtime.PendingEffectId);
        }
    }

    [Theory]
    [InlineData(8, 0, 59, 8)]
    [InlineData(8, 59, 59, 0)]
    [InlineData(8, 58, 59, 8)]
    [InlineData(8, 59, 58, 8)]
    public void NullifyAttackHonorsZeroOrMatchingEffectId(
        int damage,
        byte pendingEffectId,
        byte effectId,
        int expected)
    {
        // effhndlr.pas:710-716: ID zero or matching current effect
        // nullifies damage and clears the pending effect.
        Assert.Equal(expected, CombatDamageService.NullifyAttack(
            damage,
            pendingEffectId,
            effectId));
    }

    [Fact]
    public void CancelDamageNullifiesCombatDamageOncePerEffectList()
    {
        // effhndlr.pas:1350-1353; fxengine.pas:392-394 invokes effect 59.
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        defender.Character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));

        var result = CombatDamageService.Apply(defender, 8);

        Assert.Equal(0, result.Applied);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, defender.Character.Status);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.CancelDamage));
    }

    [Fact]
    public void HolyWaterReplacesDamageWhenEffectIsPresent()
    {
        // effhndlr.pas:1963-1968 replaces damage with 1d6+1.
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.HolyWater, 0, 0, 0));

        var result = CombatDamageService.Apply(defender, 8, holyWaterDamage: 7);

        Assert.Equal(7, result.Applied);
        Assert.Equal(3, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void HolyWaterCoversEveryDieValue()
    {
        // effhndlr.pas:1963-1968: 1d6+1 replaces pending damage.
        for (var die = 1; die <= 6; die++)
        {
            var defender = CreateDefender(20);
            defender.Character.AddEffect(new(KnownEffectIds.HolyWater, 0, 0, 0));

            var result = CombatDamageService.Apply(
                defender,
                100,
                holyWaterDamage: die + 1);

            Assert.Equal(die + 1, result.Applied);
            Assert.Equal(19 - die, defender.Character.CurrentHitPoints);
        }
    }

    [Theory]
    [InlineData(Race.Human, 1, false)]
    [InlineData(Race.Monster, 3, false)]
    [InlineData(Race.Monster, 4, true)]
    [InlineData(Race.Monster, 8, true)]
    public void NeedMagicWeaponCancelsOnlyForOrdinaryAttackers(
        Race race,
        sbyte highestLevel,
        bool appliesDamage)
    {
        // effhndlr.pas:1973-1979: weapon-free/plus-zero damage is canceled
        // unless a monster level 4+ attacker supplies a magic weapon.
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.NeedMagicWeapon, 0, 0, 0));
        var attackerCharacter = new Character(
            new CharacterIdentity(
                new(2),
                "Attacker",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        attackerCharacter.Progression.HighestLevel = highestLevel;

        var result = CombatDamageService.Apply(defender, 8, attackerCharacter);

        Assert.Equal(appliesDamage ? 8 : 0, result.Applied);
        Assert.Equal(appliesDamage ? 2 : 10, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void NeedMagicWeaponAllowsPlusWeaponDamage()
    {
        // effhndlr.pas:1973-1979 bypasses cancellation for a plus weapon.
        var defender = CreateDefender(10);
        defender.Character.AddEffect(new(KnownEffectIds.NeedMagicWeapon, 0, 0, 0));
        var attacker = new Character(
            new CharacterIdentity(
                new(2),
                "Human fighter",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

        var weapon = new CombatWeaponProfile(
            2,
            1,
            8,
            Plus: 1);
        var result = CombatDamageService.Apply(
            defender,
            8,
            attacker,
            weapon: weapon);

        Assert.Equal(8, result.Applied);
        Assert.Equal(2, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void AnimatedCreatureDiesAtExactlyZero()
    {
        var defender = CreateDefender(10);
        defender.Character.Status = CreatureStatus.Animated;

        CombatDamageService.Apply(defender, 10);

        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
    }

    [Fact]
    public void InterruptsQueuedSpellUsingFirstMatchRule()
    {
        var defender = CreateDefender(10);
        defender.Character.Spells.SetMemorized(0, new(SpellKind.ProtectionFromGoodCleric));
        defender.Character.Spells.SetMemorized(1, new(SpellKind.ProtectionFromGoodCleric));
        defender.QueuedSpell = new(SpellKind.ProtectionFromGoodCleric);
        defender.CanCast = true;

        CombatDamageService.Apply(defender, 1);

        Assert.Null(defender.QueuedSpell);
        Assert.False(defender.CanCast);
        Assert.True(defender.Character.Spells.Memorized[0]!.Pending);
        Assert.NotNull(defender.Character.Spells.Memorized[1]);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    public void HitPointZeroRemovalEndsActionsForEnabledHandlers(byte id)
    {
        // fxengine.pas:286-287,687-692; effhndlr.pas:734-740,1989-1995,2148-2174,2221.
        // charhlp.pas:1439-1445 clears initiative, spellCast, guarding and movement.
        var defender = CreateDefender(1);
        defender.Initiative = 9;
        defender.Guarding = true;
        defender.Movement = 6;
        defender.CanCast = true;
        defender.Character.AddEffect(new(EffectId.FromChampions(id), 0, 0, 255));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.Equal(0, defender.Initiative);
        Assert.False(defender.Guarding);
        Assert.Equal(0, defender.Movement);
        Assert.True(defender.CanCast);
        Assert.Single(result.EffectsRemoved);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    public void HitPointZeroRemovalSkipsDisabledFirstHandler(byte id)
    {
        // fxengine.pas:280-287 removes the first matching node and tests its onRemove.
        var defender = CreateDefender(1);
        defender.Guarding = true;
        defender.Movement = 6;
        defender.Character.AddEffect(new(EffectId.FromChampions(id), 0, 0, 0));
        defender.Character.AddEffect(new(EffectId.FromChampions(id), 0, 0, 1));

        CombatDamageService.Apply(defender, 1);

        Assert.True(defender.Guarding);
        Assert.Equal(6, defender.Movement);
        Assert.Equal(1, Assert.Single(defender.Character.Effects).OnRemove);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void HitPointZeroSilenceRemovalClearsCombatPermissions(bool itemUse, bool cast)
    {
        // effhndlr.pas:916-922 sets itemUseAllowed and castOk to zero on removal.
        var defender = CreateDefender(1);
        defender.CanUseItem = itemUse;
        defender.CanCast = cast;
        defender.Guarding = true;
        defender.Movement = 6;
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 1));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.False(defender.CanUseItem);
        Assert.False(defender.CanCast);
        Assert.True(defender.Guarding);
        Assert.Equal(6, defender.Movement);
        Assert.Equal(KnownEffectIds.Silence, Assert.Single(result.EffectsRemoved));
    }

    [Fact]
    public void HitPointZeroSilenceRemovalUsesFirstNodesOnRemoveFlag()
    {
        // fxengine.pas:280-287 calls only the first matching node when enabled.
        var defender = CreateDefender(1);
        defender.CanUseItem = true;
        defender.CanCast = true;
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 1));

        CombatDamageService.Apply(defender, 1);

        Assert.True(defender.CanUseItem);
        Assert.True(defender.CanCast);
        Assert.Equal(1, Assert.Single(defender.Character.Effects).OnRemove);
    }

    [Theory]
    [InlineData(0xB3, true, 0, 0)]
    [InlineData(0xB3, false, 0, 0)]
    [InlineData(0xB2, true, 0xB2, 7)]
    [InlineData(0xB2, false, 0xB2, 7)]
    public void HitPointZeroFearRemovalRestoresNpcAndTurnedState(
        byte npc, bool turned, byte expectedNpc, byte expectedQuickFight)
    {
        // effhndlr.pas:2037-2045 resets turned and clears npc/quickFight only for $B3.
        var defender = CreateDefender(1);
        defender.Character.Identity.SetNpc(npc);
        defender.Character.Runtime.QuickFight = 7;
        defender.Panicked = turned;
        defender.Character.AddEffect(new(KnownEffectIds.Fear, 0, 0, 255));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.False(defender.Panicked);
        Assert.Equal(expectedNpc, defender.Character.Identity.Npc);
        Assert.Equal(expectedQuickFight, defender.Character.Runtime.QuickFight);
        Assert.Equal(KnownEffectIds.Fear, Assert.Single(result.EffectsRemoved));
    }

    [Fact]
    public void HitPointZeroFearRemovalSkipsDisabledFirstNode()
    {
        // fxengine.pas:280-287 removes the first matching node and tests its onRemove.
        var defender = CreateDefender(1);
        defender.Character.Identity.SetNpc(0xB3);
        defender.Character.Runtime.QuickFight = 7;
        defender.Panicked = true;
        defender.Character.AddEffect(new(KnownEffectIds.Fear, 0, 0, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Fear, 0, 0, 1));

        CombatDamageService.Apply(defender, 1);

        Assert.True(defender.Panicked);
        Assert.Equal(0xB3, defender.Character.Identity.Npc);
        Assert.Equal(7, defender.Character.Runtime.QuickFight);
        Assert.Equal(1, Assert.Single(defender.Character.Effects).OnRemove);
    }

    [Fact]
    public void ConfusedBerserkRemovalPrecedesFearRemoval()
    {
        // gdconsts.pas:310-311 orders 107 before 111; effhndlr.pas:2014-2018
        // clears npc first, so EffFear leaves quickFight unchanged.
        var defender = CreateDefender(1);
        defender.Character.Identity.SetNpc(0xB3);
        defender.Character.Runtime.QuickFight = 7;
        defender.Panicked = true;
        defender.Character.AddEffect(new(KnownEffectIds.Fear, 0, 0, 1));
        defender.Character.AddEffect(new(KnownEffectIds.ConfusedBerserk, 0, 1, 1));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.Equal(new[] { KnownEffectIds.ConfusedBerserk, KnownEffectIds.Fear }, result.EffectsRemoved);
        Assert.Equal(0, defender.Character.Identity.Npc);
        Assert.Equal(7, defender.Character.Runtime.QuickFight);
        Assert.False(defender.Panicked);
    }

    private static CombatantState CreateDefender(byte hitPoints)
    {
        var character = new Character(
            new(
                new(1),
                "Defender",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = hitPoints,
        };
        return new(character, CombatSide.Player, new(0, 0), true);
    }
}
