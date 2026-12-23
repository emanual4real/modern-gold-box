using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EffectModifierServiceTests
{
    [Fact]
    public void StacksAttackModifiersInEffectOrderIndependently()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.Bless), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));

        var modifier = new EffectModifierService().GetModifier(
            character,
            EffectModifierKind.AttackRoll);

        Assert.Equal(-1, modifier);
    }

    [Theory]
    [InlineData(26, 0x80, 1)]
    [InlineData(26, 0, 0)]
    public void DwarfTypeAttackModifiersUseOpposingCharacter(
        byte id,
        byte opposingCharacterType,
        int expected)
    {
        // effhndlr.pas:994-1001 and 1270-1275.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        var opposing = CreateCharacter();
        opposing = new Character(
            new CharacterIdentity(
                new(2),
                "Opposing",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0)
            {
                CharacterType = opposingCharacterType,
            },
            new(),
            new());
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetModifier(
            character,
            EffectModifierKind.AttackRoll,
            opposingCharacter: opposing));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, -1)]
    [InlineData(33, -4)]
    [InlineData(36, -4)]
    [InlineData(57, 2)]
    [InlineData(118, -2)]
    [InlineData(119, -1)]
    public void AttackModifiersUseOnlyFirstMatchingEffect(byte id, int expected)
    {
        // fxengine.pas:419-422 calls TriggerEffect once per ID; 319-341 and
        // charhlp.pas:1293-1305 find and dispatch only the first matching node.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        character.AddEffect(new(EffectId.FromChampions(id), 0, 2, 1));
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetModifier(character, EffectModifierKind.AttackRoll));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(expected, service.GetModifier(character, EffectModifierKind.AttackRoll));
        character.RemoveEffect(EffectId.FromChampions(id));
        // The second node has onRemove set. For 118 and 119 its handler
        // (effhndlr.pas:2099-2107) takes 2 or 1 from the global gAttackRoll,
        // which the next roll overwrites (fxengine.pas:552, 568), so no
        // modifier is left.
        Assert.Equal(0, service.GetModifier(character, EffectModifierKind.AttackRoll));
    }

    [Fact]
    public void DistinctAttackPenaltiesBothApplyWhenDuplicated()
    {
        // effhndlr.pas:2099-2107 applies -2 for 118 and -1 for 119.
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.MinusOneAttack), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.MinusOneAttack), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));

        Assert.Equal(-3, new EffectModifierService().GetModifier(
            character, EffectModifierKind.AttackRoll));
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(0, 16, -1)]
    [InlineData(1, 16, 1)]
    [InlineData(1, 0, -1)]
    public void PrayerUsesSideAndFirstMatchingEffect(
        sbyte hostile,
        byte prayerStrength,
        int attackModifier)
    {
        // effhndlr.pas:1296-1305 compares hostile to strength $10 side.
        var character = CreateCharacter();
        character.Runtime.Hostile = hostile;
        character.AddEffect(new(KnownEffectIds.Prayer, 0, prayerStrength, 0));
        character.AddEffect(new(KnownEffectIds.Prayer, 0, (byte)(prayerStrength ^ 0x10), 0));
        var service = new EffectModifierService();

        Assert.Equal(attackModifier, service.GetModifier(
            character, EffectModifierKind.AttackRoll));
        Assert.Equal(attackModifier, service.GetModifier(
            character, EffectModifierKind.SavingThrow));
    }

    [Fact]
    public void BlindnessAppliesToBothArmorClassesAndSave()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            4,
            service.GetModifier(character, EffectModifierKind.FrontArmorClass));
        Assert.Equal(
            4,
            service.GetModifier(character, EffectModifierKind.RearArmorClass));
        Assert.Equal(
            -4,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 1));
    }

    [Fact]
    public void CombatBonusImprovesArmorClassByTwo()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.CombatBonus), 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            -2,
            service.GetModifier(character, EffectModifierKind.FrontArmorClass));
        Assert.Equal(
            -2,
            service.GetModifier(character, EffectModifierKind.RearArmorClass));
        Assert.Equal(
            2,
            service.GetModifier(character, EffectModifierKind.AttackRoll));
    }

    [Theory]
    [InlineData(33, EffectModifierKind.FrontArmorClass, 4)]
    [InlineData(33, EffectModifierKind.RearArmorClass, 4)]
    [InlineData(57, EffectModifierKind.FrontArmorClass, -2)]
    [InlineData(57, EffectModifierKind.RearArmorClass, -2)]
    public void ArmorClassModifiersUseOnlyFirstMatchingEffect(
        byte id,
        EffectModifierKind kind,
        int expected)
    {
        // fxengine.pas:418-422 calls one handler per ID; charhlp.pas:1293-1305
        // finds only the first matching node. effhndlr.pas:1056-1062 and 1331-1336.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        character.AddEffect(new(EffectId.FromChampions(id), 0, 2, 1));
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetModifier(character, kind));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(expected, service.GetModifier(character, kind));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(0, service.GetModifier(character, kind));
    }

    [Fact]
    public void ConstitutionSaveBonusOnlyAppliesToAllowedTypes()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(15, 15);
        character.AddEffect(new(new(EffectKind.ConstitutionSaveBonus), 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            4,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 0));
        Assert.Equal(
            0,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 1));
    }

    [Fact]
    public void ConstitutionSaveBonusCoversEveryAbilityAndAllowedSaveType()
    {
        // effhndlr.pas:1907-1919 grants 1-5 only for saves 0/2/4
        // and Constitution 4-20.
        for (var constitution = 0; constitution <= byte.MaxValue; constitution++)
        {
            var character = CreateCharacter();
            character.Abilities[Ability.Constitution] =
                new((byte)constitution, (byte)constitution);
            character.AddEffect(new(KnownEffectIds.ConSpellSave, 0, 1, 0));
            var service = new EffectModifierService();
            var expectedBonus = constitution switch
            {
                >= 4 and <= 6 => 1,
                >= 7 and <= 10 => 2,
                >= 11 and <= 13 => 3,
                >= 14 and <= 17 => 4,
                >= 18 and <= 20 => 5,
                _ => 0,
            };

            foreach (var saveType in new[] { 0, 1, 2, 3, 4 })
            {
                var allowed = saveType is 0 or 2 or 4;
                Assert.Equal(
                    allowed ? expectedBonus : 0,
                    service.GetModifier(
                        character,
                        EffectModifierKind.SavingThrow,
                        saveType));
            }
        }
    }

    [Theory]
    [InlineData(8, 2, 2)]
    [InlineData(8, 5, 2)]
    [InlineData(8, 8, 2)]
    [InlineData(8, 0, 0)]
    [InlineData(45, 2, 2)]
    [InlineData(45, 5, 2)]
    [InlineData(45, 8, 2)]
    [InlineData(45, 0, 0)]
    [InlineData(9, 0, 2)]
    [InlineData(9, 3, 2)]
    [InlineData(9, 6, 2)]
    [InlineData(9, 2, 0)]
    [InlineData(46, 0, 2)]
    [InlineData(46, 3, 2)]
    [InlineData(46, 6, 2)]
    [InlineData(46, 2, 0)]
    public void ProtectionEffectsDependOnOpposingAlignment(
        byte id,
        sbyte opposingAlignment,
        int expected)
    {
        // effhndlr.pas:809-823 protects evil/good targets against aligned attackers.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        var opposingCharacter = CreateCharacter(opposingAlignment);
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetModifier(
            character,
            EffectModifierKind.SavingThrow,
            saveType: 0,
            opposingCharacter: opposingCharacter));
    }

    [Theory]
    [InlineData(33, EffectModifierKind.SavingThrow, 0, -4)]
    [InlineData(36, EffectModifierKind.SavingThrow, 0, -4)]
    [InlineData(94, EffectModifierKind.SavingThrow, 0, 4)]
    [InlineData(94, EffectModifierKind.SavingThrow, 1, 0)]
    [InlineData(94, EffectModifierKind.SavingThrow, 2, 4)]
    [InlineData(94, EffectModifierKind.SavingThrow, 3, 0)]
    [InlineData(94, EffectModifierKind.SavingThrow, 4, 4)]
    [InlineData(17, EffectModifierKind.SavingThrow, 0, 1)]
    [InlineData(10, EffectModifierKind.ColdSave, 0, 3)]
    [InlineData(20, EffectModifierKind.FireSave, 0, 3)]
    [InlineData(61, EffectModifierKind.FireSave, 0, 4)]
    public void SaveModifiersUseOnlyFirstMatchingEffect(
        byte id,
        EffectModifierKind kind,
        int saveType,
        int expected)
    {
        // fxengine.pas:319-341,432-437 dispatches each ID once;
        // effhndlr.pas:827-832,908-913,1056-1062,1110-1114,1382-1392,1907-1920.
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(15, 15);
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        character.AddEffect(new(EffectId.FromChampions(id), 0, 2, 1));
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetModifier(character, kind, saveType));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(expected, service.GetModifier(character, kind, saveType));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(0, service.GetModifier(character, kind, saveType));
    }

    [Fact]
    public void DistinctFireSaveEffectsBothApplyWhenDuplicated()
    {
        // effhndlr.pas:908-913,1382-1392 adds 3 and 4 for fire.
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.RingOfFireResistance), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.RingOfFireResistance), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));

        Assert.Equal(7, new EffectModifierService().GetElementalSaveModifier(
            character, DamageElement.Fire));
    }

    [Theory]
    [InlineData(50, DamageElement.None, 0)]
    [InlineData(50, DamageElement.Fire, 0)]
    [InlineData(50, DamageElement.Cold, 2)]
    [InlineData(54, DamageElement.None, 0)]
    [InlineData(54, DamageElement.Fire, 2)]
    [InlineData(54, DamageElement.Cold, 0)]
    public void VulnerabilityAddsOppositeElementSaveBonusOnce(
        byte id,
        DamageElement element,
        int expected)
    {
        // fxengine.pas:319-341,432-437; effhndlr.pas:1308-1321.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));
        character.AddEffect(new(EffectId.FromChampions(id), 0, 2, 1));
        var service = new EffectModifierService();

        Assert.Equal(expected, service.GetElementalSaveModifier(character, element));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(expected, service.GetElementalSaveModifier(character, element));
        character.RemoveEffect(EffectId.FromChampions(id));
        Assert.Equal(0, service.GetElementalSaveModifier(character, element));
    }

    [Theory]
    [InlineData(DamageElement.Fire)]
    [InlineData(DamageElement.Cold)]
    public void VulnerabilitySaveBonusStacksWithResistance(DamageElement element)
    {
        // effhndlr.pas:827-832,908-913,1308-1321: +3 resistance and +2 vulnerability.
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.FireShieldHot), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.FireShieldCold), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.ResistCold), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));

        Assert.Equal(5, new EffectModifierService().GetElementalSaveModifier(character, element));
    }

    [Fact]
    public void ColdImmunityCancelsColdDamage()
    {
        // effhndlr.pas:1941-1943 nullifies Cold element damage.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.ImmuneCold, 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(0, service.ModifyDamage(
            character,
            8,
            1,
            DamageElement.Cold,
            saved: false));
        Assert.Equal(8, service.ModifyDamage(
            character,
            8,
            1,
            DamageElement.Fire,
            saved: false));
    }

    [Fact]
    public void ColdImmunityCoversEveryDamageAndDuplicateNodeDomain()
    {
        // effhndlr.pas:1941-1943: elementMask $02 nullifies pending damage.
        for (var damage = 0; damage <= byte.MaxValue; damage++)
        {
            foreach (var element in Enum.GetValues<DamageElement>())
            {
                var character = CreateCharacter();
                character.AddEffect(new(KnownEffectIds.ImmuneCold, 0, 1, 0));
                character.AddEffect(new(KnownEffectIds.ImmuneCold, 0, 2, 1));
                var service = new EffectModifierService();

                Assert.Equal(
                    element == DamageElement.Cold ? 0 : damage,
                    service.ModifyDamage(
                        character,
                        damage,
                        1,
                        element,
                        saved: false));
            }
        }
    }

    [Fact]
    public void RingFireResistanceCoversFireMaskDiceAndMagicSaveDomains()
    {
        // effhndlr.pas:1382-1392 subtracts 2 per fire die, raises save
        // by 4, and nullifies nonmagical fire via elementMask $08.
        for (var diceCount = 0; diceCount <= 20; diceCount++)
        {
            for (var mask = 0; mask <= byte.MaxValue; mask++)
            {
                var character = CreateCharacter();
                character.AddEffect(new(new(EffectKind.RingOfFireResistance), 0, 1, 0));
                var service = new EffectModifierService();
                var fire = (mask & 0x01) != 0;
                var magical = (mask & 0x08) != 0;
                var damage = diceCount == 0 ? 0 : diceCount * 6;
                var expected = fire
                    ? Math.Max(diceCount, damage - diceCount * 2)
                    : damage;

                Assert.Equal(expected,
                    service.ModifyRingFireDamage(
                        character,
                        damage,
                        diceCount,
                        (byte)mask));
                Assert.Equal(
                    4,
                    service.GetModifier(
                        character,
                        EffectModifierKind.FireSave));
            }
        }
    }

    [Fact]
    public void ImmuneBreathCancelsOnlyBreathElementMask()
    {
        // effhndlr.pas:1624-1629: elementMask $20 nullifies Breath damage.
        for (var mask = 0; mask <= byte.MaxValue; mask++)
        {
            var character = CreateCharacter();
            character.AddEffect(new(KnownEffectIds.ImmuneBreath, 0, 1, 0));
            character.AddEffect(new(KnownEffectIds.ImmuneBreath, 0, 2, 1));
            var service = new EffectModifierService();

            Assert.Equal(
                (mask & 0x20) != 0 ? 0 : 12,
                service.ModifyBreathDamage(character, 12, (byte)mask));
        }
    }

    [Fact]
    public void HasteAndSlowModifyRatesDeterministically()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Hasted, 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            24,
            service.ModifyRate(character, 12, EffectModifierKind.MovementRate));
        character.AddEffect(new(KnownEffectIds.Slowed, 0, 1, 0));
        Assert.Equal(
            12,
            service.ModifyRate(character, 12, EffectModifierKind.MovementRate));
    }

    [Theory]
    [InlineData(EffectModifierKind.MovementRate)]
    [InlineData(EffectModifierKind.AttackRate)]
    public void RateEffectsApplyAtMostOnceInSourceOrderForEveryByteRate(EffectModifierKind kind)
    {
        // fxengine.pas:319-341,459-461 dispatches first Haste then first Slow;
        // effhndlr.pas:1131,1242 doubles the byte then shifts it right.
        var service = new EffectModifierService();
        for (var hasteCount = 0; hasteCount <= 2; hasteCount++)
        for (var slowCount = 0; slowCount <= 2; slowCount++)
        for (var slowFirst = 0; slowFirst <= 1; slowFirst++)
        {
            var character = CreateCharacter();
            if (slowFirst == 1)
                AddEffects(KnownEffectIds.Slowed, slowCount);
            AddEffects(KnownEffectIds.Hasted, hasteCount);
            if (slowFirst == 0)
                AddEffects(KnownEffectIds.Slowed, slowCount);

            for (var rate = 0; rate <= byte.MaxValue; rate++)
            {
                var expected = hasteCount > 0 ? (rate * 2) % 256 : rate;
                if (slowCount > 0)
                    expected /= 2;
                Assert.Equal(expected, service.ModifyRate(character, rate, kind));
            }

            void AddEffects(EffectId id, int count)
            {
                for (var index = 0; index < count; index++)
                    character.AddEffect(new(id, 0, 0, 0));
            }
        }
    }

    [Fact]
    public void ElementalResistanceAndVulnerabilityTransformDamage()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            4,
            service.ModifyDamage(
                character,
                8,
                1,
                DamageElement.Fire,
                saved: false));
        Assert.Equal(
            3,
            service.GetElementalSaveModifier(character, DamageElement.Fire));

        character.AddEffect(new(new(EffectKind.FireShieldHot), 0, 1, 0));
        Assert.Equal(
            8,
            service.ModifyDamage(
                character,
                8,
                1,
                DamageElement.Fire,
                saved: false));
    }

    [Theory]
    [InlineData(93, 0x81, 5)]
    [InlineData(93, 0x20, 10)]
    [InlineData(100, 0, 5)]
    [InlineData(100, 1, 5)]
    [InlineData(100, 2, 10)]
    public void DefenderWeaponDefenseFlagsHalveDamage(
        byte effectId,
        byte defenseFlags,
        int expected)
    {
        // effhndlr.pas:1899-1904 and 1953-1960 use base-item defenseFlags.
        var defender = CreateCharacter();
        defender.AddEffect(new(EffectId.FromChampions(effectId), 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(expected, service.ModifyDefenderWeaponDamage(
            defender,
            10,
            defenseFlags));
    }

    [Fact]
    public void HalfPierceBashCoversEveryDefenseFlagDomain()
    {
        // effhndlr.pas:1899-1904 halves damage only when flags $81 is nonzero.
        for (var flags = 0; flags <= byte.MaxValue; flags++)
        {
            var defender = CreateCharacter();
            defender.AddEffect(new(KnownEffectIds.HalfPierceBash, 0, 1, 0));
            var service = new EffectModifierService();
            var expected = ((byte)flags & 0x81) != 0 ? 5 : 10;

            Assert.Equal(expected, service.ModifyDefenderWeaponDamage(
                defender,
                10,
                (byte)flags));
        }
    }

    [Fact]
    public void HalfSlashPierceCoversEveryDefenseFlagDomain()
    {
        // effhndlr.pas:1953-1960 halves damage for flags zero or bit $01.
        for (var flags = 0; flags <= byte.MaxValue; flags++)
        {
            var defender = CreateCharacter();
            defender.AddEffect(new(KnownEffectIds.HalfSlashPierce, 0, 1, 0));
            var service = new EffectModifierService();
            var expected = flags == 0 || (((byte)flags & 0x01) != 0) ? 5 : 10;

            Assert.Equal(expected, service.ModifyDefenderWeaponDamage(
                defender,
                10,
                (byte)flags));
        }
    }

    [Fact]
    public void EnfeeblementSubtractsQuarterOnceForEveryDomainValue()
    {
        // effhndlr.pas:1016-1018; fxengine.pas:387-390 dispatches effect 29.
        var character = CreateCharacter();
        var service = new EffectModifierService();

        for (var damage = 0; damage <= byte.MaxValue; damage++)
        {
            Assert.Equal(damage, service.ModifyWeaponDamage(character, damage));
            var expected = damage - ((damage >> 1) >> 1);
            character.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));
            Assert.Equal(expected, service.ModifyWeaponDamage(character, damage));
            character.RemoveEffect(KnownEffectIds.Enfeebled);
            character.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));
            character.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));
            Assert.Equal(expected, service.ModifyWeaponDamage(character, damage));
            character.RemoveEffect(KnownEffectIds.Enfeebled);
            character.RemoveEffect(KnownEffectIds.Enfeebled);
        }
    }

    [Theory]
    [InlineData(300, 33)]
    [InlineData(255, 192)]
    [InlineData(256, 0)]
    public void EnfeeblementReadsSetAttackReplacementAsByte(
        int replacement,
        int expected)
    {
        // effhndlr.pas:792-806 EffSetAttackDamage stores its sum in the Byte
        // currentDamage (gdvars.pas:396) before effect 29 runs
        // (fxengine.pas:388): 300 wraps to 44, which loses 11.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));

        Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
            character,
            10,
            setAttackReplacement: replacement));
    }

    [Theory]
    [InlineData(0, 0, 10)]
    [InlineData(8, 5, 15)]
    [InlineData(8, 0, 10)]
    [InlineData(0, 5, 10)]
    public void RangerDamageBonusUsesTargetTypeAndOneFirstEffect(
        byte targetCharacterType,
        sbyte rangerLevel,
        int expected)
    {
        // effhndlr.pas:1982-1986; fxengine.pas:387-390.
        var attacker = CreateCharacter();
        attacker.Progression.SetClassLevel((int)CharacterClass.Ranger, rangerLevel);
        attacker.AddEffect(new(KnownEffectIds.RangerDamageBonus, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.RangerDamageBonus, 0, 1, 0));
        var defender = CreateCharacter();
        defender = new Character(
            new CharacterIdentity(
                new(2),
                "Defender",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0)
            {
                CharacterType = targetCharacterType,
            },
            new(),
            new());

        Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
            attacker,
            10,
            defender));
    }

    [Fact]
    public void TypeDamageBonusCoversEveryCharacterTypeDomain()
    {
        // effhndlr.pas:2076-2080 adds 3 only when characterType bit $20 is set.
        for (var characterType = 0; characterType <= byte.MaxValue; characterType++)
        {
            var attacker = CreateCharacter();
            attacker.AddEffect(new(KnownEffectIds.TypeDamageBonus, 0, 1, 0));
            attacker.AddEffect(new(KnownEffectIds.TypeDamageBonus, 0, 2, 1));
            var defender = new Character(
                new CharacterIdentity(
                    new(2),
                    "Defender",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CharacterType = (byte)characterType,
                },
                new(),
                new());

            var expected = ((byte)characterType & 0x20) != 0 ? 13 : 10;
            Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
                attacker,
                10,
                defender));
        }
    }

    [Fact]
    public void RangerDamageBonusCoversEveryLevelAndTargetTypeDomain()
    {
        // effhndlr.pas:1982-1986 adds the Ranger class level when
        // target characterType bit $08 is set.
        for (var rangerLevel = 0; rangerLevel <= sbyte.MaxValue; rangerLevel++)
        {
            foreach (var targetType in new byte[] { 0, 0x08, 0x80, 0x88 })
            {
                var attacker = CreateCharacter();
                attacker.Progression.SetClassLevel(
                    (int)CharacterClass.Ranger,
                    (sbyte)rangerLevel);
                attacker.AddEffect(new(
                    KnownEffectIds.RangerDamageBonus,
                    0,
                    1,
                    0));
                attacker.AddEffect(new(
                    KnownEffectIds.RangerDamageBonus,
                    0,
                    2,
                    1));
                var defender = new Character(
                    new CharacterIdentity(
                        new(2),
                        "Defender",
                        Race.Human,
                        CharacterClass.Fighter,
                        0,
                        0)
                    {
                        CharacterType = targetType,
                    },
                    new(),
                    new());

                var expected = targetType == 0x08 || targetType == 0x88
                    ? 10 + rangerLevel
                    : 10;
                Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
                    attacker,
                    10,
                    defender));
            }
        }
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(0x20, 13)]
    [InlineData(0x25, 13)]
    public void TypeDamageBonusUsesTargetTypeOnce(
        byte targetCharacterType,
        int expected)
    {
        // effhndlr.pas:2076-2080; fxengine.pas:387-390.
        var attacker = CreateCharacter();
        attacker.AddEffect(new(KnownEffectIds.TypeDamageBonus, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.TypeDamageBonus, 0, 1, 0));
        var defender = new Character(
            new CharacterIdentity(
                new(2),
                "Defender",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0)
            {
                CharacterType = targetCharacterType,
            },
            new(),
            new());

        Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
            attacker,
            10,
            defender));
    }

    [Fact]
    public void DragonlanceCoversEveryTargetFlagAndCurrentHitPointDomain()
    {
        // effhndlr.pas:2067-2071 replaces 10 damage with wielder current HP
        // whenever targetFlags bit $01 is set.
        for (var targetFlags = 0; targetFlags <= byte.MaxValue; targetFlags++)
        {
            for (var currentHitPoints = 0; currentHitPoints <= byte.MaxValue; currentHitPoints++)
            {
                var attacker = CreateCharacter();
                attacker.CurrentHitPoints = (byte)currentHitPoints;
                attacker.AddEffect(new(KnownEffectIds.Dragonlance, 0, 1, 0));
                attacker.AddEffect(new(KnownEffectIds.Dragonlance, 0, 2, 1));
                var defender = CreateCharacter();
                defender.Runtime.TargetFlags = (byte)targetFlags;
                var expected = (targetFlags & 0x01) != 0
                    ? currentHitPoints
                    : 10;

                Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
                    attacker,
                    10,
                    defender));
            }
        }
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 17)]
    [InlineData(3, 17)]
    public void DragonlanceReplacesDamageForDragonTarget(
        byte targetFlags,
        int expected)
    {
        // effhndlr.pas:2067-2071; fxengine.pas:387-390.
        var attacker = CreateCharacter();
        attacker.CurrentHitPoints = 17;
        attacker.AddEffect(new(KnownEffectIds.Dragonlance, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.Dragonlance, 0, 1, 0));
        var defender = new Character(
            new CharacterIdentity(
                new(2),
                "Dragon",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        defender.Runtime.TargetFlags = targetFlags;

        Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
            attacker,
            10,
            defender));
    }

    [Theory]
    [InlineData(0, 0, 10)]
    [InlineData(0, 2, 10)]
    [InlineData(2, 0, 20)]
    [InlineData(2, 2, 10)]
    public void DisruptionDoublesDamageOnlyForLevelZeroUndead(
        byte targetCharacterType,
        sbyte undeadLevel,
        int expected)
    {
        // effhndlr.pas:2086-2093; fxengine.pas:387-390.
        var attacker = CreateCharacter();
        attacker.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));
        var defender = new Character(
            new CharacterIdentity(
                new(2),
                "Undead",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0)
            {
                CharacterType = targetCharacterType,
            },
            new(),
            new());
        defender.Runtime.LevelUndead = undeadLevel;

        Assert.Equal(expected, new EffectModifierService().ModifyWeaponDamage(
            attacker,
            10,
            defender));
    }

    [Theory]
    [InlineData(6, 0, 8, 7)]
    [InlineData(3, 0, 5, 4)]
    [InlineData(4, 2, 8, 7)]
    public void SetAttackDamageUsesSourceMeleeAndRangedFormulas(
        int roll,
        int itemPlus,
        int expectedMelee,
        int expectedRanged)
    {
        // effhndlr.pas:784-796 sets 1d6+Strength+2+item plus in melee
        // and 1d4+1+item plus at range.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(expectedMelee, service.GetSetAttackDamageReplacement(
            character,
            melee: true,
            meleeRoll: roll,
            rangedRoll: 0,
            itemPlus));
        Assert.Equal(
            expectedRanged,
            service.GetSetAttackDamageReplacement(
                character,
                melee: false,
                meleeRoll: 0,
                rangedRoll: roll,
                itemPlus));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 12)]
    [InlineData(3, 12)]
    public void DragonSlayerReplacesDamageAndAddsAttackBonus(
        byte targetFlags,
        int expectedAttackModifier)
    {
        // effhndlr.pas:1637-1644 replaces with 1d12*3+4+Strength;
        // fxengine.pas:418-422 adds 2 to the attack roll for dragon targets.
        var attacker = CreateCharacter();
        attacker.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));
        var defender = CreateCharacter();
        defender.Runtime.TargetFlags = targetFlags;
        var service = new EffectModifierService();

        Assert.Equal(expectedAttackModifier - 10,
            service.GetModifier(
                attacker,
                EffectModifierKind.AttackRoll,
                opposingCharacter: defender));
        Assert.Equal(expectedAttackModifier,
            service.ModifyWeaponDamage(
                attacker,
                10,
                defender,
                dragonSlayerReplacement:
                    targetFlags == 0 ? null : 12));
    }

    [Fact]
    public void DragonSlayerCoversEveryTargetFlagAndReplacementDomain()
    {
        // effhndlr.pas:1637-1644 uses targetFlags $01 and replaces damage
        // with 1d12*3+4+Strength.
        for (var targetFlags = 0; targetFlags <= byte.MaxValue; targetFlags++)
        {
            for (var replacement = 0; replacement <= byte.MaxValue; replacement++)
            {
                var attacker = CreateCharacter();
                attacker.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));
                attacker.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 2, 1));
                var defender = CreateCharacter();
                defender.Runtime.TargetFlags = (byte)targetFlags;
                var service = new EffectModifierService();

                Assert.Equal(
                    (targetFlags & 0x01) != 0 ? 2 : 0,
                    service.GetModifier(
                        attacker,
                        EffectModifierKind.AttackRoll,
                        opposingCharacter: defender));
                Assert.Equal(
                    (targetFlags & 0x01) != 0 ? replacement : 10,
                    service.ModifyWeaponDamage(
                        attacker,
                        10,
                        defender,
                        dragonSlayerReplacement:
                            (targetFlags & 0x01) != 0
                                ? replacement
                                : null));
            }
        }
    }

    private static Character CreateCharacter(sbyte alignment = 0) =>
        new(
            new CharacterIdentity(new(1), "Effects", Race.Human, CharacterClass.Fighter, 0, alignment),
            new(),
            new());
}
