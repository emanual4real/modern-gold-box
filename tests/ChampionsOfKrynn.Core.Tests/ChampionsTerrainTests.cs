using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsTerrainTests
{
    // fxengine.pas:542-543 (CoK): an acid pool burns for 1d6, also at the start of a turn (b = 0).
    [Fact]
    public void AnAcidPoolBurnsAtTheStartOfATurn()
    {
        var (fight, fighter) = Setup();
        fight.State.Arena.SetTerrain(fighter.X, fighter.Y, fight.State.Arena.Policy.SpecialTerrains.AcidPool!.Value);
        var before = fighter.HitPoints;

        fight.Terrain.Consider(fighter, 0);

        Assert.True(fighter.HitPoints < before);
    }

    // fxengine.pas:513-541 (CoK): the cloud asks nothing of a creature when b = 0, and puts one of effects 30 and 31 on it after a step.
    [Fact]
    public void AStinkingCloudWorksAfterAStepOnly()
    {
        var (fight, fighter) = Setup();
        fight.State.Arena.SetTerrain(fighter.X, fighter.Y, fight.State.Arena.Policy.SpecialTerrains.StinkingCloud);

        fight.Terrain.Consider(fighter, 0);
        Assert.Empty(fighter.Character.Effects);

        fight.Terrain.Consider(fighter, 1);
        Assert.Contains(fighter.Character.Effects, effect =>
            effect.Id.Kind is EffectKind.StinkingCough or EffectKind.Helpless);
        Assert.Null(fight.Effects.State.CurrentCreature);
    }

    private static (ChampionsFight Fight, CombatantState Fighter) Setup()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "F", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 100,
            MaximumHitPoints = 100,
        };
        var fighter = new CombatantState(character, CombatSide.Player, new(10, 10), true) { IconSize = 1, AttackForm = 1 };
        var fight = new ChampionsFight(
            [fighter], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Ones(), new AttackSounds(1, 2, 3));
        return (fight, fighter);
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
