using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsMonsterAttackTests
{
    private const byte Floor = 23;

    // magic.pas:EffDragonBreath (CoK): the breather's maximum hit points in damage, halved by a save; three breaths.
    [Fact]
    public void ADragonBreathesColdOnItsEnemy()
    {
        var (fight, dragon, fighter) = Setup(EffectKind.ShortColdBreath, distance: 3);

        fight.Effects.Trigger(14, dragon);

        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "breathes cold");
        Assert.True(fighter.Character.CurrentHitPoints < 100);
        Assert.Equal(2, dragon.Character.Effects.Single().Strength);
        // magic.pas:2563-2565: it turns toward its first target.
        Assert.Equal(GridDirection.West, dragon.Facing);
    }

    // magic.pas:EffBreathePoison (2396-2440) and EffBreatheAcid (2469-2511): the breather turns toward its first target.
    [Theory]
    [InlineData(90)]
    [InlineData((int)EffectKind.PoisonBreath)]
    public void APoisonOrAcidBreatherTurnsToItsTarget(int effect)
    {
        var (fight, dragon, fighter) = Setup((EffectKind)effect, distance: 2);

        fight.Effects.Trigger(14, dragon);

        Assert.True(fighter.Character.CurrentHitPoints < 100);
        Assert.Equal(GridDirection.West, dragon.Facing);
    }

    // magic.pas:EffBreatheLightning (CoK).
    [Fact]
    public void ADragonBreathesLightning()
    {
        var (fight, dragon, fighter) = Setup(EffectKind.BreathBolt, distance: 3);

        fight.Effects.Trigger(14, dragon);

        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "Breathes!");
        Assert.True(fighter.Character.CurrentHitPoints < 100);
        // magic.pas:2458-2460.
        Assert.Equal(GridDirection.West, dragon.Facing);
    }

    // magic.pas:EffThrowFireball (CoK): no spell is spent, and the effect is gone.
    [Fact]
    public void AStoredFireballIsThrownOnce()
    {
        var (fight, mage, fighter) = Setup(EffectKind.StoredFireball, distance: 6);

        fight.Effects.Trigger(14, mage);

        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "throws a fireball");
        Assert.True(fighter.Character.CurrentHitPoints < 100);
        Assert.Empty(mage.Character.Effects);
    }

    // magic.pas:EffBlindBreathEnergyBolt (CoK): a d100 of 1 breathes on the adjacent enemy; lowest faces save nothing.
    [Fact]
    public void AnAdjacentEnemyIsBreathedOn()
    {
        var (fight, monster, fighter) = Setup(EffectKind.BlindBreathOrBolt, distance: 1);

        fight.Effects.Trigger(14, monster);

        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "Breathes!");
        Assert.Equal(80, fighter.Character.CurrentHitPoints);
        Assert.True(fighter.Character.HasEffect(new EffectId(EffectKind.Blind)));
    }

    // cbtacts.pas:903-909 (CoK): the attack asks CbtMap.CombatIconVisible, so a creature outside the 7 by 7 view does not count as seen.
    [Fact]
    public void ACreatureOutsideTheViewIsNotVisibleToAnAttack()
    {
        var (fight, user, _) = Setup(EffectKind.Blind, distance: 3);
        var services = (IAttackServices<CombatantState, Item>)fight;

        fight.Map.ShowOrigin(user.X - 3, user.Y - 3);
        Assert.True(services.IconVisible(user));
        fight.Map.ShowOrigin(user.X + 10, user.Y - 3);
        Assert.False(services.IconVisible(user));
    }

    // viewchar.pas:UseItem (CoK): done := EndActions for a combat spell in a fight, so a failed cast spends the item too.
    [Fact]
    public void AnItemWhoseCastFindsNoTargetIsStillSpent()
    {
        var (fight, user, fighter) = Setup(EffectKind.Blind, distance: 3);
        var actions = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        fighter.Character.InPlay = false;
        var spent = false;

        actions.UseItem(user, (byte)SpellKind.MagicMissile, () => spent = true);

        Assert.True(spent);
        Assert.Equal(100, fighter.Character.CurrentHitPoints);
    }

    // viewchar.pas:UseItem: the computer picks the target and the item is spent once its spell is cast.
    [Fact]
    public void AnItemsSpellIsCastAtAnEnemy()
    {
        var (fight, user, fighter) = Setup(EffectKind.Blind, distance: 3);
        var actions = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        var spent = false;

        actions.UseItem(user, (byte)SpellKind.MagicMissile, () => spent = true);

        Assert.True(spent);
        Assert.True(fighter.Character.CurrentHitPoints < 100);
    }

    private static (ChampionsFight Fight, CombatantState Monster, CombatantState Fighter) Setup(EffectKind effect, int distance)
    {
        var fighter = Creature(1, CombatSide.Player, 10);
        var monster = Creature(2, CombatSide.Enemy, 10 + distance);
        monster.Character.AddEffect(new(new EffectId(effect), 0, 0, 0));
        var fight = new ChampionsFight(
            [fighter, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), Floor),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Ones(), new AttackSounds(1, 2, 3));
        _ = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        fight.Effects.State.CurrentCreature = monster;
        return (fight, monster, fighter);
    }

    private static CombatantState Creature(int id, CombatSide side, int x)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 100,
            MaximumHitPoints = 100,
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
        };
        return new CombatantState(character, side, new(x, 10), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
