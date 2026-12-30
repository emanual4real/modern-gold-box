using ModernGoldBox.Core.Combat.Spells;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>The combat handlers of magic.pas (CoK) on the shared casting; the handlers CoK leaves empty run DKK's (decision MG-1).</summary>
public sealed class ChampionsSpellRoutineTests
{
    private const byte Floor = 23;

    // magic.pas:SpellSleep (1326-1349): a 4d4 pool, asleep while it lasts.
    [Fact]
    public void SpellSleep() => AssertGives(SpellKind.Sleep, 53, new Highest());

    // magic.pas:SpellHold (1352-1362).
    [Fact]
    public void SpellHold() => AssertGives(SpellKind.HoldPersonCleric, (int)EffectKind.Held, new Ones());

    // magic.pas:SpellBlink (1740-1743): the caster is the one picked.
    [Fact]
    public void SpellBlink() => AssertGives(SpellKind.BlinkMage, 37, new Ones());

    // magic.pas:SpellFaerieFire is empty in CoK (2090); DKK's runs (MG-1).
    [Fact]
    public void SpellFaerieFire() => AssertGives(SpellKind.FaerieFire, 13, new Ones());

    // magic.pas:SpellInvisibilityToAnimals is empty in CoK (2092); DKK's runs (MG-1).
    [Fact]
    public void SpellInvisibilityToAnimals() => AssertGives(SpellKind.InvisibilityToAnimals, 153, new Ones());

    // magic.pas:SpellCharmMonsters (2094-2107): the effect, and its handler takes the creature over.
    [Fact]
    public void SpellCharmMonsters()
    {
        var target = AssertGives(SpellKind.CharmMonsters, 11, new Ones());

        Assert.Equal(CombatSide.Player, target.Side);
    }

    // magic.pas:SpellConfusion (2109-2126).
    [Fact]
    public void SpellConfusion() => AssertGives(SpellKind.Confusion, 35, new Ones());

    // magic.pas:SpellSlow (1924-1927): the other side only.
    [Fact]
    public void SpellSlow()
    {
        var (fight, caster, friend, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.Slow, target, () => { }, friend);

        Assert.True(Has(target, EffectKind.Slowed));
        Assert.False(Has(friend, EffectKind.Slowed));
    }

    // magic.pas:SpellSnakeCharm (1390-1407): snakes in creature order while their hit points fit in the caster's.
    [Fact]
    public void SpellSnakeCharm()
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var first = Creature(2, CombatSide.Enemy, 8, type: 0x10);
        var tooBig = Creature(3, CombatSide.Enemy, 10, type: 0x10);
        var third = Creature(4, CombatSide.Enemy, 12, type: 0x10);
        var person = Creature(5, CombatSide.Enemy, 14);
        caster.Character.CurrentHitPoints = 20;
        first.Character.CurrentHitPoints = 12;
        tooBig.Character.CurrentHitPoints = 9;
        third.Character.CurrentHitPoints = 8;
        person.Character.CurrentHitPoints = 1;
        var fight = Fight(new Ones(), caster, first, tooBig, third, person);

        Cast(fight, caster, SpellKind.SnakeCharm, first, () => { });

