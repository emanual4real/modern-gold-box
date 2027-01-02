using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class StrengthRecalculationServiceTests
{
    [Fact]
    public void DecodesWholeEffectStrengthByteDomain()
    {
        // fxengine.pas:735-747,916-924: mask bit 7 and decode before StrClamp.
        for (var encoded = 0; encoded <= byte.MaxValue; encoded++)
        {
            var character = CreateCharacter(0);
            character.AddEffect(new(new(EffectKind.FrostGiantStrength), 0, (byte)encoded, 0));
            new StrengthRecalculationService().Recalculate(character);
            var value = encoded & 0x7F;
            var expectedStrength = value <= 101 ? 18 : value - 100;
            var expectedExceptional = value <= 101 ? unchecked((byte)(value - 1)) : 0;
            Assert.Equal(expectedStrength, character.Abilities[Ability.Strength].Current);
            Assert.Equal(expectedExceptional, character.Progression.ExceptionalStrength);
        }
    }

    [Fact]
    public void GiantStrengthItemRecalculatesOnReadyAndUnready()
    {
        // viewchar.pas:604-606,621-628,658-665; fxengine.pas:825-846,927-932.
        for (var itemEffect = 0; itemEffect <= byte.MaxValue; itemEffect++)
        {
            var character = CreateCharacter(10);
            var item = AddItem(character, 3, 0x85, (byte)itemEffect, equipped: false);
            var command = CreateCommand();

            Assert.True(command.Toggle(character, item).Succeeded);
            Assert.Equal(itemEffect switch { 0 => 18, <= 6 => 18 + itemEffect, _ => 10 },
                character.Abilities[Ability.Strength].Current);
            Assert.Equal(itemEffect == 0 ? 100 : 0, character.Progression.ExceptionalStrength);
            Assert.True(command.Toggle(character, item).Succeeded);
            Assert.Equal(10, character.Abilities[Ability.Strength].Current);
            Assert.Equal(0, character.Progression.ExceptionalStrength);
        }
    }

    [Fact]
    public void GauntletsRecalculateAndRestoreBaseExceptionalStrength()
    {
        // fxengine.pas:815-816,830-832 and 927-932.
        var character = CreateCharacter(18, baseExceptional: 35);
        var item = AddItem(character, 3, 0x83, 0, equipped: false);
        var command = CreateCommand();

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(100, character.Progression.ExceptionalStrength);
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(35, character.Progression.ExceptionalStrength);
    }

    [Fact]
    public void EquippedItemScanPreservesSourceOrderAndOverride()
    {
        // fxengine.pas:782-790,823-849,927-932 retains candidate exceptional strength.
        var character = CreateCharacter(10);
        AddItem(character, 3, 0x83, 0);
        AddItem(character, 4, 0x85, 1);
        new StrengthRecalculationService().Recalculate(character);
        Assert.Equal(19, character.Abilities[Ability.Strength].Current);
        Assert.Equal(100, character.Progression.ExceptionalStrength);

        AddItem(character, 5, 0x8D, 0);
        new StrengthRecalculationService().Recalculate(character);
        Assert.Equal(3, character.Abilities[Ability.Strength].Current);
        Assert.Equal(0, character.Progression.ExceptionalStrength);
    }

    [Theory]
    [InlineData(17, 0, 18)]
    [InlineData(18, 0, 18)]
    [InlineData(17, 1, 17)]
    public void StrengthItemKindEightUsesBaseAndEffectSelector(byte baseStrength, byte selector, byte expected)
    {
        // fxengine.pas:839-844 raises base Strength only below 18 and for selector 0.
        var character = CreateCharacter(baseStrength);
        AddItem(character, 3, 0x88, selector);

        new StrengthRecalculationService().Recalculate(character);

        Assert.Equal(expected, character.Abilities[Ability.Strength].Current);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 100)]
    public void StrengthSpellUsesWarriorExceptionalStrengthBranch(bool warrior, byte expectedExceptional)
    {
        // fxengine.pas:891-914: a warrior (fighter, knight or ranger) level selects the exceptional branch.
        var character = CreateCharacter(16);
        character.Progression.ExceptionalStrength = 3;
        if (warrior) character.Progression.SetClassLevel(2, 1);
        character.AddEffect(new(new(EffectKind.Strength), 0, 1, 0));

        new StrengthRecalculationService().Recalculate(character);

        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(expectedExceptional, character.Progression.ExceptionalStrength);
    }

    [Fact]
    public void EffectLookupUsesFirstMatchAndSourceEffectOrder()
    {
        // fxengine.pas:891-924 calls HasEffect in the order 38, 113, 12.
        var character = CreateCharacter(19);
        character.AddEffect(new(new(EffectKind.Enlarge), 0, 120, 0));
        character.AddEffect(new(new(EffectKind.FrostGiantStrength), 0, 101, 0));
        character.AddEffect(new(new(EffectKind.FrostGiantStrength), 0, 127, 0));

        new StrengthRecalculationService().Recalculate(character);

        Assert.Equal(20, character.Abilities[Ability.Strength].Current);
        Assert.Equal(0, character.Progression.ExceptionalStrength);
    }

    [Fact]
    public void ScrollVariantOverlaysStrengthEffectBytes()
    {
        // types.pas:34-39 overlays spells[2]/spells[3] with effect/special.
        var character = CreateCharacter(10);
        var item = new Item(new(40), "Synthetic", new(40), new ScrollData(
            new(new(0), false), new(new(SpellKind.BlessCleric), false), new(new(SpellKind.DetectMagicCleric), true)));
        character.AddItem(item);
        var command = new EquipmentCommand(new([new(new(40), Definition(0))]));

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Equal(19, character.Abilities[Ability.Strength].Current);
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Equal(10, character.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void SourceClampCanReduceStrengthToExceptionalEighteen()
    {
        // fxengine.pas:783-790 compares exceptional strength without checking the current base.
        var character = CreateCharacter(19);
        character.AddEffect(new(new(EffectKind.Enlarge), 0, 101, 0));

        new StrengthRecalculationService().Recalculate(character);

        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(100, character.Progression.ExceptionalStrength);
    }

    [Fact]
    public void StrengthEquipmentFeedsWeaponRecalculation()
    {
        // fxengine.pas:830-832; charhlp.pas:334-361,723-733.
        var character = CreateCharacter(10);
        character.Abilities[Ability.Dexterity] = new(10, 10);
        character.Progression.BaseThac0 = 40;
        character.Progression.MovementBase = 12;
        character.Progression.UsesStrength = true;
        var gauntlets = AddItem(character, 3, 0x83, 0, equipped: false);
        AddItem(character, 4, 0, 0);
        var catalog = new BaseItemCatalog([
            new(new(3), new(9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x08, 0)),
            new(new(4), new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 0, 0x08, 0x04)),
        ]);
        var command = new EquipmentCommand(catalog);
        var recalculation = new EquipmentRecalculationService(catalog);

        Assert.True(command.Toggle(character, gauntlets).Succeeded);
        recalculation.Recalculate(character);
        Assert.Equal<byte?>(43, character.Runtime.AdjustedThac0);
        Assert.Equal(6, character.Runtime.CurrentModifiers[0]);
        Assert.True(command.Toggle(character, gauntlets).Succeeded);
        recalculation.Recalculate(character);
        Assert.Equal<byte?>(40, character.Runtime.AdjustedThac0);
        Assert.Equal(0, character.Runtime.CurrentModifiers[0]);
    }

    [Fact]
    public void ItemToggleRestoresReadinessIfStrengthRecalculationFails()
    {
        var character = CreateCharacter(10);
        var candidate = AddItem(character, 3, 0x83, 0, equipped: false);
        var unsupported = new Item(new(4), "Unknown", new(4), new UnsupportedVariant()) { Equipped = true };
        character.AddItem(unsupported);
        var command = new EquipmentCommand(new([
            new(new(3), Definition(0)), new(new(4), Definition(2)),
        ]));
        character.Runtime.HandsEquipped = 1;

        Assert.Throws<ArgumentException>(() => command.Toggle(character, candidate));
        Assert.False(candidate.Equipped);
        Assert.Equal(10, character.Abilities[Ability.Strength].Current);
        Assert.Equal(1, character.Runtime.HandsEquipped);
    }

    private static Character CreateCharacter(byte strength, byte baseExceptional = 0)
    {
        var character = new Character(
            new(new(1), "Synthetic", Race.Human, CharacterClass.Fighter, 0, 0), new(), new());
        character.Abilities[Ability.Strength] = new(strength, strength);
        character.Progression.BaseExceptionalStrength = baseExceptional;
        character.Progression.ExceptionalStrength = baseExceptional;
        character.Runtime.ClassMask = 0x08;
        return character;
    }

    private static Item AddItem(Character character, byte type, byte special, byte effect, bool equipped = true)
    {
        var item = new Item(new(type), "Synthetic", new(type), new StandardItemData(0, effect, special))
        {
            Equipped = equipped,
        };
        character.AddItem(item);
        return item;
    }

    private static EquipmentCommand CreateCommand() =>
        new(new([new(new(3), Definition(0))]));

    private static BaseItemDefinition Definition(byte slot) =>
        new(slot, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x08, 0);

    private sealed record UnsupportedVariant : ItemVariant;
}
