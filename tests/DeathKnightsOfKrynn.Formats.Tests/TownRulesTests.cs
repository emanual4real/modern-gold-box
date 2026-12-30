using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from shop.pas (DKK) ShopBuyItemSelection 42, GiveItemCopyToCreature 20, ShopBuyMenu 108, ShopMainMenu 150;
// temple.pas CureBlindness 26 to Restoration 181 and TempleMainMenu 300; vault.pas PoolVault 11.
public sealed class TownRulesTests
{
    private static Item Thing(ushort value, byte quantity = 0, ushort weight = 1) =>
        new("Dagger", 1, [0, 0, 1], 0, 0, false, 0, false, weight, quantity, value, 0, 0, 0, null);

    [Theory]
    [InlineData(1, 160, 10)]
    [InlineData(2, 160, 20)]
    [InlineData(4, 160, 40)]
    [InlineData(8, 160, 80)]
    [InlineData(0x10, 160, 160)]
    [InlineData(0x20, 160, 320)]
    [InlineData(0x40, 160, 640)]
    [InlineData(0x80, 160, 1280)]
    [InlineData(0, 160, 160)]
    [InlineData(1, 5, 1)]
    public void PricesFollowThePriceLevel(byte level, ushort value, ushort expected) => Assert.Equal(expected, ShopRules.Price(value, 0, level));

    [Fact]
    public void StacksCostTheirQuantityAndNothingIsFree()
    {
        Assert.Equal(30, ShopRules.Price(10, 3, 0x10));
        Assert.Equal(1, ShopRules.Price(0, 0, 0x10));
        Assert.Equal(1, ShopRules.Price(1, 3, 1)); // 1 div 16 = 0, times 3 = 0, then the floor of 1
    }

