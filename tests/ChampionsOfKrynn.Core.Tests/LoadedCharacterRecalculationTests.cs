using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LoadedCharacterRecalculationTests
{
    [Fact]
    public void RecalcStatsRunsBeforeClassStatsUnreadiesUnusableItems()
    {
        // saveload.pas:511-512: RecalcStats, then RecalcClassStats.
        // charhlp.pas:688-692 fills equipped[0] from the readied weapon;
        // classcal.pas:211-215 then unreadies an uncursed item in a slot
        // whose class mask the character lacks, and nothing recalculates
        // afterwards, so equipped[0] still holds it.
        var weapon = new Item(
            new(1),
            "Unusable sword",
            new(3),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Tika",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Progression.SetClassLevel(2, 1);
        character.AddItem(weapon);
        var catalog = new BaseItemCatalog(
        [
            new(
                new(3),
                new(
                    Slot: 0,
                    Hands: 1,
                    LargeDamageRolls: 1,
                    LargeDamageDice: 8,
                    LargeDamageModifier: 0,
                    RateOfFire: 0,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 1,
                    SmallDamageDice: 8,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0,
                    Properties: 0)),
        ]);

        new LoadedCharacterRecalculation(catalog).Recalculate(character);

        Assert.False(weapon.Equipped);
        Assert.Same(weapon, character.Runtime.Equipped[0]);
    }
}
