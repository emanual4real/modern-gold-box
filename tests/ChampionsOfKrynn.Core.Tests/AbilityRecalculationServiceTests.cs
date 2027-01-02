using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class AbilityRecalculationServiceTests
{
    [Theory]
    [InlineData(12, 0x86, 12)]
    [InlineData(12, 0x88, 13)]
    [InlineData(18, 0x88, 18)]
    public void IntelligenceKindEightAndTwelveDomains(
        byte baseValue,
        byte special,
        byte expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, special, (byte)Ability.Intelligence);

        new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);

        Assert.Equal(expected, character.Abilities[Ability.Intelligence].Current);
    }

    [Theory]
    [InlineData(0x8C, 7)]
    [InlineData(0x8D, 3)]
    public void IntelligenceOverridesSpecialKinds(byte special, byte expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(18, 18);
        AddEquippedItem(character, 1, special, 0);

        new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);

        Assert.Equal(expected, character.Abilities[Ability.Intelligence].Current);
    }

    [Theory]
    [InlineData(12, 0x88, 13)]
    [InlineData(18, 0x88, 18)]
    [InlineData(12, 0, 12)]
    public void WisdomKindEightUsesWisdomSelector(
        byte baseValue,
        byte special,
        byte expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, special, (byte)Ability.Wisdom);

        new AbilityRecalculationService().Recalculate(character, Ability.Wisdom);

        Assert.Equal(expected, character.Abilities[Ability.Wisdom].Current);
    }

    [Theory]
    [InlineData(6, 0x82, 10)]
    [InlineData(13, 0x82, 15)]
    [InlineData(14, 0x82, 15)]
    [InlineData(14, 0x88, 15)]
    [InlineData(14, 0x8A, 12)]
    public void DexterityItemKindsUseSourceTables(
        byte baseValue,
        byte special,
        byte expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Dexterity] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, special, (byte)Ability.Dexterity);

        new AbilityRecalculationService().Recalculate(character, Ability.Dexterity);

        Assert.Equal(expected, character.Abilities[Ability.Dexterity].Current);
    }

    [Theory]
    [InlineData(12, 0x86, 11)]
    [InlineData(12, 0x88, 13)]
    [InlineData(18, 0x88, 18)]
    public void CharismaKindEightAndSix(
        byte baseValue,
        byte special,
        byte expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Charisma] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, special, (byte)Ability.Charisma);

        new AbilityRecalculationService().Recalculate(character, Ability.Charisma);

        Assert.Equal(expected, character.Abilities[Ability.Charisma].Current);
    }

    [Fact]
    public void FriendsEffectStrengthAddsToCharisma()
    {
        // fxengine.pas:914-916 adds effect 14's strength after item modifiers.
        var character = CreateCharacter();
        character.Abilities[Ability.Charisma] = new(12, 12);
        character.AddEffect(new(new(EffectKind.Friends), 0, 3, 0));

        new AbilityRecalculationService().Recalculate(character, Ability.Charisma);

        Assert.Equal(15, character.Abilities[Ability.Charisma].Current);
    }

    [Theory]
    [InlineData(18, 20)]
    [InlineData(19, 20)]
    [InlineData(20, 20)]
    [InlineData(21, 20)]
    [InlineData(22, 20)]
    [InlineData(23, 20)]
    [InlineData(24, 20)]
    [InlineData(25, 20)]
    [InlineData(26, 20)]
    [InlineData(17, 20)]
    [InlineData(14, 20)]
    public void ConstitutionRebuildsMaximumHpAndPermanentEffect(byte constitution, byte oldMaximum)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(constitution, constitution);
        character.Progression.SetClassLevel(2, 2);
        character.Progression.RolledHitPoints = 20;
        character.MaximumHitPoints = oldMaximum;
        character.CurrentHitPoints = oldMaximum;

        new AbilityRecalculationService().Recalculate(character, Ability.Constitution);

        Assert.Equal(constitution, character.Abilities[Ability.Constitution].Current);
        Assert.Equal(constitution >= 20,
            character.Effects.Any(effect => effect.Id == new EffectId(EffectKind.ConstitutionRegeneration)));
    }

    [Fact]
    public void ConstitutionItemKindSixRaisesCurrentAndKeepsBase()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(16, 16);
        character.Progression.SetClassLevel(2, 1);
        character.Progression.RolledHitPoints = 10;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        AddEquippedItem(character, 1, 0x86, 0);

        new AbilityRecalculationService().Recalculate(character, Ability.Constitution);

        Assert.Equal(17, character.Abilities[Ability.Constitution].Current);
        Assert.Equal(16, character.Abilities[Ability.Constitution].Base);
    }

    // fxengine.pas:851-865 and 881: special 8 tests the base score, not the score the items have built so far.
    [Theory]
    [InlineData(Ability.Intelligence, 17, 0x88, 19)]
    [InlineData(Ability.Wisdom, 17, 0x88, 19)]
    [InlineData(Ability.Charisma, 17, 0x88, 19)]
    [InlineData(Ability.Constitution, 17, 0x88, 19)]
    public void TwoKindEightItemsBothRaiseAScoreWithBaseBelowEighteen(
        Ability ability, byte baseValue, byte special, byte expected)
    {
        var character = CreateCharacterWithClass();
        character.Abilities[ability] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, special, (byte)ability);
        AddEquippedItem(character, 2, special, (byte)ability);

        new AbilityRecalculationService().Recalculate(character, ability);

        Assert.Equal(expected, character.Abilities[ability].Current);
    }

    [Theory]
    // Special 6 lowers Charisma (fxengine.pas:880): a base of 18 still takes nothing from special 8.
    [InlineData(Ability.Charisma, 18, 17)]
    // Special 6 raises Constitution (fxengine.pas:850): a base of 17 still takes special 8.
    [InlineData(Ability.Constitution, 17, 19)]
    public void KindEightAfterKindSixReadsTheBaseScore(Ability ability, byte baseValue, byte expected)
    {
        var character = CreateCharacterWithClass();
        character.Abilities[ability] = new(baseValue, baseValue);
        AddEquippedItem(character, 1, 0x86, 0);
        AddEquippedItem(character, 2, 0x88, (byte)ability);

        new AbilityRecalculationService().Recalculate(character, ability);

        Assert.Equal(expected, character.Abilities[ability].Current);
    }

    private static Character CreateCharacterWithClass()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(2, 1);
        character.Progression.RolledHitPoints = 10;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        return character;
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Synthetic",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] = new(10, 10);
        }

        return character;
    }

    private static void AddEquippedItem(
        Character character,
        byte id,
        byte special,
        byte effect)
    {
        character.AddItem(
            new(
                new(id),
                "Synthetic",
                new(id),
                new StandardItemData(
                    0,
                    effect,
                    special))
            {
                Equipped = true,
            });
    }
}
