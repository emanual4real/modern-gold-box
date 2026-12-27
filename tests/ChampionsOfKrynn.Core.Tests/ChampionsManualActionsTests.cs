using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsManualActionsTests
{
    // combat.pas:CombatMenu (CoK): Yell is a Kender's, until somebody has yelled.
    [Fact]
    public void AKenderYellsOnce()
    {
        var (_, actions, kender, monster) = Setup(Race.Kender);
        monster.Character.Abilities[Ability.Intelligence] = new(10, 10);
        Assert.Contains(9, actions.CommandChoices(kender));

        var taunted = actions.Yell(kender);

        // The fixed die is the highest, so the saving throw succeeds and nobody is taunted; the yeller is still the yell target.
        Assert.Empty(taunted);
        Assert.True(actions.TurnOver);
        Assert.DoesNotContain(9, actions.CommandChoices(kender));
    }

    // charhlp.pas:1660-1680 BandageDying: the first dying member of the party is bandaged.
    [Fact]
    public void BandagingSaysWhoIsBandaged()
    {
        var (fight, actions, party, _) = Setup(Race.Human);
        party.Character.Status = CreatureStatus.Dying;

        Assert.Contains(8, actions.CommandChoices(party));
        actions.Bandage(party);

        Assert.Equal(CreatureStatus.Unconscious, party.Character.Status);
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "is bandaged");
    }

    // cbtacts.pas:1960-1993 VictoryCheat: every enemy is dead and off the map.
    [Fact]
    public void TheVictoryCheatKillsTheEnemies()
    {
        var (_, actions, party, monster) = Setup(Race.Human);

        actions.VictoryCheat();

        Assert.Equal(CreatureStatus.Dead, monster.Character.Status);
        Assert.False(monster.Character.InPlay);
        Assert.True(party.Character.InPlay);
    }

    // The user's override of cbtacts.pas:1960-1993: a charmed ally comes back instead of dying.
    [Fact]
    public void TheVictoryCheatSparesACharmedAlly()
    {
        var (fight, actions, party, _) = Setup(Race.Human);
        // A charm that has taken hold of a party member: bit $20, and the player's side in bit $40.
        EffectEngine<CombatantState>.AddEffect(party, (byte)EffectKind.Charm, 0, 0x20, true);
        party.Side = CombatSide.Enemy;

        actions.VictoryCheat();

        Assert.Equal(CombatSide.Player, party.Side);
        Assert.True(party.Character.InPlay);
    }

    // combat.pas:ManualControl (CoK): the attack of the move menu ends the turn.
    [Fact]
    public void AMoveIntoAFoeAttacksIt()
    {
        var (_, actions, party, monster) = Setup(Race.Human);
        party.Movement = 24;

        var outcome = actions.Move(party, 2);

        Assert.Equal(MoveOutcome.Foe, outcome);
        Assert.Same(monster, actions.Foe);
        Assert.Equal(AttackOutcome.Made, actions.MeleeAttack(party, monster, false));
        Assert.True(monster.Character.CurrentHitPoints < 100);
    }

    private static (ChampionsFight Fight, ChampionsManualActions Actions, CombatantState Party, CombatantState Monster) Setup(Race race)
    {
        var party = Creature(1, CombatSide.Player, 10, race);
        var monster = Creature(2, CombatSide.Enemy, 11, Race.Human);
        var arena = new CombatArenaGrid(new ChampionsCombatPolicy(), 23);
        var fight = new ChampionsFight(
            [party, monster], arena, new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        var caster = new ChampionsSpellCaster(fight);
        var spells = new ChampionsCombatSpellActions(fight, caster);
        var ai = new ChampionsAiServices(fight, spells, new ChampionsAiSettings { MoraleBase = 100 });
        var services = new ChampionsFightServices(fight, ai);
        var loop = services.CreateLoop();
        services.PrepareFight();
        // The start of a round gives the attacks.
        services.RecalcStats(party);
        services.RecalcAttacksLeft(party);
        party.AttackForm = 1;
        return (fight, new ChampionsManualActions(fight, ai, caster, loop), party, monster);
    }

    private static CombatantState Creature(int id, CombatSide side, int x, Race race)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", race, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 100,
            MaximumHitPoints = 100,
            Progression = new() { BaseThac0 = 40, BaseArmorClass = 10, MovementBase = 12 },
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
