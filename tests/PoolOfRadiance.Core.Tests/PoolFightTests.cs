using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolFightTests
{
    private sealed class Seeded(int seed) : IRandom
    {
        private readonly Random random = new(seed);

        public int Next(int minimumInclusive, int maximumInclusive) => random.Next(minimumInclusive, maximumInclusive + 1);
    }

    private sealed class Map : IDungeonArenaSource
    {
        public byte GetBarrierType(int x, int y, GridDirection direction) => 1;

        public byte GetWallType(int x, int y, GridDirection direction) => 0;

        public byte GetMapEvent(int x, int y) => 0;
    }

    private static readonly BaseItemTable Items = new([]);

    // OVL08.PAS:73-107: rounds until one side is gone.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AStrongPartyWins(int seed)
    {
        PoolCharacter[] party = [Fighter("Ann", 60, toHit: 55, damage: 8), Fighter("Ben", 60, toHit: 55, damage: 8)];
        PoolCharacter[] orcs = [Monster("orc 1", 6), Monster("orc 2", 6)];

        var session = Play(party, orcs, seed);

        Assert.All(orcs, orc => Assert.NotEqual(CreatureStatus.Okay, orc.Status));
        Assert.Contains(party, member => member.Status == CreatureStatus.Okay);
        var cues = session.TakeCues();
        Assert.Contains(cues, cue => cue.Text == "attacks");
        Assert.Contains(cues, cue => cue.Text == "goes down");
    }

    [Fact]
    public void AWeakPartyLoses()
    {
        PoolCharacter[] party = [Fighter("Ann", 3, toHit: 30, damage: 1)];
        PoolCharacter[] giants = [Monster("giant 1", 60, toHit: 55, damage: 12), Monster("giant 2", 60, toHit: 55, damage: 12)];

        Play(party, giants, 1);

        Assert.NotEqual(CreatureStatus.Okay, party[0].Status);
        Assert.All(giants, giant => Assert.Equal(CreatureStatus.Okay, giant.Status));
    }

    // OVL13.PAS:209-214: the party's movement bonus, and 1 for a movement outside 1..$60, both doubled into half squares.
    [Theory]
    [InlineData(12, 3, 30)]
    [InlineData(95, 3, 2)]
    [InlineData(0, 0, 2)]
    public void MovementTakesThePartyBonus(byte movement, byte bonus, byte expected)
    {
        PoolCharacter[] party = [Fighter("Ann", 10), Fighter("Ben", 10), Fighter("Cat", 10)];
        foreach (var member in party)
        {
            member.Movement = movement;
        }
        var session = Session(party, [Monster("orc", 6)], 1, new(0, 0, bonus, 0, 50, 0));

        session.Step();

        // Those still waiting for their turn hold the round's movement.
        var waiting = session.Fight.Creatures.Where(c => c.Side == CombatSide.Player && c.Initiative > 0).ToList();
        Assert.NotEmpty(waiting);
        Assert.All(waiting, creature => Assert.Equal(expected, creature.Movement));
    }

    // Gives every turn of the player's one command.
    private sealed class Player(Action<PoolCreature, ICombatCommands<PoolCreature>> command) : IPoolManualControl
    {
        public List<PoolCreature> Turns { get; } = [];

        public IEnumerable<bool> Turn(PoolCreature creature, ICombatCommands<PoolCreature> actions)
        {
            Turns.Add(creature);
            command(creature, actions);
            yield break;
        }

        public IEnumerable<bool> ContinueBattle(Action<bool> answer)
        {
            answer(false);
            yield break;
        }
    }

    // OVL08.PAS:158-161: the player has the turns of the members the computer does not run.
    [Fact]
    public void ThePlayerTakesTheTurnsOfTheirOwnMembers()
    {
        PoolCharacter[] party = [Fighter("Ann", 30), Fighter("Ben", 30), Fighter("Cat", 30)];
        party[1].QuickFight = true;
        party[2].Npc = 0x80 + 50;
        var player = new Player((creature, actions) => actions.End(creature));
        var session = Session(party, [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        for (var turn = 0; turn < 40; turn++)
        {
            session.Step();
        }

        Assert.NotEmpty(player.Turns);
        Assert.All(player.Turns, creature => Assert.Same(party[0], creature.Character));
    }

    // OVL08.PAS:136-153 draws the turn's creature in the panel before it acts; 290: View is always offered, and RES12.PAS:586-592
    // the panel names a readied weapon, none here.
    [Fact]
    public void ATurnIsShownAsItBeginsAndOffersView()
    {
        var offered = new List<int>();
        var player = new Player((creature, actions) =>
        {
            offered.AddRange(actions.CommandChoices(creature));
            Assert.Null(actions.WeaponName(creature));
            actions.End(creature);
        });
        var session = Session([Fighter("Ann", 30)], [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;
        session.ShowAsItHappens = true;

        while (player.Turns.Count == 0 && session.Step())
        {
            if (session.TakeTurnCursor() is { } begun && player.Turns.Count == 0)
            {
                Assert.True(session.Showing);
                Assert.Contains(begun, session.Fight.Creatures);
            }
        }

        Assert.Contains((int)PoolCombatWord.View, offered);
    }

    // OVL08.PAS:200-203, Quick: the computer finishes the turn and keeps the member. The space bar (242-249) takes it back.
    [Fact]
    public void QuickHandsAMemberToTheComputerAndTheSpaceBarTakesItBack()
    {
        var member = Fighter("Ann", 60);
        var player = new Player((creature, actions) => actions.Quick(creature));
        var session = Session([member], [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        while (player.Turns.Count == 0)
        {
            session.Step();
        }

        Assert.True(member.QuickFight);
        session.Release();
        for (var turn = 0; turn < 10 && player.Turns.Count < 2; turn++)
        {
            session.Step();
        }

        Assert.Equal(2, player.Turns.Count);
    }

    // OVL13.PAS:2095-2130, GodsIntervene: every monster is dead and off the map, and the turns end.
    [Fact]
    public void TheVictoryCheatKillsEveryMonster()
    {
        var member = Fighter("Ann", 60);
        var player = new Player((creature, actions) => actions.VictoryCheat());
        var session = Session([member], [Monster("orc", 60), Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        for (var turn = 0; turn < 20 && session.Step(); turn++)
        {
        }

        Assert.Single(player.Turns);
        Assert.All(
            session.Fight.Creatures.Where(creature => creature.Side == CombatSide.Enemy),
            creature => Assert.Equal((false, CreatureStatus.Dead, 0),
                (creature.Character.InPlay, creature.Character.Status, (int)creature.IconSize)));
        Assert.Equal(CreatureStatus.Okay, member.Status);
        Assert.False(session.Step());
    }

    // OVL13.PAS:1564-1592: attacking an ally, once confirmed, turns those the computer runs against the party.
    // OVL08.PAS:318: each round that ends is a minute.
    [Fact]
    public void AttackingAnAllyStartsABrawl()
    {
        var hired = Fighter("Hired", 60);
        hired.Npc = 0x80 + 50;
        PoolFightSession? session = null;
        var player = new Player((creature, actions) => actions.AimAttack(creature, session!.Fight.Creatures[1], true));
        session = Session([Fighter("Ann", 60), hired], [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        while (player.Turns.Count == 0 && session.Step())
        {
        }
        for (var turn = 0; turn < 20 && session.Step(); turn++)
        {
        }

        Assert.True(session.Fight.AllyAttacked);
        Assert.Equal((CombatSide.Enemy, 1), (session.Fight.Creatures[1].Side, (int)hired.Side));
        Assert.True(session.Fight.RoundsPassed > 0);
    }

    // OVL13.PAS:595-645: a fighter of a level strikes each level-0 enemy beside it, up to one for each level.
    [Fact]
    public void AFighterSweepsTheLevellessEnemiesAroundThem()
    {
        var fighter = Fighter("Ann", 60);
        fighter.Classes = ClassCombination.Fighter;
        fighter.ClassLevels[(int)CharacterClass.Fighter] = 3;
        var session = Session(
            [fighter], [.. Enumerable.Range(1, 8).Select(number => Monster($"kobold {number}", 4))], 1, new(0, 0, 0, 0, 50, 0));
        var messages = new List<string>();
        for (var turn = 0; turn < 500 && session.Step(); turn++)
        {
            messages.AddRange(session.TakeCues().Select(cue => cue.Text));
        }

        Assert.Contains("sweeps", messages);
    }

    // OVL13.PAS:RefreshAttacks and StartCombatantRound: a monster's second attack form strikes too, with its own dice.
    [Fact]
    public void AMonstersSecondAttackStrikesToo()
    {
        var monster = Monster("bear", 60, toHit: 80, damage: 1);
        monster.SecondaryAttacks = 2;
        monster.SecondaryDamageRolls = 1;
        monster.SecondaryDamageSides = 1;
        monster.SecondaryDamageModifier = 20;
        var fighter = Fighter("Ann", 90, toHit: 1);

        Play([fighter], [monster], 1);

        // The first form does 1 point a blow; only the second can take 21.
        Assert.True(fighter.CurrentHitPoints <= 90 - 21);
    }

    // DECIDED (user, 2026-12-30): a cleric is offered Turn only in a fight with undead; OVL08.PAS:298 offers it always.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TurnIsOfferedOnlyInAFightWithUndead(sbyte rank, bool expected)
    {
        var cleric = Fighter("Ann", 60);
        cleric.Classes = ClassCombination.Cleric;
        cleric.ClassLevels[(int)CharacterClass.Cleric] = 9;
        var monster = Monster("first", 60);
        monster.UndeadRank = rank;
        var offered = new List<int>();
        var player = new Player((creature, actions) =>
        {
            offered.AddRange(actions.CommandChoices(creature));
            actions.End(creature);
        });
        var session = Session([cleric], [monster], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        while (player.Turns.Count == 0 && session.Step())
        {
        }

        Assert.Equal(expected, offered.Contains((int)PoolCombatWord.Turn));
    }

    // OVL09.PAS:127-139: a computer's cleric turns the undead it sees, once a fight.
    [Fact]
    public void AComputersClericTurnsUndeadOnce()
    {
        var cleric = Fighter("Ann", 60);
        cleric.Classes = ClassCombination.Cleric;
        cleric.ClassLevels[(int)CharacterClass.Cleric] = 9;
        PoolCharacter[] skeletons = [Monster("first", 4), Monster("second", 4)];
        foreach (var skeleton in skeletons)
        {
            skeleton.UndeadRank = 1;
        }

        var session = Session([cleric], skeletons, 1, new(0, 0, 0, 0, 50, 0));
        var messages = new List<string>();
        for (var turn = 0; turn < 500 && session.Step(); turn++)
        {
            messages.AddRange(session.TakeCues().Select(cue => cue.Text));
        }

        Assert.Single(messages, "turns undead...");
        Assert.Contains("Is destroyed", messages);
    }

    private static void Affect(PoolCharacter character, byte number) =>
        character.Effects.Add(new Effect((byte)PoolMagicIds.ToEffectKind(number), 0, 0, 0));

    // RES12.PAS:610-619 and OVL13.PAS:824: a helpless creature ($34, held) is slain where it stands.
    [Fact]
    public void AHeldCreatureIsSlain()
    {
        var orc = Monster("orc", 50);
        Affect(orc, 0x34);

        var session = Play([Fighter("Ann", 40)], [orc], 1);

        Assert.NotEqual(CreatureStatus.Okay, orc.Status);
        Assert.Contains(session.TakeCues(), cue => cue.Text.Contains("slays helpless", StringComparison.Ordinal));
    }

    // OVL12.PAS, PoisonAttackTarget, and OVL24.PAS:157-170: a poisonous bite ($40, on the second attack form) kills who
    // does not save, whatever its damage.
    [Fact]
    public void APoisonousBiteKills()
    {
        var spider = Monster("spider", 90, toHit: 60, damage: 1);
        spider.SecondaryAttacks = 2;
        spider.SecondaryDamageRolls = 1;
        spider.SecondaryDamageSides = 1;
        Affect(spider, 0x40);
        var fighter = Fighter("Ann", 90, toHit: 1);
        fighter.SavingThrows[0] = 100;

        var session = Play([fighter], [spider], 1);

        Assert.Equal(CreatureStatus.Dead, fighter.Status);
        Assert.Contains(session.TakeCues(), cue => cue.Text == "is Poisoned");
    }

    // OVL12.PAS, ParalyzeAttackTargetUnlessImmune: a ghoul's touch ($44) holds, and the held are slain.
    [Fact]
    public void AGhoulsTouchHolds()
    {
        var ghoul = Monster("ghoul", 90, toHit: 60, damage: 1);
        Affect(ghoul, 0x44);
        var fighter = Fighter("Ann", 90, toHit: 1);
        fighter.SavingThrows[0] = 100;

        var session = Play([fighter], [ghoul], 1);

        Assert.NotEqual(CreatureStatus.Okay, fighter.Status);
        var cues = session.TakeCues();
        Assert.Contains(cues, cue => cue.Text == "is Paralyzed");
        Assert.Contains(cues, cue => cue.Text.Contains("slays helpless", StringComparison.Ordinal));
    }

    private static PoolCharacter Mage(string name, byte spell)
    {
        var mage = Fighter(name, 20);
        mage.Classes = ClassCombination.MagicUser;
        mage.ClassLevels[(int)CharacterClass.MagicUser] = 5;
        mage.HighestLevel = 5;
        mage.MemorizedSpells[0] = new(spell, false);
        return mage;
    }

    // User, 2026-12-29: the computer casts nothing where no magic works.
    [Fact]
    public void TheComputerCastsNothingWhereNoMagicWorks()
    {
        var mage = Mage("Ann", 15);
        (mage.QuickFight, mage.Npc) = (true, 0x80 + 50);
        var session = Session([mage, Fighter("Ben", 60)], [Monster("orc", 60)], 1,
            new(0, 0, 0, 0, 50, 0, NoCasting: true));
        for (var turn = 0; turn < 40; turn++)
        {
            session.Step();
        }

        Assert.False(mage.MemorizedSpells[0].Pending);
    }

    // OVL09.PAS, CastMemorizedSpell: the computer casts what it holds, and the slot waits for the next rest (D1).
    [Fact]
    public void TheComputerCastsItsSpells()
    {
        var mage = Mage("Ann", 15);
        (mage.QuickFight, mage.Npc) = (true, 0x80 + 50);
        PoolCharacter[] orcs = [Monster("orc", 60)];
        var session = Session([mage, Fighter("Ben", 60)], orcs, 1, new(0, 0, 0, 0, 50, 0));

        var turns = 0;
        while (!mage.MemorizedSpells[0].Pending && session.Step())
        {
            Assert.True(++turns < 2000, "The spell is never cast.");
        }

        Assert.True(mage.MemorizedSpells[0].Pending);
        Assert.Contains(session.TakeCues(), cue => cue.Text == "Casts a Spell");
        Assert.True(orcs[0].CurrentHitPoints < 60);
    }

    // OVL09.PAS:304: a party member handed to the computer (not an NPC) casts only while Alt-M's toggle is on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheComputerCastsForAPartyMemberOnlyWithMagicOn(bool magicOn)
    {
        var mage = Mage("Ann", 15);
        mage.QuickFight = true;
        var session = Session([mage, Fighter("Ben", 60)], [Monster("orc", 250, damage: 1)], 1, new(0, 0, 0, 0, 50, 0));
        session.Magic.IsOn = magicOn;

        var turns = 0;
        while (!mage.MemorizedSpells[0].Pending && session.Step())
        {
            Assert.True(++turns < 2000, "The fight does not end.");
        }

        Assert.Equal(magicOn, mage.MemorizedSpells[0].Pending);
    }

    // OVL13.PAS:CastCombatSpell through the Cast command: the aim is asked for, and the cast ends the turn.
    [Fact]
    public void ThePlayerCastsAtTheirAim()
    {
        var mage = Mage("Ann", 19);
        var steps = new List<ModernGoldBox.Core.Combat.ManualActions<PoolCreature>.CastStatus>();
        IReadOnlyList<byte>? held = null;
        var turnOver = false;
        var player = new Player((creature, actions) =>
        {
            if (held is not null || creature.Member != mage)
            {
                actions.End(creature);
                return;
            }

            Assert.Contains((int)PoolCombatWord.Cast, actions.CommandChoices(creature));
            held = actions.CastableSpells(creature);
            steps.Add(actions.Cast(creature, held[0], []).Status);
            turnOver = actions.TurnOver;
        });
        var session = Session([mage], [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        for (var turn = 0; turn < 40 && held is null; turn++)
        {
            session.Step();
        }

        Assert.Equal([PoolSpellCaster.Spell(19)], held);
        // Shield is the caster's own: nothing is asked.
        Assert.Equal([ModernGoldBox.Core.Combat.ManualActions<PoolCreature>.CastStatus.Done], steps);
        Assert.True(turnOver);
        Assert.NotNull(PoolOfRadiance.Core.Combat.PoolEffectEngine.Affect(session.Fight.Creatures[0], 0x11));
        Assert.True(mage.MemorizedSpells[0].Pending);
    }

    // The mage casts the spell at the orc, on a later turn too when it takes time, and the session is returned.
    private static PoolFightSession CastAtTheOrc(PoolCharacter mage, PoolCharacter orc)
    {
        var begun = false;
        var done = false;
        PoolFightSession? session = null;
        var player = new Player((creature, actions) =>
        {
            if (done || creature.Member != mage)
            {
                actions.End(creature);
                return;
            }

            var foe = session!.Fight.Creatures.Single(other => other.Member == orc);
            var answer = new ModernGoldBox.Core.Combat.ManualActions<PoolCreature>.CastAnswer(
                new AimResult<PoolCreature>(foe, foe.X, foe.Y), false);
            var spell = begun ? (byte)0 : actions.CastableSpells(creature)[0];
            Assert.Equal(
                ModernGoldBox.Core.Combat.ManualActions<PoolCreature>.CastStatus.Done,
                actions.Cast(creature, spell, [answer]).Status);
            begun = true;
            done = creature.SpellCast == 0;
        });
        session = Session([mage], [orc], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;
        for (var turn = 0; turn < 40 && !done; turn++)
        {
            session.Step();
        }

        Assert.True(done);
        return session;
    }

    // Cursed, so the computer cannot put it away for a better weapon (every item of these tests' table is one).
    private static Item Wand(byte spell, byte charges) =>
        new("wand", 1, [0, 0, 0], 0, 0, true, 0, true, 1, 0, 0, charges, spell, 0, null);

    // OVL09.PAS:205-260, UseMagicItem: the computer uses a readied item's spell, which costs a charge.
    [Fact]
    public void TheComputerUsesItsItems()
    {
        var fighter = Fighter("Ann", 60);
        fighter.QuickFight = true;
        fighter.Items.Add(Wand(15, 9));
        var orc = Monster("orc", 60);
        var session = Session([fighter], [orc], 1, new(0, 0, 0, 0, 50, 0));

        var turns = 0;
        while (fighter.Items[0].Charges == 9 && session.Step())
        {
            Assert.True(++turns < 2000, "The item is never used.");
        }

        Assert.Equal(8, fighter.Items[0].Charges);
        var cues = session.TakeCues();
        Assert.Contains(cues, cue => cue.Text == "uses an item");
        Assert.DoesNotContain(cues, cue => cue.Text == "Casts a Spell");
    }

    // OVL19.PAS:738-830, UseItem in a fight: the spell goes out, the turn ends and the last charge takes the item.
    [Fact]
    public void ThePlayerUsesAnItem()
    {
        var fighter = Fighter("Ann", 60);
        fighter.Items.Add(Wand(19, 1));
        var used = false;
        var turnOver = false;
        var player = new Player((creature, actions) =>
        {
            if (used)
            {
                actions.End(creature);
                return;
            }

            Assert.True(actions.MayUseItems(creature));
            var spells = actions.ItemSpells(creature, 0);
            Assert.Equal([PoolSpellCaster.Spell(19)], spells);
            actions.UseItem(creature, 0, spells[0], []);
            (used, turnOver) = (true, actions.TurnOver);
        });
        var session = Session([fighter], [Monster("orc", 60)], 1, new(0, 0, 0, 0, 50, 0));
        session.Manual = player;

        for (var turn = 0; turn < 40 && !used; turn++)
        {
            session.Step();
        }

        Assert.True(turnOver);
        Assert.Empty(fighter.Items);
        Assert.NotNull(PoolEffectEngine.Affect(session.Fight.Creatures[0], 0x11));
    }

    // OVL22.PAS, CastStinkingCloud and ApplyCloudTile: the cloud paints its cells, those inside cough or choke, and
    // the caster's effect clears it when it ends.
    [Fact]
    public void AStinkingCloudCatchesThoseInsideAndClears()
    {
        var mage = Mage("Ann", 34);
        var orc = Monster("orc", 60);

        var session = CastAtTheOrc(mage, orc);

        var cloud = Assert.Single(session.Fight.Clouds);
        Assert.Equal((byte)30, session.Fight.Map.GetArenaContents(cloud.X, cloud.Y).Terrain);
        var foe = session.Fight.Creatures.Single(other => other.Member == orc);
        Assert.True(PoolEffectEngine.Affect(foe, 0x1E) is not null || PoolEffectEngine.Affect(foe, 0x1F) is not null);

        // Five rounds later the caster's effect has run out.
        var rounds = session.Fight.RoundsPassed;
        for (var turn = 0; turn < 200 && session.Fight.RoundsPassed < rounds + 7; turn++)
        {
            session.Step();
        }

        Assert.Empty(session.Fight.Clouds);
    }

    // OVL22.PAS, CastLightningBolt: a die a level, to the one aimed at.
    [Fact]
    public void ALightningBoltStrikesTheAimedCell()
    {
        var mage = Mage("Ann", 51);
        var orc = Monster("orc", 60);

        var session = CastAtTheOrc(mage, orc);

        Assert.True(orc.CurrentHitPoints < 60);
        // OVL22.PAS:575 and 1693: the cast's picture (slot 18) flies to the aim, then the beam's (slot 19) goes on.
        var flown = session.TakeFlights().Select(flight => flight.Frames[0].Cell).Distinct().ToList();
        Assert.Contains((byte)18, flown);
        Assert.Contains((byte)19, flown);
    }

    // OVL22.PAS:1880-1896, CastMonsterBeam: 1d6 + 20 on the aimed cell, and a beam of 20 going on; a save halves.
    // OVL10.PAS:989-995: hook 8 runs for everyone placed. Affect $38 gives $19 (OVL12.PAS, hook 8).
    [Fact]
    public void AnEffectActsAsTheFightStarts()
    {
        var orc = Monster("orc", 60);
        orc.Effects.Add(new Effect(PoolEffectTables.Id(0x38), 0, 0, 0));
        var session = Session([Fighter("Bob", 60)], [orc], 1, new(0, 0, 0, 0, 50, 0));

        session.Step();

        Assert.Contains(orc.Effects, effect => effect.Id == PoolEffectTables.Id(0x19));
    }

    [Fact]
    public void AMonstersBeamStrikesTheAimedCell()
    {
        var mage = Mage("Ann", 60);
        var orc = Monster("orc", 60);

        CastAtTheOrc(mage, orc);

        Assert.True(orc.CurrentHitPoints <= 50);
    }

    // OVL09.PAS:340-388, CanAffordStep: two half-moves pay for a straight step over open ground (cost 1), not a diagonal
    // one; the Krynn rule would refuse both.
    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    [InlineData(3, true, true)]
    public void TheComputerSpendsItsLastMovesOnAStep(byte movesLeft, bool straight, bool diagonal)
    {
        var random = new Seeded(1);
        var map = new Map();
        var member = Fighter("Ann", 20);
        var battle = PoolBattleSetup.Create(
            [member], [Monster("orc", 20)], PoolDungeonArena.Build(map, 8, 8, 0, random),
            new(GridDirection.North, 1, Map: map, PartyX: 8, PartyY: 8), 50, Items);
        var fight = new PoolFight(battle, [member]);
        var services = new PoolFightServices(fight, new(0, 0, 0, 0, 50, 0), Items, random);
        var creature = fight.Creatures[0];
        creature.AiStance = 1;
        creature.Movement = movesLeft;
        bool Open(int direction) => services.Probe(creature, direction) is { Terrain: > 0, CreatureIndex: 0 } probe &&
            fight.Arena.Policy.GetTerrain(probe.Terrain).MovementCost == 1;
        var side = Enumerable.Range(0, 4).Select(i => i * 2).First(Open);
        var corner = Enumerable.Range(0, 4).Select(i => (i * 2) + 1).First(Open);

        // The first column of the first stance turns by nothing.
        Assert.Equal(straight, services.Computer.AiCanStep(creature, 0, side, out _));
        Assert.Equal(diagonal, services.Computer.AiCanStep(creature, 0, corner, out _));
    }

    // OVL24.PAS:521-522 (DropCombatant) takes the death affects ($0B charm among them) off one who gets away;
    // OVL24.PAS:546-552 takes $4A and $4B off at a morale check.
    [Fact]
    public void GettingAwayAndCheckingMoraleTakeAffectsOff()
    {
        var random = new Seeded(1);
        var member = Fighter("Ann", 20);
        var map = new Map();
        var battle = PoolBattleSetup.Create(
            [member], [Monster("orc", 20)], PoolDungeonArena.Build(map, 8, 8, 0, random),
            new(GridDirection.North, 1, Map: map, PartyX: 8, PartyY: 8), 50, Items);
        var fight = new PoolFight(battle, [member]);
        var services = new PoolFightServices(fight, new(0, 0, 0, 0, 50, 0), Items, random);
        var (first, second) = (fight.Creatures[0], fight.Creatures[1]);
        foreach (var number in new byte[] { 0x0B, 0x4A, 0x4B })
        {
            first.Member.Effects.Add(new(PoolEffectTables.Id(number), 10, 0, 0));
            second.Member.Effects.Add(new(PoolEffectTables.Id(number), 10, 0, 0));
        }

        services.RemoveAiEffects(first);
        services.Surrender(second, CreatureStatus.Running);

        Assert.Equal([PoolEffectTables.Id(0x0B)], first.Member.Effects.Select(effect => effect.Id));
        Assert.Empty(second.Member.Effects);
    }

    // OVL13.PAS:413-493, PartingShots: an adjacent enemy left behind strikes; not one with affect $4A or $4B, but a
    // panicked one does.
    [Theory]
    [InlineData(0, false, true)]
    [InlineData(0, true, true)]
    [InlineData(0x4A, false, false)]
    [InlineData(0x4B, false, false)]
    public void WhoStrikesAtOneWalkingAway(byte affect, bool panicked, bool struck)
    {
        var random = new Seeded(1);
        var member = Fighter("Ann", 200);
        var map = new Map();
        var battle = PoolBattleSetup.Create(
            [member], [Monster("orc", 20, toHit: 200)], PoolDungeonArena.Build(map, 8, 8, 0, random),
            new(GridDirection.North, 1, Map: map, PartyX: 8, PartyY: 8), 50, Items);
        var fight = new PoolFight(battle, [member]);
        var services = new PoolFightServices(fight, new(0, 0, 0, 0, 50, 0), Items, random);
        var (hero, orc) = (fight.Creatures[0], fight.Creatures[1]);
        (orc.X, orc.Y, orc.Initiative, orc.Panicked) = (hero.X + 1, hero.Y, 5, panicked);
        if (affect != 0)
        {
            orc.Member.Effects.Add(new(PoolEffectTables.Id(affect), 10, 0, 0));
        }

        // West, away from the orc.
        services.Reactions.AttacksOfOpportunity(hero, 6);

        Assert.Equal(struck, orc.Attacked);
    }

    // OVL13.PAS:291-297: a hit on a caster says "lost a spell", drops the spell and leaves the turn to come.
    [Fact]
    public void AHitCasterLosesTheSpellButNotTheTurn()
    {
        var random = new Seeded(1);
        var mage = Mage("Ann", 15);
        var map = new Map();
        var battle = PoolBattleSetup.Create(
            [mage], [Monster("orc", 20)], PoolDungeonArena.Build(map, 8, 8, 0, random),
            new(GridDirection.North, 1, Map: map, PartyX: 8, PartyY: 8), 50, Items);
        var fight = new PoolFight(battle, [mage]);
        var services = new PoolFightServices(fight, new(0, 0, 0, 0, 50, 0), Items, random);
        var (caster, orc) = (fight.Creatures[0], fight.Creatures[1]);
        (caster.SpellCast, caster.Initiative) = (PoolSpellCaster.Spell(15), 5);

        services.Attacks.ProcessAttackResult(orc, caster, 0, 3, 3, true);

        Assert.Contains(services.Cues.Cues, cue => cue.Text == "lost a spell");
        // D1: a spent slot waits for the next rest.
        Assert.True(mage.MemorizedSpells[0].Pending);
        Assert.Equal((0, 5), (caster.SpellCast, caster.Initiative));
    }

    private static PoolFightSession Play(PoolCharacter[] party, PoolCharacter[] monsters, int seed)
    {
        var session = Session(party, monsters, seed, new(0, 0, 0, 0, 50, 0));
        var turns = 0;
        while (session.Step())
        {
            Assert.True(++turns < 2000, "The fight does not end.");
        }

        return session;
    }

    private static PoolFightSession Session(
        PoolCharacter[] party, PoolCharacter[] monsters, int seed, PoolFightSettings settings)
    {
        var random = new Seeded(seed);
        var arena = PoolDungeonArena.Build(new Map(), 8, 8, 0, random);
        var battle = PoolBattleSetup.Create(
            party, monsters, arena, new(GridDirection.North, 1, Map: new Map(), PartyX: 8, PartyY: 8), 50, Items);
        return new(battle, party, settings, Items, random);
    }

    // To-hit and armor class are kept as 60 less the value shown.
    private static PoolCharacter Fighter(string name, byte hitPoints, byte toHit = 40, byte damage = 6)
    {
        var character = new PoolCharacter
        {
            Name = name,
            Race = Race.Human,
            CombatSize = 1,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            ToHit = toHit,
            BaseArmorClass = 50,
            BaseDamageSides = damage,
            Attacks = 2,
            Movement = 12,
            UsesStrength = false,
        };
        character.Abilities.AsSpan().Fill(10);
        return character;
    }

    private static PoolCharacter Monster(string name, byte hitPoints, byte toHit = 40, byte damage = 6)
    {
        var monster = Fighter(name, hitPoints, toHit, damage);
        monster.Race = Race.Monster;
        monster.Side = 1;
        return monster;
    }
}
