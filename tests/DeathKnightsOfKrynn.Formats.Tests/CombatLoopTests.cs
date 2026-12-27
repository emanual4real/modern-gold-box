using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combat.pas (DKK): CombatMain 98-136, CreatureAction 239-266, EndOfRound 417-449 and
// CombatDoneCleanup 43-70.
public sealed class CombatLoopTests
{
    private sealed class Services : ICombatLoopServices
    {
        public List<string> Log { get; } = [];
        public Action<RoundCreature>? OnAct { get; set; }
        public Queue<bool> Continue { get; } = new();
        public int Rounds;

        public bool InStinkingCloud(RoundCreature creature) => false;
        public void RecalcAttacksLeft(RoundCreature creature) { }
        public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => rate;
        public byte RecalcMovement(RoundCreature creature) => 12;
        public void PrepareFight() => Log.Add("prepare");
        public void RecalcStats(RoundCreature creature) => Log.Add("recalc");
        public void AfterTurn() => Log.Add("after-turn");
        public void TriggerEffects(RoundCreature creature, int condition) => Log.Add($"fx{condition}");
        public void BeginTurn(RoundCreature creature) => Log.Add("begin-turn");
        public void Act(RoundCreature creature) { Log.Add("act"); OnAct?.Invoke(creature); }
        public void AdvanceRound() { Rounds++; Log.Add("advance"); }
        public void CountDownAreaEffects() => Log.Add("area");
        public void UpdateHostileHpPercent() => Log.Add("hp");
        public void ConsiderTerrainEffects(RoundCreature creature) => Log.Add("terrain");
        public bool BandageDying() => false;
        public void CenterView() => Log.Add("center");
        public bool AskContinueBattle() { Log.Add("ask"); return Continue.Count > 0 && Continue.Dequeue(); }
        public void RemoveEffectsAtZeroHitPoints(RoundCreature creature) => Log.Add("hp0");
        public void FinishCleanup() => Log.Add("cleanup");
        public void AgingDeaths() => Log.Add("aging");
    }

