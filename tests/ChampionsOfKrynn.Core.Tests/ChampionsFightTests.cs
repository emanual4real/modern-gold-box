using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsFightTests
{
    private const byte Floor = 23;

    // cbtacts.pas:299-362: a melee attack that takes a monster down reports it and takes it off the arena.
    [Fact]
    public void AKillingAttackIsReportedAndTheMonsterFalls()
    {
        var (fight, fighter, monster) = Setup(new Highest());
        fighter.Character.Runtime.SetCurrentProfile(0, 2, 1, 6, 0);
        monster.Character.CurrentHitPoints = 1;
        fighter.AttacksLeft1 = 1;

        fight.Attacks.MakeAttack(fighter, monster, false, null);

        Assert.False(monster.Character.InPlay);
        Assert.Equal(0, monster.IconSize);
        var texts = fight.Cues.Cues.Select(cue => cue.Text).ToList();
        Assert.Contains("attacks", texts);
        Assert.Contains("goes down", texts);
        Assert.Contains(fight.Cues.Cues, cue => cue.Down && cue.Creature == monster);
    }

    // effhndlr.pas:1518-1577 and 1767-1830: the pool covers the cell until it drains.
    [Fact]
    public void AnAcidPoolCoversTheCellUntilItDrains()
    {
        var (fight, _, monster) = Setup();
        monster.Character.CurrentHitPoints = 0;
        monster.Character.InPlay = false;

        fight.DissolveIntoAcid(monster, new Ones());

        var arena = fight.State.Arena;
        Assert.Equal(arena.Policy.SpecialTerrains.AcidPool, arena.TerrainId(monster.X, monster.Y));
        Assert.True(fight.DrainAcidPool(monster.Character.Identity.Id, 0));
        Assert.Equal(Floor, arena.TerrainId(monster.X, monster.Y));
    }

    // effhndlr.pas:1503-1516 and fxengine.pas:1116-1137.
    [Fact]
    public void AQueuedCreatureExplodesAndHurtsItsNeighbours()
    {
        var (fight, fighter, monster) = Setup();
        monster.Character.AddEffect(new(KnownEffectIds.ExplodeWhenDowned, 0, 0, 0));
        monster.Character.InPlay = false;
        fight.QueueDownedExplosion(monster);
        Assert.Equal(CreatureStatus.Exploded, monster.Character.Status);

        fight.ProcessExplosionQueue();

        Assert.Equal(CreatureStatus.Dead, monster.Character.Status);
        Assert.True(fighter.Character.CurrentHitPoints < 10);
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "explodes.");
    }

    private static (ChampionsFight Fight, CombatantState Fighter, CombatantState Monster) Setup(IRandom? dice = null)
    {
        var fighter = Creature(1, CombatSide.Player, 1);
        var monster = Creature(2, CombatSide.Enemy, 2);
        var fight = new ChampionsFight(
            [fighter, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), Floor),
            new ReadiedItemQuery(new BaseItemCatalog([])), dice ?? new Ones(), new AttackSounds(1, 2, 3));
        return (fight, fighter, monster);
    }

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

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    // Every die shows its lowest face.
    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
