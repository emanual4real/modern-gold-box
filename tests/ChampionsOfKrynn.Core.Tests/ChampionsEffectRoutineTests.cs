using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>Targeting, effect handlers and fight routines of CoK on the shared combat loop.</summary>
public sealed class ChampionsEffectRoutineTests
{
    // cbtacts.pas:654-673 CanTarget, fxengine.pas:368-377 and effhndlr.pas:985-992 EffInvisible: an invisible creature cannot
    // be chosen unless the current character has effect 24; a creature can always target itself.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void CanTarget(bool seesInvisible, bool allowed)
    {
        var (fight, _, party, monster) = Setup(new Ones());
        monster.Character.AddEffect(new(new EffectId(EffectKind.Invisible), 0, 255, 0));
        if (seesInvisible)
        {
            party.Character.AddEffect(new(new EffectId(EffectKind.Effect24), 0, 255, 0));
        }

        Assert.Equal(allowed, fight.Targets.CanTarget(party, monster, false));
        Assert.True(fight.Targets.CanTarget(monster, monster, false));
    }

    // effhndlr.pas:1116-1122 EffBlinking: once the creature's initiative is used up it cannot be targeted.
    [Theory]
    [InlineData(0, false)]
    [InlineData(5, true)]
    public void EffBlinking(int initiative, bool allowed)
    {
        var (fight, _, party, monster) = Setup(new Ones());
        monster.Character.AddEffect(new(new EffectId(EffectKind.Blinking), 0, 255, 0));
        monster.Initiative = (sbyte)initiative;

        Assert.Equal(allowed, fight.Targets.CanTarget(party, monster, false));
    }

    // effhndlr.pas:EffConfusion (1070-1108): on 1 to 10 the confusion ends and the creature flees under the computer.
    [Fact]
    public void EffConfusionSendsTheCreatureRunning()
    {
        var (fight, _, party, _) = Setup(new Ones());
        party.Character.AddEffect(new(new EffectId(EffectKind.Confused), 0, 255, 0));

        fight.Effects.TriggerEffect(party, (byte)EffectKind.Confused);

        Assert.False(party.Character.HasEffect(new EffectId(EffectKind.Confused)));
        Assert.True(party.Character.HasEffect(new EffectId(EffectKind.Fear)));
        Assert.NotEqual(0, party.Character.Runtime.QuickFight);
        Assert.Equal(0xB3, party.Character.Identity.Npc);
    }

    // The same, 11 to 60: the creature loses its turn.
    [Fact]
    public void EffConfusionLosesTheTurn()
    {
        var (fight, _, party, _) = Setup(new Fixed(30));
        party.Character.AddEffect(new(new EffectId(EffectKind.Confused), 0, 255, 0));
        party.Initiative = 8;

        fight.Effects.TriggerEffect(party, (byte)EffectKind.Confused);

        Assert.Equal(0, party.Initiative);
    }

    // combat.pas:TurnOnAuto (605-611): quick fight on, and a target on the creature's own side dropped.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TurnOnAuto(bool ownSide)
    {
        var (_, actions, party, monster) = Setup(new Ones());
        party.Target = ownSide ? party : monster;

        actions.ClearTarget(party);

        Assert.NotEqual(0, party.Character.Runtime.QuickFight);
        Assert.Same(ownSide ? null : monster, party.Target);
    }

    // cbtacts.pas:1415-1434 UpdateHostileHpPercent: the hostiles' hit points in twentieths, and nothing without hostiles.
    [Fact]
    public void UpdateHostileHpPercent()
    {
        var (fight, _, _, monster) = Setup(new Ones());
        var ai = new ChampionsAiServices(
            fight, new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight)),
            new ChampionsAiSettings { MoraleBase = 100 });
        var services = new ChampionsFightServices(fight, ai);
        monster.Character.CurrentHitPoints = 7;
        monster.Character.MaximumHitPoints = 20;

        services.UpdateHostileHpPercent();

        Assert.Equal(35, fight.State.HostileHpPercent);
        monster.Character.MaximumHitPoints = 0;
        services.UpdateHostileHpPercent();
        Assert.Equal(35, fight.State.HostileHpPercent);
    }

    // effhndlr.pas:1963-1969 EffHolyWater: when the attacker has a vial of holy water readied, the damage is 1d6+1.
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 9)]
    public void EffHolyWater(bool vial, int damage)
    {
        var (fight, _, party, monster) = Setup(new Ones());
        if (vial)
        {
            var item = new Item(new(1), "Holy Water", KnownItemTypes.HolyWaterVial, new StandardItemData(0, 0, 0)) { Equipped = true };
            party.Character.AddItem(item);
            party.Character.Runtime.SetEquipped(0, item);
        }

        fight.Effects.State.CurrentCreature = party;
        fight.Effects.State.CurrentDamage = 9;

        fight.Effects.CallHandler((byte)EffectKind.HolyWaterVulnerability, monster, null, false);

        Assert.Equal(damage, fight.Effects.State.CurrentDamage);
    }

    private static (ChampionsFight Fight, ChampionsManualActions Actions, CombatantState Party, CombatantState Monster) Setup(
        IRandom dice)
    {
        var party = Creature(1, CombatSide.Player, 10);
        var monster = Creature(2, CombatSide.Enemy, 11);
        var fight = new ChampionsFight(
            [party, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), dice, new AttackSounds(1, 2, 3));
        var caster = new ChampionsSpellCaster(fight);
        var ai = new ChampionsAiServices(
            fight, new ChampionsCombatSpellActions(fight, caster), new ChampionsAiSettings { MoraleBase = 100 });
        var services = new ChampionsFightServices(fight, ai);
        var loop = services.CreateLoop();
        services.PrepareFight();
        return (fight, new ChampionsManualActions(fight, ai, caster, loop), party, monster);
    }

    private static CombatantState Creature(int id, CombatSide side, int x)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
        };
        return new CombatantState(character, side, new(x, 10), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    private sealed class Fixed(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