    private static RoundCreature Creature(sbyte side, byte dexterity = 10)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[(int)AbilityIndex.Dexterity] = new(dexterity, dexterity);
        return new(character.With(_w => {
            _w.Enabled = true;
            _w.Abilities = abilities;
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }));
    }

    private static CombatState State(int roundLimit = 15) =>
        new(new CombatArena(new byte[CombatArena.Width * CombatArena.Height]), [], [], [], [])
        {
            RoundLimit = roundLimit,
        };

    private static CombatLoop Loop(RoundCreature[] creatures, Services services, CombatState? state = null, bool demo = false) =>
        new(creatures, state ?? State(), services, new CombatRollsTests.Scripted([3]), demo);

    private static void Disable(RoundCreature creature) =>
        creature.Character = creature.Character.With(_w => { _w.Enabled = false; });

    // Lines 105-106: a side that starts empty ends the fight before any round.
    [Fact]
    public void ASideThatStartsEmptyPlaysNoRound()
    {
        var services = new Services();
        Loop([Creature(0)], services).Run();

        Assert.Equal(["prepare", "recalc", "fx8", "fx22", "hp", "fx24", "hp0", "cleanup"], services.Log);
    }

    // Lines 107-110 and 125: the start effects fire once for each creature, before the first round.
    [Fact]
    public void TheStartEffectsFireForEachCreature()
    {
        var services = new Services();
        Loop([Creature(0), Creature(1)], services, State(roundLimit: 0)).Run();

        Assert.Equal(2, services.Log.Count(l => l == "fx24"));
        Assert.True(services.Log.IndexOf("advance") > services.Log.LastIndexOf("fx24"));
    }

    // combatst.pas (DKK) 490 and 856-862: every creature's statistics, then conditions 8 and 22 for each, then the monsters' hit points.
    [Fact]
    public void TheFightStartsWithTheStatisticsAndTheStartEffects()
    {
        var services = new Services();
        Loop([Creature(0), Creature(1)], services, State(roundLimit: 0)).Run();

        Assert.Equal(
            ["prepare", "recalc", "recalc", "fx8", "fx22", "fx8", "fx22", "hp", "fx24", "fx24"],
            services.Log.Take(10));
    }

    // combat.pas (CoK) CombatMain: ProcessExplodingCreatures follows every creature's turn, also one that could not act.
    [Fact]
    public void EveryTurnIsFollowedByTheGamesAfterTurnStep()
    {
        var services = new Services();
        Loop([Creature(0), Creature(1)], services, State(roundLimit: 1)).Run();

        Assert.Equal(2, services.Log.Count(l => l == "after-turn"));
    }

    // Lines 112-133: a round sets up, orders, acts and ends; the limit ends the fight at the end of that round.
    [Fact]
    public void TheRoundLimitEndsTheFight()
    {
        var services = new Services();
        var state = State(roundLimit: 2);
        Loop([Creature(0), Creature(1)], services, state).Run();

        Assert.Equal(2, state.RoundNumber);
        Assert.Equal(2, services.Rounds);
        Assert.Equal(4, services.Log.Count(l => l == "act")); // two creatures, two rounds
    }

    // cbtacts.pas:CastSpellCombat (1223-1235): a slow spell moves the caster behind everyone with a higher initiative, and the creature that
    // moves up acts next, so the caster acts again later in the same round.
    [Fact]
    public void ASlowSpellMovesTheCasterLaterInTheRound()
    {
        var services = new Services();
        var first = Creature(0, dexterity: 18);
        var second = Creature(1, dexterity: 14);
        var third = Creature(0, dexterity: 10);
        var acted = new List<RoundCreature>();
        var delayed = false;
        var loop = Loop([first, second, third], services, State(roundLimit: 1));
        services.OnAct = creature =>
        {
            acted.Add(creature);
            if (!delayed && ReferenceEquals(creature, first))
            {
                delayed = true;
                first.Initiative = 1;
                loop.DelayTurn(first);
            }
        };
        loop.Run();

        Assert.Equal(4, acted.Count);
        Assert.Same(first, acted[0]);
        Assert.Same(first, acted[3]);
        Assert.Equal([second, third], acted.Skip(1).Take(2).ToArray());
    }

    // Lines 120-127: the turn ends the fight when a side is empty; the remaining creatures do not act.
    [Fact]
    public void ASideEmptiedMidRoundStopsTheTurns()
    {
        var services = new Services();
        var party = Creature(0, dexterity: 18);
        var foe = Creature(1, dexterity: 3);
        services.OnAct = creature => { if (creature == party) Disable(foe); };
        Loop([party, foe], services).Run();

        Assert.Equal(1, services.Log.Count(l => l == "act"));
        Assert.Equal(1, services.Rounds);
    }

    // Lines 444-447: a won fight asks to continue; yes plays another round, and the loop keeps going afterwards
    // because "finished" stays set (lines 118-127).
    [Fact]
    public void AWonFightAsksWhetherToContinue()
    {
        var services = new Services();
        services.Continue.Enqueue(true);
        var party = Creature(0);
        var foe = Creature(1);
        services.OnAct = creature => { if (creature == party) Disable(foe); };
        var state = State();
        Loop([party, foe], services, state).Run();

        Assert.Equal(2, services.Log.Count(l => l == "ask"));
        Assert.Equal(2, state.RoundNumber);
    }

    // Line 444: the demonstration never asks.
    [Fact]
    public void ADemoNeverAsks()
    {
        var services = new Services();
        var party = Creature(0);
        var foe = Creature(1);
        services.OnAct = creature => { if (creature == party) Disable(foe); };
        Loop([party, foe], services, demo: true).Run();

        Assert.DoesNotContain("ask", services.Log);
    }

    // Lines 429-434: a dying creature dies when its dying turns pass 9.
    [Fact]
    public void ADyingCreatureDiesAfterTenRounds()
    {
        var services = new Services();
        var dying = Creature(0);
        dying.Character = dying.Character.With(_w => { _w.Status = CreatureStatus.Dying; });
        Loop([dying, Creature(0), Creature(1)], services, State(roundLimit: 15)).Run();

        Assert.Equal(CreatureStatus.Dead, dying.Character.Status);
        Assert.Equal(10, dying.DyingTurns);
    }

    // Lines 244-261: a creature with no initiative does not take its turn.
    [Fact]
    public void ACreatureWithoutInitiativeDoesNotAct()
    {
        var services = new Services();
        var idle = Creature(0);
        idle.Character = idle.Character.With(_w => { _w.Enabled = false; });
        Loop([idle, Creature(0), Creature(1)], services, State(roundLimit: 1)).Run();

        Assert.Equal(2, services.Log.Count(l => l == "act"));
        Assert.Equal(0, idle.Initiative);
    }

    // Line 111: the surprise is spent after the first round's setup.
    [Fact]
    public void TheSurpriseIsClearedAfterTheFirstRound()
    {
        var loop = Loop([Creature(0), Creature(1)], new Services(), State(roundLimit: 1));
        loop.SurpriseMask = 1;
        loop.Run();

        Assert.Equal(0, loop.SurpriseMask);
    }

    // Lines 51-59: a charmed member that is okay runs while more than one monster stands.
    [Theory]
    [InlineData(2, CreatureStatus.Running)]
    [InlineData(1, CreatureStatus.Okay)]
    public void ACharmedMemberRunsFromManyMonsters(int monsters, CreatureStatus expected)
    {
        var charmed = Creature(0);
        charmed.Character = charmed.Character.With(_w => { _w.Effects = [new Effect((byte)EffectKind.Charm, 10, 0, 0)]; });
        var foes = Enumerable.Range(0, monsters).Select(_ => Creature(1)).ToArray();
        Loop([charmed, .. foes], new Services(), State(roundLimit: 1)).Run();

        Assert.Equal(expected, charmed.Character.Status);
    }

    // Line 118: the aging deaths run after the fight only when aging is pending.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AgingDeathsRunOnlyWhenPending(bool pending)
    {
        var services = new Services();
        var loop = Loop([Creature(0), Creature(1)], services, State(roundLimit: 1));
        loop.AgePassPending = pending;
        loop.Run();

        Assert.Equal(pending, services.Log.Contains("aging"));
        Assert.True(!pending || services.Log.IndexOf("aging") < services.Log.IndexOf("cleanup"));
    }

    // effhndlr.pas:1057 and combat.pas:116, 182: a creature Haste aged brings on the aging deaths, once.
    [Fact]
    public void ACreatureHasteAgedBringsOnTheAgingDeaths()
    {
        var services = new Services();
        var aged = Creature(0);
        aged.Character.AgedSinceFight = true;
        Loop([aged, Creature(1)], services, State(roundLimit: 1)).Run();

        Assert.Contains("aging", services.Log);
        Assert.False(aged.Character.AgedSinceFight);
    }
}
