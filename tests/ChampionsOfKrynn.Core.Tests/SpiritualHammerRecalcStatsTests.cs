using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ModernGoldBox.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// effhndlr.pas:937-983 EffSpiritualHammer ends with CharHlp.RecalcStats
/// (line 982) whether the hammer is added or removed.
/// </summary>
public sealed class SpiritualHammerRecalcStatsTests
{
    [Fact]
    public void CampCastRecalculatesAfterGrantingHammer()
    {
        // magic.pas:1410-1414 calls handler 23 with removed False; lines
        // 954-980 add the hammer, line 982 runs RecalcStats.
        var caster = Character(CharacterClass.Cleric);
        caster.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));
        caster.Runtime.AdjustedThac0 = 99;

        var result = new CampCastCommand(
                new FixedRandom(1),
                statsRecalculation: new EquipmentRecalculationService(
                    Catalog()))
            .Execute(caster, caster, new(SpellKind.SpiritualHammer));

        Assert.True(result.Succeeded);
        Assert.NotNull(SpiritualHammerService.FindItem(caster));
        AssertRecalculated(caster);
    }

    [Fact]
    public void CombatExpiryRemovesHammerThenRecalculates()
    {
        // effhndlr.pas:951-952 remove the hammer; line 982 recalculates.
        var character = Character(CharacterClass.Cleric);
        SpiritualHammerService.EnsureItem(character, null);
        character.AddEffect(new(KnownEffectIds.SpiritualHammer, 0, 1, 1));
        character.Runtime.AdjustedThac0 = 99;
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);
        var fight = new ChampionsFight(
            [combatant], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(Catalog()), new FixedRandom(1), new AttackSounds(1, 2, 3));
        var spells = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        var ai = new ChampionsAiServices(fight, spells, new ChampionsAiSettings { MoraleBase = 100 });
        new ChampionsFightServices(fight, ai).PrepareFight();

        var expired = character.RemoveEffectWithResult(
            KnownEffectIds.SpiritualHammer,
            null);

        Assert.Null(SpiritualHammerService.FindItem(character));
        AssertRecalculated(character);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void CampExpiryRemovesHammerThenRecalculates()
    {
        var character = Character(CharacterClass.Cleric);
        SpiritualHammerService.EnsureItem(character, null);
        character.AddEffect(new(KnownEffectIds.SpiritualHammer, 5, 1, 1));
        character.Runtime.AdjustedThac0 = 99;
        var recalculation = new EquipmentRecalculationService(Catalog());
        var camp = new CampSession(new Party([character]))
        {
            StatsRecalculation = member => recalculation.Recalculate(member),
        };

        var result = camp.RestFor(5);

        Assert.Null(SpiritualHammerService.FindItem(character));
        AssertRecalculated(character);
        var expired = Assert.Single(result.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void CampExpiryWithoutCatalogStaysIncomplete()
    {
        var character = Character(CharacterClass.Cleric);
        SpiritualHammerService.EnsureItem(character, null);
        character.AddEffect(new(KnownEffectIds.SpiritualHammer, 5, 1, 1));

        var result = new CampSession(new Party([character]))
            .RestFor(5);

        Assert.Null(SpiritualHammerService.FindItem(character));
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerIncomplete);
    }

    // charhlp.pas:723-726: with no primary weapon thac0Adj is thac0Base
    // plus the Strength to-hit adjustment.
    private static void AssertRecalculated(Character character) =>
        Assert.Equal(
            character.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(character),
            (int)character.Runtime.AdjustedThac0!);

    private static BaseItemCatalog Catalog() =>
        new(
        [
            new(
                KnownItemTypes.SpiritualHammer,
                new(
                    Slot: 0,
                    Hands: 1,
                    LargeDamageRolls: 1,
                    LargeDamageDice: 4,
                    LargeDamageModifier: 0,
                    RateOfFire: 0,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 1,
                    SmallDamageDice: 4,
                    SmallDamageModifier: 1,
                    Range: 0,
                    ClassMask: 0xFF,
                    Properties: 0)),
        ]);

    private static Character Character(CharacterClass characterClass)
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caster 1",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(10, 10);
        character.Abilities[Ability.Intelligence] = new(10, 10);
        character.Progression.SetClassLevel((int)characterClass, 1);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
