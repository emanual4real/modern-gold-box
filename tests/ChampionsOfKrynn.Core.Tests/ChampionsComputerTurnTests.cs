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

public sealed class ChampionsComputerTurnTests
{
    // combatai.pas:AiMoveAttack: a monster walks to its enemy and attacks it.
    [Fact]
    public void AMonsterClosesAndAttacks()
    {
        var (fight, ai, monster, fighter) = Setup(distance: 5);
        // combat.pas:204-208 (CoK): the view is on the creature whose turn it is, so its steps are shown.
        fight.Map.ScrollViewTo(monster.X, monster.Y, 2);

        ai.Ai.Control(monster);

        Assert.Equal(1, fight.Targets.Distance(monster, fighter));
        Assert.NotEmpty(ai.Steps);
        // combatai.pas:380-383: each step is shown under the whole moves left before it, 24 half-moves at the first.
        Assert.Equal(12, ai.Steps[0].MovesLeft);
        Assert.True(monster.Attacked || fighter.AttacksTaken > 0);
        Assert.Equal(0, monster.Initiative);
    }

    // combatai.pas:559-561: ScrollView(the attacker's cell, 2, DirTowardTarget) before the attack.
    [Fact]
    public void TheViewMovesTowardTheTargetBeforeAnAttack()
    {
        var (fight, ai, monster, fighter) = Setup(distance: 1);
        fight.Cues.Added = () => { };

        ai.Ai.Control(monster);

        var toward = CombatGeometry.DirectionToward(monster.X, monster.Y, fighter.X, fighter.Y);
        var (x, y) = CombatScroll.Beside(monster.X, monster.Y, toward);
        Assert.Equal((x, y, (byte)2, (byte)2), fight.Cues.Cues.First(cue => cue.Focus is not null).Focus);
    }

    // combatai.pas:108-112 (CoK): a spell begun in an earlier round goes off on the caster's next turn.
    [Fact]
    public void ABegunSpellIsCast()
    {
        var (_, ai, monster, fighter) = Setup(distance: 3);
        monster.Character.Spells.SetMemorized(0, new SpellId(SpellKind.MagicMissile));
        monster.SpellCast = (byte)SpellKind.MagicMissile;

        ai.Ai.Control(monster);

        Assert.True(fighter.Character.CurrentHitPoints < 100);
        // DECIDED: the spent slot is queued to be memorized again, as in DKK (SpellbookState.ExpendMemorized).
        Assert.True(monster.Character.Spells.Memorized[0]!.Pending);
        Assert.Equal(0, monster.SpellCast);
    }

    // combatai.pas:193-243 (CoK) SelectItemToUse: an equipped item's spell is cast and a charge spent.
    [Fact]
    public void AnEquippedWandIsUsed()
    {
        var (fight, ai, monster, fighter) = Setup(distance: 3);
        var wand = new Item(new(1), "wand", new(20), new StandardItemData(3, 15, 0));
        wand.Equipped = true;
        monster.Character.AddItem(wand);
        monster.CanUseItem = true;

        ai.ItemName = (_, _) => "wand";
        Assert.True(ai.Ai.SelectItemToUse(monster));

        // viewchar.pas:782-791.
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "uses an item");
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "Item: wand");

        Assert.True(fighter.Character.CurrentHitPoints < 100);
        Assert.Equal(2, ((StandardItemData)wand.Variant).Charges);
    }

    private static (ChampionsFight Fight, ChampionsAiServices Ai, CombatantState Monster, CombatantState Fighter) Setup(int distance)
    {
        var fighter = Creature(1, CombatSide.Player, 10);
        var monster = Creature(2, CombatSide.Enemy, 10 + distance);
        var fight = new ChampionsFight(
            [fighter, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        var spells = new ChampionsCombatSpellActions(fight, new ChampionsSpellCaster(fight));
        var ai = new ChampionsAiServices(fight, spells, new ChampionsAiSettings { MoraleBase = 100 });
        monster.Initiative = 5;
        monster.Movement = 24;
        fight.Effects.State.CurrentCreature = monster;
        return (fight, ai, monster, fighter);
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

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