        var charmed = (EffectKind)51;
        Assert.Equal([true, false, true, false], new[] { first, tooBig, third, person }.Select(snake => Has(snake, charmed)));
    }

    // magic.pas:SpellFireball (1745-1762): off a 3D map everyone within 2 cells of the aimed cell, on one only the chosen.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SpellFireball(bool inDungeon, bool burnsTheNeighbour)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var target = Creature(2, CombatSide.Enemy, 12);
        var neighbour = Creature(3, CombatSide.Enemy, 13);
        var fight = Fight(new Ones(), inDungeon, caster, target, neighbour);
        fight.Map.CalcGridDeltas();

        Cast(fight, caster, SpellKind.Fireball, target, () => { });

        Assert.True(target.Character.CurrentHitPoints < 20);
        Assert.Equal(burnsTheNeighbour, neighbour.Character.CurrentHitPoints < 20);
    }

    // magic.pas:SpellWandOfMagicMissiles (1989-1992): 2d4 + 2.
    [Fact]
    public void SpellWandOfMagicMissiles() => Assert.Equal(10, Damage(SpellKind.Spell65, new Highest()));

    // magic.pas:SpellCauseSeriousWounds (1994-2002): 2d8, +3 for a follower of deity 4, else +1.
    [Theory]
    [InlineData(4, 19)]
    [InlineData(0, 17)]
    public void SpellCauseSeriousWounds(sbyte deity, int damage) =>
        Assert.Equal(damage, Damage(SpellKind.CauseSeriousWounds, new Highest(), deity));

    // magic.pas:SpellCauseCriticalWounds (2059) and SpellConeBlast (2293-2304) are empty: the spell is spent for nothing.
    [Theory]
    [InlineData(SpellKind.CauseCriticalWounds)]
    [InlineData(SpellKind.ItemSpell98)]
    public void SpellCauseCriticalWoundsAndConeBlast(SpellKind spell)
    {
        var (fight, caster, _, target) = Setup(new Ones());
        var spent = false;

        Cast(fight, caster, spell, target, () => spent = true);

        Assert.True(spent);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.Empty(target.Character.Effects);
    }

    // magic.pas:SpellSticksToSnakes (2040-2049): below level 6 the snakes, at 6 they are smashed flat.
    [Theory]
    [InlineData(1, true)]
    [InlineData(6, false)]
    public void SpellSticksToSnakes(int level, bool snakes)
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.Progression.HighestLevel = (sbyte)level;

        Cast(fight, caster, SpellKind.SticksToSnakes, target, () => { });

        Assert.Equal(snakes, Has(target, EffectKind.Snakes));
    }

    // magic.pas:SpellDispelEvil is empty in CoK (2061); DKK's gives the caster Dispelling Evil (MG-1).
    [Fact]
    public void SpellDispelEvil()
    {
        var (fight, caster, _, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.DispelEvil, target, () => { });

        Assert.True(Has(caster, (EffectKind)4));
    }

    // magic.pas:SpellFlameStrike, SpellSlayLiving and SpellConeOfCold are empty in CoK (2063, 2072, 2256); DKK's run (MG-1).
    [Fact]
    public void SpellFlameStrike() => Assert.InRange(Damage(SpellKind.FlameStrike, new Ones()), 6, 48);

    [Fact]
    public void SpellSlayLiving()
    {
        var (fight, caster, _, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.SlayLiving, target, () => { });

        Assert.False(target.Character.InPlay);
    }

    [Fact]
    public void SpellConeOfCold()
    {
        var (fight, caster, _, target) = Setup(new Highest());
        caster.Character.Progression.SetClassLevel((int)CharacterClass.Mage, 9);
        target.X = 7;
        fight.Map.CalcGridDeltas();

        Cast(fight, caster, SpellKind.ConeOfCold, target, () => { });

        Assert.True(target.Character.CurrentHitPoints < 20);
    }

    // magic.pas:SpellEntangle is empty in CoK (2079-2088); DKK's runs (MG-1), and only outside a dungeon.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SpellEntangle(bool inDungeon, bool entangled)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var target = Creature(2, CombatSide.Enemy, 12);
        var fight = Fight(new Ones(), inDungeon, caster, target);

        Cast(fight, caster, SpellKind.Entangle, target, () => { });

        Assert.Equal(entangled, Has(target, EffectKind.Entangled));
    }

    // magic.pas:SpellFear (2147-2169): the cone's creatures run; DKK's check that the effect took (MG-3).
    [Fact]
    public void SpellFear()
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.X = 7;
        fight.Map.CalcGridDeltas();

        Cast(fight, caster, SpellKind.Fear, target, () => { });

        Assert.True(Has(target, (EffectKind)111));
        Assert.NotEqual(0, target.Character.Runtime.QuickFight);
    }

    // magic.pas:SpellRayOfEnfeeblement (1435-1438): the spell's effect on a target that fails its save.
    [Fact]
    public void SpellRayOfEnfeeblement()
    {
        var (fight, caster, _, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.RayOfEnfeeblement, target, () => { });

        Assert.True(Has(target, EffectKind.Enfeeble));
    }

    // magic.pas:SpellFumble (2204-2221): a failed save makes it clumsy, a made one slow.
    [Theory]
    [InlineData(false, 27)]
    [InlineData(true, (int)EffectKind.Slowed)]
    public void SpellFumble(bool saves, int effect)
    {
        var (fight, caster, _, target) = Setup(saves ? new Highest() : new Ones());

        Cast(fight, caster, SpellKind.Fumble, target, () => { });

        Assert.True(Has(target, (EffectKind)effect));
    }

    // magic.pas:SpellIceStorm (2223-2226): 3d10 with element 10, so cold resistance halves it, in both games (user decision).
    [Fact]
    public void SpellIceStorm()
    {
        Assert.Equal(3, Damage(SpellKind.IceStorm, new Ones()));
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.AddEffect(new(new EffectId(EffectKind.ResistCold), 0, 0, 0));

        Cast(fight, caster, SpellKind.IceStorm, target, () => { });

        Assert.Equal(19, target.Character.CurrentHitPoints);
    }

    // magic.pas:SpellCloudkill is empty in CoK (2233-2254); DKK's nine-cell cloud runs (MG-1).
    [Fact]
    public void SpellCloudkill()
    {
        var (fight, caster, _, target) = Setup(new Ones());
        fight.Map.CalcGridDeltas();

        Cast(fight, caster, SpellKind.Cloudkill, target, () => { });

        var cloud = Assert.Single(fight.State.Clouds);
        Assert.Equal(9, cloud.Covered.Count(covered => covered));
    }

    // magic.pas:SpellFeeblemind is empty in CoK (2267-2276); DQK's runs (MG-9), and the save is put back.
    [Fact]
    public void SpellFeeblemind()
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.SavingThrows.Set(4, 12);

        Cast(fight, caster, SpellKind.Feeblemind, target, () => { });

        Assert.True(Has(target, (EffectKind)61));
        Assert.Equal(12, target.Character.SavingThrows.Get(4));
    }

    // charhlp.pas:AnnounceHealStatus (1341-1353).
    [Theory]
    [InlineData(19, "is fully healed")]
    [InlineData(2, "is partially healed")]
    public void AnnounceHealStatus(int hitPoints, string said)
    {
        var (fight, caster, friend, _) = Setup(new Ones());
        friend.Character.CurrentHitPoints = (byte)hitPoints;

        Cast(fight, caster, SpellKind.CureLightWounds, friend, () => { });

        Assert.Contains(fight.Cues.Cues, cue => cue.Text == said);
    }

    // effhndlr.pas:EffDragonFear (1599-1623): the other side's adjacent creatures flee on a failed save.
    [Fact]
    public void EffDragonFear()
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var near = Creature(2, CombatSide.Enemy, 6);
        var far = Creature(3, CombatSide.Enemy, 12);
        var fight = Fight(new Ones(), caster, near, far);
        fight.Map.CalcGridDeltas();

        fight.Effects.CallHandler((byte)EffectKind.FrightenAdjacent, caster, null, false);

        Assert.True(Has(near, (EffectKind)111));
        Assert.False(Has(far, (EffectKind)111));
    }

    // effhndlr.pas:EffImmuneSleepCharm (1930-1934): a pending charm (11) or sleep (53) is stopped, another effect is not.
    [Theory]
    [InlineData(11, 0)]
    [InlineData(53, 0)]
    [InlineData(31, 31)]
    public void EffImmuneSleepCharm(byte pending, byte left)
    {
        var (fight, _, _, target) = Setup(new Ones());
        fight.Effects.State.CurrentEffectId = pending;

        fight.Effects.CallHandler((byte)EffectKind.ImmuneCharmSleep, target, null, false);

        Assert.Equal(left, fight.Effects.State.CurrentEffectId);
    }

    // cbtacts.pas:HighestEnemyMovement (1436-1453) through AttemptFlee: only a slower pursuer is outrun for sure.
    [Theory]
    [InlineData(6, false)]
    [InlineData(18, true)]
    public void HighestEnemyMovement(byte enemyMovement, bool caught)
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.Progression.MovementBase = enemyMovement;
        var session = new ChampionsFightSession(fight, new ChampionsAiSettings());
        fight.Map.CalcGridDeltas();

        session.Ai.AttemptFlee(caster);

        Assert.Equal(caught, caster.Character.InPlay);
    }

    // cbtacts.pas:FindCureTarget (1001-1047): the hurt one of its side beside the caster with the fewest hit points.
    [Fact]
    public void FindCureTarget()
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var hurt = Creature(2, CombatSide.Player, 6);
        var worse = Creature(3, CombatSide.Player, 4);
        var enemy = Creature(4, CombatSide.Enemy, 5);
        enemy.Y = 6;
        var fight = Fight(new Ones(), caster, hurt, worse, enemy);
        hurt.Character.CurrentHitPoints = 12;
        worse.Character.CurrentHitPoints = 7;
        enemy.Character.CurrentHitPoints = 1;
        fight.Map.CalcGridDeltas();

        Assert.Same(worse, fight.Map.FindCureTarget(caster, fight.State.Downed));
    }

    // magic.pas:SpellBurningHands (1232-1236): damage equal to the caster level.
    [Fact]
    public void SpellBurningHands() => Assert.Equal(5, MageDamage(SpellKind.BurningHands, new Highest()));

    // magic.pas:SpellMagicMissile (1305-1310): cl = level + 1, then cl div 2 + (cl div 2)d4; level 5 is three missiles.
    [Theory]
    [InlineData(false, 6)]
    [InlineData(true, 15)]
    public void SpellMagicMissile(bool highest, int damage) =>
        Assert.Equal(damage, MageDamage(SpellKind.MagicMissile, highest ? new Highest() : new Ones()));

    // magic.pas:SpellShockingGrasp (1319-1323): 1d8 + level, and a touch spell rolls to hit (857-864): a 1 misses.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 13)]
    public void SpellShockingGrasp(bool highest, int damage) =>
        Assert.Equal(damage, MageDamage(SpellKind.ShockingGrasp, highest ? new Highest() : new Ones()));

    // magic.pas:SpellSilence (1369-1372).
    [Fact]
    public void SpellSilence() => AssertGives(SpellKind.Silence15Radius, (int)EffectKind.Silence, new Ones());

    // magic.pas:SpellCauseDisease (1597-1600): a touch spell, so the save (a 1) fails and then the touch (a 20) hits.
    [Fact]
    public void SpellCauseDisease() => AssertGives(SpellKind.CauseDisease, (int)EffectKind.Disease, new Rolls(1, 20));

    // magic.pas:SpellBestowCurse (1735-1738).
    [Fact]
    public void SpellBestowCurse() => AssertGives(SpellKind.BestowCurse2, (int)EffectKind.Cursed, new Ones());

    // magic.pas:SpellWandOfParalyzation (1973-1976).
    [Fact]
    public void SpellWandOfParalyzation() => AssertGives((SpellKind)61, (int)EffectKind.Held, new Ones());

    // magic.pas:SpellLightningBolt (1913-1922): the aimed creature, then those the bolt reaches beyond it.
    [Fact]
    public void SpellLightningBolt()
    {
        var (target, beyond) = Bolt(inDungeon: false, wall: false);

        Assert.True(target > 0);
        Assert.True(beyond > 0);
    }

    // magic.pas:LightningAttackAt (1807-1826) and LightningPath: on a 3D map a wall turns the bolt back over the creatures.
    [Fact]
    public void LightningAttackAt()
    {
        var open = Bolt(inDungeon: false, wall: true);
        var indoors = Bolt(inDungeon: true, wall: true);

        Assert.True(indoors.Target + indoors.Beyond > open.Target + open.Beyond);
    }

    // magic.pas:SpellHold with effhndlr.pas:EffImmuneParalysis (1936) and EffMinorGlobe (1402-1405), condition 9.
    [Theory]
    [InlineData(EffectKind.ImmuneHold)]
    [InlineData(EffectKind.MinorGlobe)]
    public void EffImmuneParalysisAndEffMinorGlobeStopHoldPerson(EffectKind protection)
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.AddEffect(new(new EffectId(protection), 0, 255, 0));

        Cast(fight, caster, SpellKind.HoldPersonCleric, target, () => { });

        Assert.False(Has(target, EffectKind.Held));
    }

    // magic.pas:ClampCell (1030-1035): columns 0..49, rows 0..24.
    [Theory]
    [InlineData(-1, 30, 0, 24)]
    [InlineData(50, -3, 49, 0)]
    [InlineData(7, 8, 7, 8)]
    public void ClampCell(int x, int y, int clampedX, int clampedY) =>
        Assert.Equal((clampedX, clampedY), SpellShapes.ClampCell(x, y));

    // magic.pas:SetLine (1023-1028): the cone walks the line from the caster, and takes a creature standing on it.
    [Fact]
    public void SetLine()
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var near = Creature(2, CombatSide.Enemy, 7);
        var target = Creature(3, CombatSide.Enemy, 8);
        var fight = Fight(new Highest(), caster, near, target);
        caster.Character.Progression.SetClassLevel((int)CharacterClass.Mage, 9);
        fight.Map.CalcGridDeltas();

        Cast(fight, caster, SpellKind.ConeOfCold, target, () => { });

        Assert.True(near.Character.CurrentHitPoints < 20);
    }

    private static int MageDamage(SpellKind spell, IRandom dice)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var target = Creature(2, CombatSide.Enemy, 6);
        var fight = Fight(dice, caster, target);
        caster.Character.Progression.SetClassLevel((int)CharacterClass.Mage, 5);
        target.Character.MaximumHitPoints = target.Character.CurrentHitPoints = 100;

        Cast(fight, caster, spell, target, () => { });

        return 100 - target.Character.CurrentHitPoints;
    }

    private static (int Target, int Beyond) Bolt(bool inDungeon, bool wall)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var target = Creature(2, CombatSide.Enemy, 8);
        var beyond = Creature(3, CombatSide.Enemy, 9);
        var fight = Fight(new Ones(), inDungeon, caster, target, beyond);
        caster.Character.Progression.SetClassLevel((int)CharacterClass.Mage, 5);
        foreach (var creature in new[] { target, beyond })
        {
            creature.Character.MaximumHitPoints = creature.Character.CurrentHitPoints = 100;
        }

        if (wall)
        {
            var policy = fight.State.Arena.Policy;
            var impassable = Enumerable.Range(1, 66).First(id => policy.GetTerrain((byte)id).MovementCost == CombatTerrain.Impassable);
            fight.State.Arena.SetTerrain(10, 5, (byte)impassable);
        }

        fight.Map.CalcGridDeltas();
        Cast(fight, caster, SpellKind.LightningBolt, target, () => { });
        return (100 - target.Character.CurrentHitPoints, 100 - beyond.Character.CurrentHitPoints);
    }

    private static CombatantState AssertGives(SpellKind spell, int effect, IRandom dice)
    {
        var (fight, caster, _, target) = Setup(dice);

        Cast(fight, caster, spell, target, () => { });

        Assert.True(Has(target, (EffectKind)effect));
        return target;
    }

    private static int Damage(SpellKind spell, IRandom dice, sbyte deity = 0)
    {
        var caster = Creature(1, CombatSide.Player, 5, deity: deity);
        var target = Creature(2, CombatSide.Enemy, 12);
        var fight = Fight(dice, caster, target);
        target.Character.MaximumHitPoints = target.Character.CurrentHitPoints = 100;

        Cast(fight, caster, spell, target, () => { });

        return 100 - target.Character.CurrentHitPoints;
    }

    private static bool Has(CombatantState creature, EffectKind effect) =>
        creature.Character.HasEffect(new EffectId(effect));

    private static void Cast(
        ChampionsFight fight, CombatantState caster, SpellKind spell, CombatantState target, Action spend,
        CombatantState? alsoPicked = null)
    {
        var casting = new ChampionsSpellCaster(fight);
        var state = fight.Effects.State;
        state.CurrentCreature = caster;
        casting.CastSpell(
            (byte)spell, inCombat: true, noPrompt: true,
            () =>
            {
                state.SpellTargets.Clear();
                state.SpellTargets.Add(target);
                if (alsoPicked is not null)
                {
                    state.SpellTargets.Add(alsoPicked);
                }

                (state.TargetX, state.TargetY) = ((byte)target.X, (byte)target.Y);
                return true;
            },
            () => true, spend, () => false);
    }

    private static (ChampionsFight Fight, CombatantState Caster, CombatantState Friend, CombatantState Target) Setup(IRandom dice)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var friend = Creature(2, CombatSide.Player, 3);
        var target = Creature(3, CombatSide.Enemy, 12);
        return (Fight(dice, caster, friend, target), caster, friend, target);
    }

    private static ChampionsFight Fight(IRandom dice, params CombatantState[] creatures) => Fight(dice, false, creatures);

    private static ChampionsFight Fight(IRandom dice, bool inDungeon, params CombatantState[] creatures) => new(
        creatures, new CombatArenaGrid(new ChampionsCombatPolicy(), Floor), new ReadiedItemQuery(new BaseItemCatalog([])), dice,
        new AttackSounds(1, 2, 3))
    {
        InDungeon = inDungeon,
    };

    private static CombatantState Creature(int id, CombatSide side, int x, byte type = 0, sbyte deity = 0)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Cleric, 0, 0) { CharacterType = type, Deity = deity },
            new(), new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
        };
        return new CombatantState(character, side, new(x, 5), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    // The given faces in turn, then the lowest.
    private sealed class Rolls(params int[] faces) : IRandom
    {
        private int next;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            next < faces.Length ? Math.Clamp(faces[next++], minimumInclusive, maximumInclusive) : minimumInclusive;
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