    private static DeathKnightsCharacter Buyer(ushort steel)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        return c.With(_w => { _w.Items = []; _w.Money = new Money(steel, 0, 0); _w.Encumbrance = 0; _w.ItemCount = 0; });
    }

    [Fact]
    public void BuyingPaysFromTheBuyersSteel()
    {
        var c = Buyer(100);
        var pool = new MoneyPool();
        Assert.Equal(BuyResult.Bought, ShopRules.Buy(c, pool, Thing(30), 0x10, ResistanceEffectTests.Table(), 0));
        Assert.Equal(70, c.Money.Steel);
        Assert.Single(c.Items);
    }

    [Fact]
    public void BuyingTakesTheRestFromThePool()
    {
        var c = Buyer(10);
        var pool = new MoneyPool();
        pool.Coins[0] = 50;
        Assert.Equal(BuyResult.BoughtWithPool, ShopRules.Buy(c, pool, Thing(30), 0x10, ResistanceEffectTests.Table(), 0));
        Assert.Equal(0, c.Money.Steel);
        Assert.Equal(30, pool.Coins[0]);
    }

    [Fact]
    public void BuyingWithTooLittleMoneyChangesNothing()
    {
        var c = Buyer(10);
        var pool = new MoneyPool();
        pool.Coins[0] = 5;
        Assert.Equal(BuyResult.NotEnoughMoney, ShopRules.Buy(c, pool, Thing(30), 0x10, ResistanceEffectTests.Table(), 0));
        Assert.Equal(10, c.Money.Steel);
        Assert.Empty(c.Items);
    }

    [Fact]
    public void AnOverloadedBuyerKeepsItsMoney()
    {
        var c = Buyer(100);
        var pool = new MoneyPool();
        Assert.Equal(BuyResult.Overloaded, ShopRules.Buy(c, pool, Thing(30, weight: 60000), 0x10, ResistanceEffectTests.Table(), 0));
        Assert.Equal(100, c.Money.Steel);
        Assert.Empty(c.Items);
    }

    // DECIDED (user, 2026-12-23, Fix; SH-D5): shop.pas:95,98 never test for a full item pool; the port refuses the 17th item and keeps the money.
    // DECIDED (user, 2026-12-23, Fix; SH-D3): shop.pas:66,138 wrap the price at 16 bits; 10000 times 10 is 100000, not 34464.
    [Fact]
    public void ADearStackIsNotChargedAWrappedPrice()
    {
        Assert.Equal(100000, ShopRules.Price(10000, 10, 0x10));
        Assert.Equal(80000, ShopRules.Price(10000, 0, 0x80));
        var c = Buyer(60000);
        var pool = new MoneyPool();
        Assert.Equal(BuyResult.NotEnoughMoney, ShopRules.Buy(c, pool, Thing(10000, quantity: 10), 0x10, ResistanceEffectTests.Table(), 0));
    }

    [Fact]
    public void ABuyerWithAFullItemPoolKeepsItsMoney()
    {
        var c = Buyer(100);
        var full = Enumerable.Range(0, 16).Select(_ => Thing(1)).ToList();
        c.Items = full;
        c.ItemCount = 16;
        var pool = new MoneyPool();
        Assert.Equal(BuyResult.Overloaded, ShopRules.Buy(c, pool, Thing(30), 0x10, ResistanceEffectTests.Table(), 0));
        Assert.Equal(100, c.Money.Steel);
        Assert.Equal(16, c.Items.Count);
    }

    [Fact]
    public void MenuChoicesHideTakeAndShareWithoutPoolMoney()
    {
        Assert.Equal([0, 1, 3, 5, 6], ShopRules.MenuChoices(false));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], ShopRules.MenuChoices(true));
        var pool = new MoneyPool();
        Assert.False(ShopRules.LeaveNeedsQuestion(pool));
        pool.Coins[2] = 1;
        Assert.True(ShopRules.LeaveNeedsQuestion(pool));
    }

    [Fact]
    public void VaultChoicesFollowWhatTheCharacterAndVaultHold()
    {
        var c = Buyer(0);
        Assert.Equal([0, 2, 5], VaultRules.MenuChoices(c, false, false));
        Assert.Equal([0, 1, 2, 5], VaultRules.MenuChoices(c, true, false));
        var rich = c.With(_w => { _w.Money = new Money(0, 1, 0); _w.Items = [Thing(1)]; });
        Assert.Equal([0, 2, 3, 4, 5], VaultRules.MenuChoices(rich, false, false));
    }

    // ---- temple ----

    private sealed class Host : ITempleHost
    {
        public bool Answer { get; set; }

        public List<string> Log { get; } = [];

        public bool ConfirmCureAnyway(RoundCreature creature, string message)
        {
            Log.Add("ask:" + message);
            return Answer;
        }

        public void RaiseDeadSpell(RoundCreature creature) => Log.Add("raise");

        public void RestorationSpell(RoundCreature creature) => Log.Add("restore");

        public void RemoveCurseSpell(RoundCreature creature) => Log.Add("uncurse");
    }

    private static (TempleServices Temple, RoundCreature Who, Host Host) Setup(int roll = 3)
    {
        var who = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(false, roll, who);
        var host = new Host();
        return (new TempleServices(engine, host), who, host);
    }

    [Fact]
    public void ServiceNamesAreTheHealingSpells() => Assert.Equal(11, TempleServices.ServiceNames().Count());

    [Fact]
    public void CureBlindnessRemovesBlindnessAndAsksWhenNotBlind()
    {
        var (temple, who, host) = Setup();
        who.Character = who.Character.With(_w => { _w.Effects = [new Effect(33, 10, 0, 0)]; });
        temple.CureBlindness(who);
        Assert.Empty(who.Character.Effects);
        Assert.Empty(host.Log);
        temple.CureBlindness(who);
        Assert.Equal(["ask:is not blind."], host.Log);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 7)]
    [InlineData(3, 12)]
    public void CureWoundsRestoresDiceByKind(int kind, int restored)
    {
        var (temple, who, _) = Setup(roll: 3);
        who.Character = who.Character.With(_w => { _w.HitPoints = who.Character.HitPoints.With(_w => { _w.Current = 1; _w.Maximum = 100; }); });
        temple.CureWounds(who, kind);
        Assert.Equal(1 + restored, who.Character.HitPoints.Current);
    }

    [Fact]
    public void HealRestoresAllButOneToFourAndCuresBlindness()
    {
        var (temple, who, _) = Setup(roll: 3);
        who.Character = who.Character.With(_w => { _w.Effects = [new Effect(33, 10, 0, 0)]; _w.HitPoints = who.Character.HitPoints.With(_w => { _w.Current = 2; _w.Maximum = 20; }); });
        temple.CureWounds(who, 4);
        Assert.Equal(17, who.Character.HitPoints.Current); // 2 + (20 - 2 - 3)
        Assert.Empty(who.Character.Effects);
    }

    [Fact]
    public void HealDoesNothingWhenTheRollWouldPassTheMaximum()
    {
        var (temple, who, _) = Setup(roll: 3);
        who.Character = who.Character.With(_w => { _w.HitPoints = who.Character.HitPoints.With(_w => { _w.Current = 19; _w.Maximum = 20; }); });
        temple.CureWounds(who, 4);
        Assert.Equal(19, who.Character.HitPoints.Current);
    }

    [Fact]
    public void RaiseDeadWorksOnlyOnTheDeadAndNotOnSilvanestiOrQualinestiElves()
    {
        var (temple, who, host) = Setup();
        who.Character = who.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Identity = who.Character.Identity.With(_w => { _w.Race = Race.Human; }); });
        temple.RaiseDead(who);
        Assert.Equal(["raise"], host.Log);
        host.Log.Clear();
        host.Answer = true;
        who.Character = who.Character.With(_w => { _w.Identity = who.Character.Identity.With(_w => { _w.Race = Race.QualinestiElf; }); });
        temple.RaiseDead(who);
        Assert.Equal(["ask:cannot be raised."], host.Log);
        host.Log.Clear();
        who.Character = who.Character.With(_w => { _w.Status = CreatureStatus.Okay; _w.Identity = who.Character.Identity.With(_w => { _w.Race = Race.Human; }); });
        temple.RaiseDead(who);
        Assert.Equal(["ask:is not dead."], host.Log);
    }

    [Fact]
    public void NeutralizePoisonClearsPoisonAndRestoresPlay()
    {
        var (temple, who, host) = Setup();
        who.Character = who.Character.With(_w => {
            _w.Status = CreatureStatus.Dying;
            _w.Enabled = false;
            _w.Effects = [new Effect(55, 10, 0, 0), new Effect(22, 10, 0, 0), new Effect(15, 10, 0, 0)];
            _w.HitPoints = who.Character.HitPoints.With(_w => { _w.Current = 0; });
         });
        temple.NeutralizePoison(who);
        Assert.Empty(who.Character.Effects);
        Assert.Equal(1, who.Character.HitPoints.Current);
        Assert.True(who.Character.Enabled);
        Assert.Equal(CreatureStatus.Okay, who.Character.Status);
        Assert.Empty(host.Log);
    }

    [Fact]
    public void NeutralizePoisonOnTheUnpoisonedAsksAndChangesNothing()
    {
        var (temple, who, host) = Setup();
        host.Answer = true;
        who.Character = who.Character.With(_w => { _w.Status = CreatureStatus.Dying; });
        temple.NeutralizePoison(who);
        Assert.Equal(["ask:is not poisoned."], host.Log);
        Assert.Equal(CreatureStatus.Dying, who.Character.Status);
    }

    [Fact]
    public void RemoveCurseNeedsACursedItemOrEffectOrAnAnswer()
    {
        var (temple, who, host) = Setup();
        temple.RemoveCurse(who);
        Assert.Equal(["ask:is not cursed."], host.Log);
        host.Log.Clear();
        who.Character = who.Character.With(_w => { _w.Effects = [new Effect(36, 10, 0, 0)]; }); // temple.pas:155 looks for C_Effect.CURSED (36)
        temple.RemoveCurse(who);
        Assert.Equal(["uncurse"], host.Log);
        host.Log.Clear();
        who.Character = who.Character.With(_w => { _w.Effects = []; _w.Items = [Thing(1).With(_w => { _w.Cursed = true; })]; });
        temple.RemoveCurse(who);
        Assert.Equal(["uncurse"], host.Log);
    }

    [Fact]
    public void StoneToFleshReturnsAStonedCharacterAtOneHitPoint()
    {
        var (temple, who, host) = Setup();
        who.Character = who.Character.With(_w => { _w.Status = CreatureStatus.Stoned; _w.Enabled = false; });
        temple.StoneToFlesh(who);
        Assert.Equal(CreatureStatus.Okay, who.Character.Status);
        Assert.True(who.Character.Enabled);
        Assert.Equal(1, who.Character.HitPoints.Current);
        Assert.Empty(host.Log);
        host.Answer = true;
        temple.StoneToFlesh(who);
        Assert.Equal(["ask:is not stoned."], host.Log);
    }

    [Fact]
    public void RestorationNeedsALostLevelOrAnAnswer()
    {
        var (temple, who, host) = Setup();
        host.Answer = false;
        temple.Restoration(who);
        Assert.Equal(["ask:has no lost levels."], host.Log);
        host.Log.Clear();
        var old = who.Character.Progression.OldClassLevels.ToArray();
        old[2] = 9;
        who.Character = who.Character.With(_w => { _w.Progression = who.Character.Progression.With(_w => { _w.OldClassLevels = old; }); });
        temple.Restoration(who);
        Assert.Equal(["restore"], host.Log);
    }

    [Fact]
    public void ChoosingRunsTheServiceAndExitEndsTheMenu()
    {
        var (temple, who, host) = Setup();
        Assert.False(temple.Choose(who, 1)); // cure disease: nothing
        Assert.Empty(host.Log);
        Assert.False(temple.Choose(who, 0));
        Assert.Equal(["ask:is not blind."], host.Log);
        Assert.True(temple.Choose(who, 11));
    }
}
