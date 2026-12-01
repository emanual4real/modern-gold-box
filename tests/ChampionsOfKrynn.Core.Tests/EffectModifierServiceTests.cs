using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EffectModifierServiceTests
{
    [Fact]
    public void StacksAttackModifiersInEffectOrderIndependently()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(1), 0, 1, 0));
        character.AddEffect(new(new(118), 0, 1, 0));

        var modifier = new EffectModifierService().GetModifier(
            character,
            EffectModifierKind.AttackRoll);

        Assert.Equal(-1, modifier);
    }

    [Fact]
    public void BlindnessAppliesToBothArmorClassesAndSave()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            -4,
            service.GetModifier(character, EffectModifierKind.FrontArmorClass));
        Assert.Equal(
            -4,
            service.GetModifier(character, EffectModifierKind.RearArmorClass));
        Assert.Equal(
            -4,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 1));
    }

    [Fact]
    public void ConstitutionSaveBonusOnlyAppliesToAllowedTypes()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(15, 15);
        character.AddEffect(new(new(94), 0, 1, 0));
        var service = new EffectModifierService();

        Assert.Equal(
            4,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 0));
        Assert.Equal(
            0,
            service.GetModifier(character, EffectModifierKind.SavingThrow, 1));
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Effects", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
