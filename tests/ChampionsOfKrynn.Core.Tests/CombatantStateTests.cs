using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatantStateTests
{
    [Fact]
    public void MovementRateUsesCurrentMovementPartyBonusAndHaste()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.CurrentMovement = 12;
        combatant.Character.AddEffect(
            new(KnownEffectIds.Hasted, 0, 1, 0));

        var movement = combatant.CalculateMovementRate(3);

        // CH-1 (user, 2026-12-24): haste doubles 12 before the zone adds 3; CoK's source gives 60.
        Assert.Equal(54, movement);
    }

    [Fact]
    public void MovementRateIgnoresPartyBonusForEnemySide()
    {
        var combatant = CreateCombatant(1, CombatSide.Enemy, 12);

        Assert.Equal(24, combatant.CalculateMovementRate(3));
    }

    [Fact]
    public void MovementRateHasNoUpperLimitOfNinetySix()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);

        // CH-2 (user, 2026-12-24): CoK's source makes a movement above 96 count as 1.
        Assert.Equal(194, combatant.CalculateMovementRate(85));
    }

    [Fact]
    public void ZeroCurrentMovementStaysZeroAndDoesNotUseTheBase()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.CurrentMovement = 0;

        // CH-2 (user, 2026-12-24): CoK's source raises 0 to 1.
        Assert.Equal(0, combatant.CalculateMovementRate());
    }

    [Fact]
    public void PartyMovementModifierUsesSourceByteAssignment()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);

        Assert.Equal(24, combatant.CalculateMovementRate(256));
    }

    [Fact]
    public void HastedMovementStopsAtTheLargestByte()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 96);
        combatant.Character.AddEffect(
            new(KnownEffectIds.Hasted, 0, 1, 0));

        // CH-2 (user, 2026-12-24): the source's byte wraps to 128.
        Assert.Equal(255, combatant.CalculateMovementRate());
    }

    [Fact]
    public void DuplicateRateEffectsApplyOnceToCombatMovement()
    {
        // cbtacts.pas:252-255 and fxengine.pas:459-461: 12*2*2/2 = 24.
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.AddEffect(new(KnownEffectIds.Slowed, 0, 0, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Slowed, 0, 0, 0));

        Assert.Equal(24, combatant.CalculateMovementRate());
    }

    [Fact]
    public void ReadyingMeleeWeaponPreservesCharacterAttackRate()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.Attacks = 5;

        combatant.SetPrimaryWeapon(new(2, 1, 4));

        Assert.Equal(5, combatant.PrimaryHalfAttackRate);
    }

    [Fact]
    public void UninitializedAttackRateUsesCharacterCreationDefault()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);

        Assert.Null(combatant.Character.Runtime.Attacks);
        Assert.Equal(2, combatant.PrimaryHalfAttackRate);
    }

    [Fact]
    public void ExplicitZeroAttackRateIsNotReplacedByDefault()
    {
        var character = CreateCombatant(1, CombatSide.Player, 12).Character;
        character.Runtime.Attacks = 0;
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);

        Fight(combatant).RecalcAttacksLeft(combatant);

        Assert.Equal(0, combatant.AttacksLeft1);
    }

    [Fact]
    public void ReadyingRangedWeaponUsesWeaponRateOfFire()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.Attacks = 5;

        combatant.SetPrimaryWeapon(new(
            6,
            1,
            4,
            Range: 6,
            Ranged: true));

        Assert.Equal(6, combatant.PrimaryHalfAttackRate);
    }

    [Fact]
    public void ReadyingRangedWeaponUsesSourceMinimumRateOfFire()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);

        combatant.SetPrimaryWeapon(new(
            1,
            1,
            4,
            Range: 6,
            Ranged: true));

        Assert.Equal(2, combatant.PrimaryHalfAttackRate);
    }

    [Fact]
    public void ShieldRaisesFrontArmorClassToSourceMinimum()
    {
        // effhndlr.pas:894-895 sets a stored acCur[0] below 57 to 57:
        // decoded, an armor class above 3 becomes 3, and a better one
        // is kept.
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.FrontArmorClass = 8;
        combatant.Character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));
        var fight = Fight(combatant);

        fight.Effects.Trigger(EffectCondition.DefenderArmorClass, combatant);

        Assert.Equal(3, combatant.FrontArmorClass);

        combatant.Character.Runtime.FrontArmorClass = -2;
        fight.Effects.Trigger(EffectCondition.DefenderArmorClass, combatant);

        Assert.Equal(-2, combatant.FrontArmorClass);
    }

    [Fact]
    public void RuntimeArmorClassPreservesZeroAndNegativeValues()
    {
        var character = CreateCombatant(1, CombatSide.Player, 12).Character;
        character.Progression = new()
        {
            BaseArmorClass = 10,
        };
        character.Runtime.FrontArmorClass = 0;
        character.Runtime.RearArmorClass = -2;
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);

        Assert.Equal(0, combatant.FrontArmorClass);
        Assert.Equal(-2, combatant.RearArmorClass);
    }

    [Fact]
    public void DuplicateArmorClassEffectsApplyOnce()
    {
        // fxengine.pas:424-426: condition 11 runs Blind (33) once. CombatBonus (57) is not in it (effhndlr.pas:1331-1336).
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.RearArmorClass = 10;
        combatant.Character.Runtime.FrontArmorClass = 10;
        combatant.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        combatant.Character.AddEffect(new(new(EffectKind.CombatBonus), 0, 1, 0));
        combatant.Character.AddEffect(new(new(EffectKind.CombatBonus), 0, 1, 0));

        Fight(combatant).Effects.Trigger(EffectCondition.DefenderArmorClass, combatant);

        Assert.Equal(14, combatant.FrontArmorClass);
        Assert.Equal(14, combatant.RearArmorClass);
    }

    [Fact]
    public void HasteWrapsAttackRateBeforeRoundAttackConversion()
    {
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.Attacks = 128;
        combatant.Character.AddEffect(
            new(KnownEffectIds.Hasted, 0, 1, 0));

        Fight(combatant).RecalcAttacksLeft(combatant);

        Assert.Equal(0, combatant.AttacksLeft1);
    }

    [Fact]
    public void DuplicateHasteAppliesOnceToRoundAttackRate()
    {
        // cbtacts.pas:573-578 applies condition 18 before attacks-from-rate conversion.
        var combatant = CreateCombatant(1, CombatSide.Player, 12);
        combatant.Character.Runtime.Attacks = 2;
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0, 0));

        Fight(combatant).RecalcAttacksLeft(combatant);

        Assert.Equal(2, combatant.AttacksLeft1);
    }

    [Fact]
    public void CombatRoundUsesPartyMovementModifierOnlyForPlayerSide()
    {
        var player = CreateCombatant(1, CombatSide.Player, 12);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 12);
        var fight = new ChampionsFight(
            [player, enemy], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new FixedRandom(), new AttackSounds(1, 2, 3))
        {
            PartyMovementModifier = 3,
        };
        var spells = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        var services = new ChampionsFightServices(
            fight, new ChampionsAiServices(fight, spells, new ChampionsAiSettings { MoraleBase = 100 }));
        services.PrepareFight();

        Assert.Equal(30, services.RecalcMovement(player));
        Assert.Equal(24, services.RecalcMovement(enemy));
    }

    private static ChampionsFight Fight(CombatantState combatant) =>
        new(
            [combatant], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new FixedRandom(), new AttackSounds(1, 2, 3));

    private static CombatantState CreateCombatant(
        int id,
        CombatSide side,
        byte movement) =>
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
                Progression = new() { MovementBase = movement },
            },
            side,
            new(id, 1),
            side == CombatSide.Player);

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
