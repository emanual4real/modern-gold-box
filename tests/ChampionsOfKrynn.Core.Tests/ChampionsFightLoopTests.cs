using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsFightLoopTests
{
    // combat.pas:CombatMain: the turns go round until one side is gone.
    [Fact]
    public void AFightPlaysToItsEnd()
    {
        var (fight, services, party, monster) = Setup();
        monster.Character.CurrentHitPoints = 100;
        party.Character.CurrentHitPoints = 3;

        services.CreateLoop().Run();

        Assert.False(party.Character.InPlay);
        Assert.True(monster.Character.InPlay);
        Assert.True(fight.State.RoundNumber > 0);
    }

    // combat.pas:373 and 387-389: a round ages the effects by a minute and reports a party member lying dying.
    [Fact]
    public void ARoundEndsWithTheClockAndTheDyingLine()
    {
        var (fight, services, party, monster) = Setup();
        services.PrepareFight();
        monster.Character.AddEffect(new(new EffectId(EffectKind.Bless), 1, 0, 0));
        party.Character.Status = CreatureStatus.Dying;
        party.Character.InPlay = false;

        services.AdvanceRound();

        Assert.Empty(monster.Character.Effects);
        Assert.True(services.BandageDying());
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "your teammate is dying");
    }

    private static (ChampionsFight Fight, ChampionsFightServices Services, CombatantState Party, CombatantState Monster) Setup()
    {
        var party = Creature(1, CombatSide.Player, 10);
        var monster = Creature(2, CombatSide.Enemy, 14);
        var fight = new ChampionsFight(
            [party, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        var spells = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        var ai = new ChampionsAiServices(fight, spells, new ChampionsAiSettings { MoraleBase = 100 });
        fight.State.RoundLimit = 30;
        return (fight, new ChampionsFightServices(fight, ai), party, monster);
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
        character.Runtime.Attacks = 2;
        character.Runtime.SetUnarmedProfile(0, 1, 8, 0);
        return new CombatantState(character, side, new(x, 10), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
