using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsBankReturnTests
{
    // effhndlr.pas:1481-1494 appends each node to GDVars.bankHead; postcbt.pas:626-636 walks it in that order and sets curChar to
    // each owner (line 629), leaving it on the last.
    [Fact]
    public void BankedWeaponsGoBackInDisarmOrderAndLeaveTheLastOwner()
    {
        var first = Creature(1, CombatSide.Player, 1);
        var second = Creature(2, CombatSide.Player, 2);
        var result = End(
            [first, second],
            fight =>
            {
                fight.DisarmedWeapons.Add((first.Character.Identity.Id, Weapon(10)));
                fight.DisarmedWeapons.Add((second.Character.Identity.Id, Weapon(11)));
                fight.DisarmedWeapons.Add((first.Character.Identity.Id, Weapon(12)));
            });

        Assert.Equal(
            [first.Character.Identity.Id, second.Character.Identity.Id, first.Character.Identity.Id],
            result.BankReturns.Select(bankReturn => bankReturn.OwnerId));
        Assert.Equal(first.Character.Identity.Id, result.LastBankOwner);
        Assert.Equal(2, first.Character.Inventory.Count);
        Assert.Single(second.Character.Inventory);
    }

    // postcbt.pas:632-636: Shop.GiveItemCopyToCreature refuses an owner holding 16 items (shop.pas:105-107), and the bank node is
    // freed regardless, so the weapon is gone. The failed owner is still left as curChar (line 629).
    [Fact]
    public void AWeaponTheOwnerCannotCarryIsLost()
    {
        var owner = Creature(1, CombatSide.Player, 1);
        for (var index = 0; index < 16; index++)
        {
            owner.Character.AddItem(Weapon(index));
        }

        var weapon = Weapon(40);
        var result = End([owner], fight => fight.DisarmedWeapons.Add((owner.Character.Identity.Id, weapon)));

        var bankReturn = Assert.Single(result.BankReturns);
        Assert.True(bankReturn.Failed);
        Assert.Same(weapon, bankReturn.Item);
        Assert.Equal(16, owner.Character.Inventory.Count);
        Assert.Equal(owner.Character.Identity.Id, result.LastBankOwner);
    }

    [Fact]
    public void AnEmptyBankLeavesNoOwner()
    {
        var result = End([Creature(1, CombatSide.Player, 1)], _ => { });

        Assert.Empty(result.BankReturns);
        Assert.Null(result.LastBankOwner);
    }

    // A fight with one side only, which is over as soon as it is played.
    private static CombatEndResult End(CombatantState[] party, Action<ChampionsFight> bank)
    {
        var fight = new ChampionsFight(
            party, new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Ones(), new AttackSounds(1, 2, 3));
        using var session = new ChampionsFightSession(fight, new ChampionsAiSettings { MoraleBase = 100 });
        fight.State.RoundLimit = 1;
        var steps = 0;
        while (session.Step() && steps++ < 100)
        {
        }

        bank(fight);
        return session.Result.Outcome;
    }

    private static Item Weapon(int id) => new(new(id), $"Bank item {id}", new(3), new StandardItemData(0, 0, 0));

    private static CombatantState Creature(int id, CombatSide side, int x)
    {
        var character = new Character(new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
        };
        return new CombatantState(character, side, new(x, 1), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
