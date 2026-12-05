using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCastCommandTests
{
    [Fact]
    public void BlessAppliesToAllSelectedPartyMembers()
    {
        var caster = CreateCharacter(1);
        var second = CreateCharacter(2);
        caster.Spells.SetMemorized(0, new(1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster, second],
                new(1));

        Assert.True(result.Succeeded);
        Assert.Single(caster.Effects, effect =>
            effect.Id == KnownEffectIds.Bless &&
            effect.Duration == 6);
        Assert.Single(second.Effects, effect =>
            effect.Id == KnownEffectIds.Bless &&
            effect.Duration == 6);
    }

    [Fact]
    public void CombatOnlyItemUseCanBeAcceptedWithoutConsumption()
    {
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var scroll = CreateScroll(new(9));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(9),
            SpellCastSource.FromItem(scroll),
            new(AcceptCombatOnlyItem: true));

        Assert.False(result.Succeeded);
        Assert.True(result.CombatOnlyItemAccepted);
        Assert.Single(caster.Inventory);
    }

    [Fact]
    public void MemorizedCombatOnlySpellCanBeLostOnPrompt()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(9));
        caster.Abilities[Ability.Intelligence] = new(9, 9);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(9),
            decision: new(LoseCombatOnlySpell: true));

        Assert.False(result.Succeeded);
        Assert.Null(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void ScrollCastConsumesLastMatchingEntryWithoutTouchingMemorizedSpells()
    {
        // viewchar.pas:806-814 and magic.pas:2588-2604: item casts use the
        // scroll and remove the last matching slot after a successful cast.
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        caster.Spells.SetMemorized(0, new(3));
        var scroll = CreateScroll(new(3), new(3));
        caster.AddItem(scroll);
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8)).Execute(
            caster,
            [target],
            new(3),
            SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
        var data = Assert.IsType<ScrollData>(scroll.Variant);
        Assert.Equal(3, data.First.Spell.Value);
        Assert.Equal(0, data.Second.Spell.Value);
        Assert.Empty(result.PresentationEvents ?? []);
    }

    [Fact]
    public void FinalScrollSpellRemovesScrollAfterSuccessfulCast()
    {
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        var scroll = CreateScroll(new(3));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(3),
            SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.Empty(caster.Inventory);
    }

    [Fact]
    public void FailedScrollCastDoesNotConsumeScroll()
    {
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            0);
        caster.Progression.SetClassLevel((int)CharacterClass.Thief, 10);
        var scroll = CreateScroll(new(3));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(76)).Execute(
            caster,
            [caster],
            new(3),
            SpellCastSource.FromItem(scroll));

        Assert.False(result.Succeeded);
        Assert.Single(caster.Inventory);
        Assert.Equal(
            3,
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell.Value);
    }

    [Fact]
    public void TargetingOneRejectsAPartyMemberOtherThanCaster()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(5));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(5));

        Assert.False(result.Succeeded);
        Assert.Contains("targets the caster", result.FailureReason);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void CuresTargetAndConsumesOneMemorizedSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        caster.Spells.SetMemorized(1, new(3));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8)).Execute(caster, target, new(3));

        Assert.True(result.Succeeded);
        Assert.Equal(8, result.HealingRolled);
        Assert.Equal(5, result.HealingApplied);
        Assert.Equal(10, target.CurrentHitPoints);
        Assert.Single(caster.Spells.Memorized, spell => spell is not null);
        Assert.Contains(
            "casts Cure Light Wounds",
            Assert.Single(result.PresentationEvents!).Text);
    }

    [Fact]
    public void DeityFourCureLightRollsTwiceItsDie()
    {
        var caster = CreateCharacter(1);
        caster.Identity.Deity = 4;
        caster.Spells.SetMemorized(0, new(3));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(4)).Execute(caster, target, new(3));

        Assert.Equal(8, result.HealingRolled);
    }

    [Fact]
    public void DeityFourCureSeriousAddsAThirdDie()
    {
        var caster = CreateCharacter(1);
        caster.Identity.Deity = 4;
        caster.Spells.SetMemorized(0, new(58));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(58));

        Assert.Equal(7, result.HealingRolled);
        Assert.Equal(7, result.HealingApplied);
    }

    [Fact]
    public void CureCriticalPreservesSourceNoOpDefect()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(71));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, target, new(71));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.HealingRolled);
        Assert.Equal(5, target.CurrentHitPoints);
        Assert.All(caster.Spells.Memorized, slot => Assert.Null(slot));
    }

    [Fact]
    public void HealingBringsUnconsciousOutOfPlayCharacterBack()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        var target = CreateCharacter(2);
        target.Status = CreatureStatus.Unconscious;
        target.InPlay = false;
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(3));

        Assert.Equal(2, result.HealingApplied);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
    }

    [Fact]
    public void PendingSpellIsNotCastable()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3), pending: true);

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(3));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void RandomDispelMagicMiscastsHalfTheTimeWithoutConsumingOrRemovingInvisibility()
    {
        // magic.pas:929-936 rolls 1d2 after the target checks and preserves the
        // spell and all effects when the roll is one.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        caster.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(3));

        Assert.False(result.Succeeded);
        Assert.Contains("miscasts", result.FailureReason);
        Assert.Contains("miscasts", Assert.Single(result.PresentationEvents!).Text);
        Assert.NotNull(caster.Spells.Memorized[0]);
        Assert.True(caster.HasEffect(KnownEffectIds.Invisibility));
    }

    [Fact]
    public void RandomDispelMagicAllowsOtherHalfOfRolls()
    {
        // magic.pas:929-936: FxEngine.RollDice(1, 2) only fails on one.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        caster.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(3));

        Assert.True(result.Succeeded);
        Assert.Equal(7, target.CurrentHitPoints);
        Assert.All(caster.Spells.Memorized, slot => Assert.Null(slot));
    }

    [Fact]
    public void SuccessfulCastRemovesEveryInvisibilityCopyBeforeDispatch()
    {
        // magic.pas:962-970 removes all effect 25 nodes, consumes one
        // memorized spell, then calls spellDispatch.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(3));

        Assert.True(result.Succeeded);
        Assert.False(caster.HasEffect(KnownEffectIds.Invisibility));
        Assert.All(caster.Spells.Memorized, slot => Assert.Null(slot));
        Assert.Equal(7, target.CurrentHitPoints);
    }

    [Fact]
    public void CombatOnlySpellIsRejectedOutsideCombatWithoutConsumingIt()
    {
        // magic.pas:918-930 offers only Lose it / Use it for targeting mode
        // zero outside combat. The portable command exposes no discard UI, so
        // it fails closed until the caller supplies that interaction.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(4));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(4));

        Assert.False(result.Succeeded);
        Assert.Contains("outside combat", result.FailureReason);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void UnsupportedSpellIsNotConsumed()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(22));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(22));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
        Assert.Contains("not implemented", result.FailureReason);
    }

    [Fact]
    public void AnimatedCasterCannotCast()
    {
        var caster = CreateCharacter(1);
        caster.Status = CreatureStatus.Animated;
        caster.Spells.SetMemorized(0, new(3));

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(3));

        Assert.False(result.Succeeded);
        Assert.Contains("no condition", result.FailureReason);
    }

    [Fact]
    public void CureBlindnessRemovesFirstBlindEffectAndConsumesSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(37));
        var target = CreateCharacter(2);
        target.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        target.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(37));

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.EffectsRemoved);
        Assert.Single(target.Effects);
        Assert.All(caster.Spells.Memorized, slot => Assert.Null(slot));
    }

    [Fact]
    public void CureDiseaseRemovesDiseaseDamageAndHelplessEffects()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(39));
        var target = CreateCharacter(2);
        // magic.pas:1575-1586 suppresses removal handlers and recalculates Strength.
        target.Abilities[Ability.Strength] = new(16, 3);
        target.AddEffect(new(KnownEffectIds.Diseased, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(39));

        Assert.True(result.Succeeded);
        Assert.Equal(4, result.EffectsRemoved);
        Assert.Empty(target.Effects);
        Assert.Equal(16, target.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void CureDiseaseDoesNotRemoveOtherDiseaseEffectsWithoutStrengthEffect()
    {
        // magic.pas:1578-1585 guards 44/31 removal and Strength recalculation on effect 43.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(39));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(16, 3);
        target.AddEffect(new(KnownEffectIds.Diseased, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));

        var result = new CampCastCommand(new FixedRandom(1)).Execute(caster, target, new(39));

        Assert.Equal(1, result.EffectsRemoved);
        Assert.Equal(3, target.Abilities[Ability.Strength].Current);
        Assert.True(target.HasEffect(KnownEffectIds.DiseaseHitPoints));
        Assert.True(target.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void CureDiseaseFailsExplicitlyDuringStrengthRecalculationForUnsupportedEquipment()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(39));
        var target = CreateCharacter(2);
        target.AddEffect(new(KnownEffectIds.Diseased, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        target.AddItem(new(new(1), "Synthetic", new(1), new UnsupportedVariant()) { Equipped = true });

        Assert.Throws<ArgumentException>(
            () => new CampCastCommand(new FixedRandom(1))
                .Execute(caster, target, new(39)));

        Assert.Empty(target.Effects);
        Assert.Null(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void SlowPoisonRevivesPoisonedTargetAndStartsTimers()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(26));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;
        target.Status = CreatureStatus.Dead;
        target.InPlay = false;
        target.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(26));

        Assert.True(result.Succeeded);
        Assert.True(result.TargetRestored);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
        Assert.Contains(target.Effects, effect =>
            effect.Id == KnownEffectIds.SlowPoison && effect.Duration == 3_780);
        Assert.Contains(target.Effects, effect =>
            effect.Id == KnownEffectIds.PoisonDamage && effect.Duration == 10);
    }

    [Fact]
    public void NeutralizePoisonClearsAllPoisonEffectsAndRestoresTarget()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(67));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;
        target.Status = CreatureStatus.Dead;
        target.InPlay = false;
        target.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        target.AddEffect(new(KnownEffectIds.SlowPoison, 30, 1, 1));
        target.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(67));

        Assert.True(result.Succeeded);
        Assert.True(result.TargetRestored);
        Assert.Equal(3, result.EffectsRemoved);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
        Assert.Empty(target.Effects);
    }

    [Fact]
    public void UnaffectedStatusCastStillConsumesSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.EffectsRemoved);
        Assert.All(caster.Spells.Memorized, slot => Assert.Null(slot));
    }

    [Fact]
    public void RemoveCurseUnequipsFirstCursedItemWhenNoCurseEffectExists()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);
        var first = CreateCursedItem(1);
        var second = CreateCursedItem(2);
        target.AddItem(first);
        target.AddItem(second);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.EffectsRemoved);
        Assert.Equal(1, result.ItemsUnequipped);
        Assert.False(first.Equipped);
        Assert.True(second.Equipped);
    }

    [Fact]
    public void RemoveCurseCallsSpecialItemCallbackAndRecalculatesAbilities()
    {
        // magic.pas:1722-1727: a cursed special item is unequipped, its
        // special-effect handler is called with removed=true, then all six
        // abilities are recalculated.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(10, 22);
        target.Abilities[Ability.Constitution] = new(16, 17);
        var item = new Item(
            new(1),
            "Cursed strength item",
            new(1),
            new StandardItemData(0, new(4), 0x85))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.ItemsUnequipped);
        Assert.False(item.Equipped);
        Assert.Equal(10, target.Abilities[Ability.Strength].Current);
        Assert.Equal(16, target.Abilities[Ability.Constitution].Current);
    }

    [Fact]
    public void RemoveCurseSpecialItemEffectCanRemoveGrantedEffect()
    {
        // magic.pas:1722-1727 dispatches kind 0/2 against the item effect.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);
        var item = new Item(
            new(1),
            "Cursed detect item",
            new(1),
            new StandardItemData(0, KnownEffectIds.DetectInvisibility, 0x82))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);
        target.AddEffect(new(KnownEffectIds.DetectInvisibility, 0, 255, 1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.True(result.Succeeded);
        Assert.False(item.Equipped);
        Assert.False(target.HasEffect(KnownEffectIds.DetectInvisibility));
    }

    [Fact]
    public void RemoveCurseRunsImplementedItemRemovalCallback()
    {
        // magic.pas:1722-1727 removes through the override item callback, then
        // the granted effect's normal handler runs before all abilities recalc.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(10, 20);
        target.Progression.BaseExceptionalStrength = 0;
        var item = new Item(
            new(1),
            "Cursed strength effect",
            new(1),
            new StandardItemData(
                0,
                KnownEffectIds.StrengthBonusTwelve,
                0x82))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);
        target.AddEffect(new(
            KnownEffectIds.StrengthBonusTwelve,
            0,
            119,
            1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.True(result.Succeeded);
        Assert.False(item.Equipped);
        Assert.False(target.HasEffect(
            KnownEffectIds.StrengthBonusTwelve));
        Assert.Equal(10, target.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void RemoveCursePrefersActiveCurseEffectOverCursedItem()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(43));
        var target = CreateCharacter(2);
        var cursedItem = CreateCursedItem(1);
        target.AddItem(cursedItem);
        target.AddEffect(new(KnownEffectIds.Cursed, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(43));

        Assert.Equal(1, result.EffectsRemoved);
        Assert.Equal(0, result.ItemsUnequipped);
        Assert.True(cursedItem.Equipped);
    }

    private static Character CreateCharacter(int id)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        return character;
    }

    private static Item CreateCursedItem(int id) =>
        new(
            new(id),
            $"Cursed item {id}",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Cursed = true,
            Equipped = true,
        };

    private static Item CreateScroll(SpellId first, SpellId? second = null) =>
        new(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(first, false),
                new(second ?? new(0), false),
                new(new(0), false)));

    private sealed record UnsupportedVariant : ItemVariant;

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
