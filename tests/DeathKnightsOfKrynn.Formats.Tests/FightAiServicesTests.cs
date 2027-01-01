using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combatai.pas (DKK) CombatAiControl 41-82 and FinishRound 487-493, charhlp.pas IsHelpless
// 683-691 with gdconsts.pas:1550, cbtacts.pas HighestEnemyMovement 1363-1380 and fxengine.pas PutOutOfPlayWithStatus 704-722.
public sealed class FightAiServicesTests
{
    private const byte Sword = 1;

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Sword] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 0, 0xFF, 0x04, 0);
        return new BaseItemTable(items);
    }

    private static RoundCreature Fighter(sbyte side, params Item[] items) => Fighter(side, 0, items);

    // x is the column; 0 leaves the creature out of the arena.
    private static RoundCreature Fighter(sbyte side, int x, params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Items = items;
            _w.Money = new Money(0, 0, 0);
            _w.Enabled = true;
            _w.Combat = character.Combat.With(_w => {
                _w.Side = side;
                _w.ClassMask = 0xFF;
                _w.BaseThac0 = 20;
                _w.BaseMovement = 12;
                _w.CurrentMovement = 6;
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
             });
         }))
        {
            X = x,
            Y = 5,
            IconSize = (byte)(x > 0 ? 1 : 0),
        };
    }

    private static FightAiServices Services(IReadOnlyList<RoundCreature> creatures, BaseItemTable? table = null) =>
        new(creatures, new CombatState(OpenArena(), [], [], [], []), table, 0, 0, 0, new CombatRollsTests.Scripted([1]));

    // Terrain 5 is open ground (gdconsts.pas:terrain).
    private static CombatArena OpenArena() => new(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());

    [Fact]
    public void AMonstersTurnEquipsItAndPicksATarget()
    {
        var sword = new Item("Sword", Sword, [0, 0, 0], 0, 0, false, 0, false, 0, 1, 0, 0, 0, 0, null);
        var monster = Fighter(1, 10, sword);
        monster.Initiative = 5;
        var hero = Fighter(0, 11);
        var creatures = new[] { hero, monster };
        var ai = new CombatAi(Services(creatures, Table()), new CombatRollsTests.Scripted([4]));

        ai.Control(monster);

        Assert.True(monster.Character.Items[0].Equipped);
        Assert.Same(hero, monster.Target);
        Assert.Equal(0, monster.Initiative);
    }

    [Fact]
    public void AMonsterWithNoOneToFightGuards()
    {
        var monster = Fighter(1, 10);
        monster.Initiative = 5;
        var ai = new CombatAi(Services([Fighter(0), monster]), new CombatRollsTests.Scripted([4]));

        ai.Control(monster);

        Assert.True(monster.Guarding);
    }

    [Fact]
    public void TheEnemyTeamIsTheEnabledCreaturesOfTheOtherSide()
    {
        var party = Fighter(0);
        var dead = Fighter(1);
        dead.Character = dead.Character.With(_w => { _w.Enabled = false; });
        var services = Services([party, Fighter(1), Fighter(1), dead]);

        Assert.Equal(2, services.EnemyTeamCount(party));
    }

    [Theory]
    [InlineData(31, true)]
    [InlineData(52, true)]
    [InlineData(53, true)]
    [InlineData(30, false)]
    public void HelplessnessIsTheThreeEffects(byte effect, bool helpless)
    {
        var creature = Fighter(1);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(effect, 5, 0, 0)]; });

        Assert.Equal(helpless, Services([creature]).IsHelpless(creature));
    }

    [Fact]
    public void TheHighestEnemyMovementIsHalfTheirRate()
    {
        var party = Fighter(0);
        var monster = Fighter(1);

        // The rate is twice the base movement 12 (no table: twice the current 6, 12), so half is 6.
        Assert.Equal(6, Services([party, monster]).HighestEnemyMovement(party));
    }

    [Fact]
    public void ASurrenderPutsTheCreatureOutOfPlay()
    {
        var monster = Fighter(1);
        monster.Initiative = 3;

        Services([monster]).Surrender(monster, CreatureStatus.Unconscious);

        Assert.False(monster.Character.Enabled);
        Assert.Equal(CreatureStatus.Unconscious, monster.Character.Status);
        Assert.Equal(0, monster.Character.HitPoints.Current);
        Assert.Equal(0, monster.Initiative);
    }

    // fxengine.pas:719-720: RemoveEffectsHp0 (effect 52 is one of those it takes off).
    [Fact]
    public void ASurrenderTakesOffTheEffectsThatEndAtZeroHitPoints()
    {
        var monster = Fighter(1);
        monster.Character = monster.Character.With(_w => { _w.Effects = [new Effect(52, 5, 0, 0)]; });

        Services([monster]).Surrender(monster, CreatureStatus.Unconscious);

        Assert.Empty(monster.Character.Effects);
    }

    // fxengine.pas:710-711: DisplayMapViewCentered comes before the message.
    [Fact]
    public void ASurrenderMovesTheViewToTheCreatureBeforeItsMessage()
    {
        var monster = Fighter(1);
        var services = Services([monster]);
        services.Cues.Added = () => { };

        services.Surrender(monster, CreatureStatus.Unconscious);

        Assert.Equal((monster.X, monster.Y, (byte)3, (byte)3), services.Cues.Cues[0].Focus);
        Assert.Equal("surrenders", services.Cues.Cues[1].Text);
    }

    // combatai.pas:461-463: ScrollView(the attacker's cell, 2, DirTowardTarget).
    [Fact]
    public void BeforeAnAttackTheViewMovesTowardTheTarget()
    {
        var monster = Fighter(1);
        var foe = Fighter(0);
        var services = Services([foe, monster]);
        services.Cues.Added = () => { };

        services.ScrollViewToward(monster, monster);

        // The same cell reads as north.
        Assert.Equal((monster.X, monster.Y - 1, (byte)2, (byte)2), Assert.Single(services.Cues.Cues).Focus);
    }

    [Fact]
    public void AFleeingCreatureKeepsItsHitPoints()
    {
        var monster = Fighter(1);
        var hitPoints = monster.Character.HitPoints.Current;

        Services([monster]).Surrender(monster, CreatureStatus.Running);

        Assert.Equal(CreatureStatus.Running, monster.Character.Status);
        Assert.Equal(hitPoints, monster.Character.HitPoints.Current);
    }

    // cbtacts.pas:1227 (DKK): "Begins Casting" over a creature whose spell takes time, the computer's too.
    [Fact]
    public void ASlowSpellSaysBeginsCasting()
    {
        var caster = Fighter(0);
        var services = Services([caster, Fighter(1, 2)]);
        services.Cues.Added = () => { };
        services.Effects.State.CurrentCreature = caster;

        Assert.True(services.CastSpellCombat(caster, 1));

        Assert.True(caster.SpellCast > 0);
        Assert.Contains(services.Cues.Cues, cue => cue.Creature == caster && cue.Text == "Begins Casting");
    }
}
