using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from charhlp.pas (DKK): TranslatedStrength 868-885, WeightAllowance 922-940, ArmorMoveAdjust 380-395,
// EncumbranceAdjust 440-459 and RecalcMovement 786-809.
public sealed class CharacterMovementTests
{
    private const byte Armor = 1;
    private const byte Dagger = 2;

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Armor] = new(2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Dagger] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 4, 0, 0, 0xFF, 0, 0);
        return new BaseItemTable(items);
    }

    private static DeathKnightsCharacter Hero(
        byte movement = 12,
        byte strength = 10,
        byte exceptional = 0,
        ushort encumbrance = 0,
        sbyte side = 0,
        Item[]? items = null,
        params EffectKind[] effects)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[0] = new(strength, strength);
        return character.With(_w => {
            _w.Abilities = abilities;
            _w.ExceptionalStrength = exceptional;
            _w.Encumbrance = encumbrance;
            _w.Items = items ?? [];
            _w.Effects = [.. effects.Select(kind => new Effect((byte)kind, 5, 0, 0))];
            _w.Combat = character.Combat.With(_w => { _w.BaseMovement = movement; _w.CurrentMovement = 0; _w.Side = side; });
         });
    }

    private static Item Worn(byte type, ushort weight = 0, sbyte plus = 0, bool equipped = true) =>
        new("Item", type, [0, 0, 0], plus, 0, equipped, 0, false, weight, 0, 0, 0, 0, 0, null);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(17, 0, 17)]
    [InlineData(18, 0, 18)]
    [InlineData(18, 1, 19)]
    [InlineData(18, 50, 19)]
    [InlineData(18, 51, 20)]
    [InlineData(18, 75, 20)]
    [InlineData(18, 76, 21)]
    [InlineData(18, 90, 21)]
    [InlineData(18, 91, 22)]
    [InlineData(18, 99, 22)]
    [InlineData(18, 100, 23)]
    [InlineData(19, 0, 24)]
    [InlineData(25, 0, 30)]
    [InlineData(26, 0, 0)]    // undefined in the source
    [InlineData(18, 101, 0)]  // undefined in the source
    public void StrengthIsTranslatedToOneScale(int strength, int exceptional, int expected)
    {
        Assert.Equal(expected, CharacterMovement.TranslatedStrength(Hero(strength: (byte)strength, exceptional: (byte)exceptional)));
    }

    [Fact]
    public void TheAllowanceUsesTheTranslatedStrength()
    {
        Assert.Equal(500, CharacterMovement.WeightAllowance(Hero(strength: 17)));
        Assert.Equal(1250, CharacterMovement.WeightAllowance(Hero(strength: 18, exceptional: 51)));   // 20
    }

    // Line 787 and 800-803: with nothing worn the movement is the base, and the rate doubles it.
    [Fact]
    public void ACharacterWithNoLoadMovesAtItsBase()
    {
        var hero = Hero(movement: 12);
        var rate = CharacterMovement.Recalculate(hero, Table(), 0);

        Assert.Equal(24, rate);
        Assert.Equal(12, hero.Combat.CurrentMovement);
    }

    // Lines 788-792: readied body armor sets the movement by its weight, which only items in slot 2 do.
    [Theory]
    [InlineData(100, 0, 12)]
    [InlineData(200, 0, 9)]
    [InlineData(500, 0, 6)]
    [InlineData(500, 1, 9)]
    public void BodyArmorSlowsByItsWeight(int weight, int plus, int expected)
    {
        var hero = Hero(items: [Worn(Armor, (ushort)weight, (sbyte)plus)]);
        var rate = CharacterMovement.Recalculate(hero, Table(), 0);

        Assert.Equal(expected, hero.Combat.CurrentMovement);
    }

    [Fact]
    public void OnlyReadiedBodyArmorCounts()
    {
        Assert.Equal(12, Moved(Hero(items: [Worn(Armor, 500, equipped: false)])).Combat.CurrentMovement);
        Assert.Equal(12, Moved(Hero(items: [Worn(Dagger, 500)])).Combat.CurrentMovement);
    }

    // Line 793: the load past the allowance slows it. Strength 10 has no allowance.
    [Fact]
    public void AHeavyLoadSlowsTheCharacter()
    {
        var hero = Hero(encumbrance: 700);
        var rate = CharacterMovement.Recalculate(hero, Table(), 0);

        Assert.Equal(9, hero.Combat.CurrentMovement);
    }

    // Lines 794-799: haste doubles, slowness halves and magic boots double, in that order.
    [Theory]
    [InlineData(new[] { EffectKind.Hasted }, 24)]
    [InlineData(new[] { EffectKind.Slowed }, 6)]
    [InlineData(new[] { EffectKind.MagicBoots }, 24)]
    [InlineData(new[] { EffectKind.Hasted, EffectKind.Slowed }, 12)]
    [InlineData(new[] { EffectKind.Hasted, EffectKind.MagicBoots }, 48)]
    public void HasteSlownessAndBootsChangeTheMovement(EffectKind[] effects, int expected)
    {
        var hero = Hero(movement: 12, effects: effects);
        var rate = CharacterMovement.Recalculate(hero, Table(), 0);

        Assert.Equal(expected, hero.Combat.CurrentMovement);
        Assert.Equal(expected * 2, rate);
    }

    // Lines 801-807: the party's modifier is added for the party's side only, before the rate doubles.
    [Theory]
    [InlineData(0, 3, 30)]    // (12 + 3) * 2
    [InlineData(1, 3, 24)]
    public void ThePartysModifierAppliesToThePartyOnly(int side, int modifier, int expected)
    {
        var hero = Hero(side: (sbyte)side);
        var rate = CharacterMovement.Recalculate(hero, Table(), (byte)modifier);

        Assert.Equal(expected, rate);
        Assert.Equal(12, hero.Combat.CurrentMovement);
    }

    // CH-2 (user, 2026-12-24): the source's Byte arithmetic wraps (200 doubles to 144); the port stops at 255.
    [Fact]
    public void TheArithmeticStopsAtTheLargestByte()
    {
        var hero = Hero(movement: 200, effects: EffectKind.Hasted);
        var rate = CharacterMovement.Recalculate(hero, Table(), 0);

        Assert.Equal(255, hero.Combat.CurrentMovement);
        Assert.Equal(255, rate);
    }

    private static DeathKnightsCharacter Moved(DeathKnightsCharacter character)
    {
        CharacterMovement.Recalculate(character, Table(), 0);
        return character;
    }
}
