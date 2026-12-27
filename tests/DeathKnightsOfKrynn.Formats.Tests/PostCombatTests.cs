using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from postcbt.pas (DKK): DetermineLootExp 43, AwardExperience 103, DetermineCombatResults 140, LootTakeItemMenu 320;
// gdconsts.pas:1553 clearEffects.
public sealed class PostCombatTests
{
    private static RoundCreature Member(CharacterClass cls = CharacterClass.Fighter, int strength = 10)
    {
        var member = ResistanceEffectTests.Creature(0, 5);
        member.Character = member.Character.With(_w => {
            _w.Status = CreatureStatus.Okay;
            _w.Enabled = true;
            _w.Progression = member.Character.Progression.With(_w => { _w.Experience = 0; });
         });
        return member;
    }

    private static RoundCreature Monster(CreatureStatus status, ushort award = 0, byte rolled = 0, byte baseMax = 0, params Item[] items)
    {
        var monster = ResistanceEffectTests.Creature(1, 9, Race.Monster, 3, items);
        monster.Character = monster.Character.With(_w => {
            _w.Status = status;
            _w.Enabled = status == CreatureStatus.Okay;
            _w.Money = new Money(0, 0, 0);
            _w.Progression = monster.Character.Progression.With(_w => { _w.ExperienceAward = award; });
            _w.HitPoints = monster.Character.HitPoints.With(_w => { _w.Rolled = rolled; _w.BaseMaximum = baseMax; });
         });
        return monster;
    }

    private static (PostCombat Post, PostCombatState State, List<RoundCreature> Removed) Setup(params RoundCreature[] creatures)
    {
        var engine = ResistanceEffectTests.Engine(false, 3, creatures);
        var state = new PostCombatState { PartySize = creatures.Count(c => c.Character.Combat.Side == 0) };
        var removed = new List<RoundCreature>();
        return (new PostCombat(engine, state, creatures, c => c.Character.Combat.Side == 1, removed.Add), state, removed);
    }

    private static RoundCreature WithClass(RoundCreature creature, CharacterClass cls, params (int Ability, byte Value)[] abilities)
    {
        var scores = creature.Character.Abilities.ToArray();
        foreach (var (ability, value) in abilities)
        {
            scores[ability] = new AbilityScore(value, value);
        }

        creature.Character = creature.Character.With(_w => {
            _w.Identity = creature.Character.Identity.With(_w => { _w.CharacterClass = cls; });
            _w.Abilities = scores;
         });
        return creature;
    }

    [Fact]
    public void ADuelGivesTheCurrentCharactersHighestLevelTimesOneHundred()
    {
        var duelist = Member();
        duelist.Character = duelist.Character.With(_w => { _w.Progression = duelist.Character.Progression.With(_w => { _w.HighestLevel = 6; }); });
        var (post, state, _) = Setup(duelist);
        state.Duel = true;
        Assert.Equal(600, post.DetermineLootExp(duelist));
    }

    [Fact]
    public void DownedMonstersAddTheirAwardAndHitDiceTimesHitPointsDividedByThePartySize()
    {
        var party = Member();
        var other = Member();
        var dead = Monster(CreatureStatus.Dead, award: 100, rolled: 2, baseMax: 10); // 100 + 20
        var gone = Monster(CreatureStatus.Gone, award: 40, rolled: 1, baseMax: 5); // 45
        var fighting = Monster(CreatureStatus.Okay, award: 999);
        var ran = Monster(CreatureStatus.Running, award: 999);
        var (post, state, _) = Setup(party, other, dead, gone, fighting, ran);
        Assert.Equal((120 + 45) / 2, post.DetermineLootExp(party));
        Assert.True(state.MonstersKilled);
    }

    [Fact]
    public void PooledMoneyAndPlusItemsAddToTheTotal()
    {
        var party = Member();
        var sword = ResistanceEffectTests.Held(3, plus: 2);
        var dead = Monster(CreatureStatus.Dead, 0, 0, 0, sword);
        dead.Character = dead.Character.With(_w => { _w.Money = new Money(10, 2, 1); });
        var (post, state, _) = Setup(party, dead);
        // steel 10 x 2, gems 2 x 250, jewelry 1 x 2200, one +2 item x 400 each plus; one party member.
        Assert.Equal(20 + 500 + 2200 + 800, post.DetermineLootExp(party));
        Assert.Equal([10L, 2L, 1L], state.PooledMoney);
        var item = Assert.Single(state.Treasure.Items);
        Assert.False(item.Equipped);
    }

    [Fact]
    public void NoCombatItemsKeepsTheMonstersItemsOut()
    {
        var party = Member();
        var dead = Monster(CreatureStatus.Dead, 0, 0, 0, ResistanceEffectTests.Held(3, plus: 1));
        var (post, state, _) = Setup(party, dead);
        state.NoCombatItems = true;
        Assert.Equal(0, post.DetermineLootExp(party));
        Assert.Empty(state.Treasure.Items);
    }

    [Fact]
    public void ANewItemGoesAtTheHeadOfThePile()
    {
        var party = Member();
        var first = Monster(CreatureStatus.Dead, 0, 0, 0, ResistanceEffectTests.Held(3));
        var second = Monster(CreatureStatus.Dead, 0, 0, 0, ResistanceEffectTests.Held(4));
        var (post, state, _) = Setup(party, first, second);
        post.DetermineLootExp(party);
        Assert.Equal([(byte)4, (byte)3], state.Treasure.Items.Select(i => i.Type).ToArray());
    }

    [Fact]
    public void NobodyLeftToShareWithGivesNothing()
    {
        var party = Member();
        party.Character = party.Character.With(_w => { _w.Enabled = false; });
        var dead = Monster(CreatureStatus.Dead, 100, 0, 0);
        var (post, state, _) = Setup(party, dead);
        state.NonAnimCount = 1;
        Assert.Equal(0, post.DetermineLootExp(party));
    }

    [Theory]
    [InlineData(CharacterClass.Cleric, 2, 15, 110)]
    [InlineData(CharacterClass.Cleric, 2, 14, 100)]
    [InlineData(CharacterClass.Fighter, 0, 16, 110)]
    [InlineData(CharacterClass.Fighter, 0, 15, 100)]
    [InlineData(CharacterClass.Mage, 1, 16, 110)]
    [InlineData(CharacterClass.Thief, 3, 16, 110)]
    [InlineData(CharacterClass.Knight, 0, 18, 100)]
    public void ASingleClassCharacterWithAHighPrimeRequisiteGetsTenPercentMore(CharacterClass cls, int ability, byte value, int expected)
    {
        var member = WithClass(Member(), cls, (ability, value));
        var (post, _, _) = Setup(member);
        post.AwardExperience(100);
        Assert.Equal(expected, member.Character.Progression.Experience);
    }

    [Fact]
    public void APaladinNeedsStrengthAndWisdomAndARangerAlsoIntelligence()
    {
        var paladin = WithClass(Member(), CharacterClass.Paladin, (0, 16), (2, 15));
        var ranger = WithClass(Member(), CharacterClass.Ranger, (0, 16), (1, 16), (2, 16));
        var (post, _, _) = Setup(paladin, ranger);
        post.AwardExperience(100);
        Assert.Equal(100, paladin.Character.Progression.Experience);
        Assert.Equal(110, ranger.Character.Progression.Experience);
    }

    [Fact]
    public void MultiClassCharactersGetAHalfOrAThird()
    {
        var two = WithClass(Member(), CharacterClass.ClericFighter);
        var three = WithClass(Member(), CharacterClass.FighterMageThief);
        var mageThief = WithClass(Member(), CharacterClass.MageThief);
        var (post, _, _) = Setup(two, three, mageThief);
        post.AwardExperience(100);
        Assert.Equal(50, two.Character.Progression.Experience);
        Assert.Equal(33, three.Character.Progression.Experience);
        Assert.Equal(50, mageThief.Character.Progression.Experience);
    }

    [Fact]
    public void AnAnimatedOrDownedMemberAndAMirrorDuelGetNothing()
    {
        var animated = WithClass(Member(), CharacterClass.Fighter);
        animated.Character = animated.Character.With(_w => { _w.Status = CreatureStatus.Animated; });
        var down = WithClass(Member(), CharacterClass.Fighter);
        down.Character = down.Character.With(_w => { _w.Enabled = false; });
        var (post, state, _) = Setup(animated, down);
        post.AwardExperience(100);
        Assert.Equal(0, animated.Character.Progression.Experience);
        Assert.Equal(0, down.Character.Progression.Experience);
        var ok = WithClass(Member(), CharacterClass.Fighter);
        var (post2, state2, _) = Setup(ok);
        state2.MirrorDuel = true;
        post2.AwardExperience(100);
        Assert.Equal(0, ok.Character.Progression.Experience);
    }

    [Fact]
    public void AWinAwardsExperienceAndSettlesTheParty()
    {
        var standing = WithClass(Member(), CharacterClass.Fighter);
        var hurt = Member();
        hurt.Character = hurt.Character.With(_w => { _w.Status = CreatureStatus.Unconscious; _w.Enabled = false; _w.HitPoints = hurt.Character.HitPoints.With(_w => { _w.Current = 4; }); });
        var dying = Member();
        dying.Character = dying.Character.With(_w => { _w.Status = CreatureStatus.Dying; _w.Enabled = false; _w.HitPoints = dying.Character.HitPoints.With(_w => { _w.Current = 0; }); });
        var dead = Monster(CreatureStatus.Dead, award: 90);
        var (post, state, removed) = Setup(standing, hurt, dying, dead);
        EffectEngine.AddEffect(standing, 3, 60, 0, false); // a cleared effect
        state.PartySize = 3;
        post.DetermineCombatResults(standing);
        Assert.True(state.CombatWon);
        Assert.False(state.PartyDefeated);
        Assert.False(state.PartyFled);
        Assert.Empty(standing.Character.Effects);
        Assert.Equal(CreatureStatus.Okay, hurt.Character.Status);
        Assert.True(hurt.Character.Enabled);
        Assert.Equal(CreatureStatus.Unconscious, dying.Character.Status); // no revive: a dying member passes out
        Assert.Equal(2, state.NonAnimCount); // hurt and dying were not enabled at the count
        Assert.Equal(90 / 1, state.ExperienceShare); // party size 3 less the 2 out of the fight
        Assert.Equal(90, standing.Character.Progression.Experience);
        Assert.Empty(removed);
    }

    [Fact]
    public void TheReviveFlagBringsTheDyingAndTheHitlessBackAtOneHitPoint()
    {
        var standing = Member();
        var dying = Member();
        dying.Character = dying.Character.With(_w => { _w.Status = CreatureStatus.Dying; _w.Enabled = false; _w.HitPoints = dying.Character.HitPoints.With(_w => { _w.Current = 0; }); });
        var out0 = Member();
        out0.Character = out0.Character.With(_w => { _w.Status = CreatureStatus.Unconscious; _w.Enabled = false; _w.HitPoints = out0.Character.HitPoints.With(_w => { _w.Current = 0; }); });
        var (post, state, _) = Setup(standing, dying, out0, Monster(CreatureStatus.Dead));
        state.Revive = true;
        post.DetermineCombatResults(standing);
        foreach (var member in new[] { dying, out0 })
        {
            Assert.Equal(CreatureStatus.Okay, member.Character.Status);
            Assert.True(member.Character.Enabled);
            Assert.Equal(1, member.Character.HitPoints.Current);
        }
    }

    [Fact]
    public void ADefeatedPartyIsRemovedWholeAndThePartySizeZeroed()
    {
        var a = Member();
        a.Character = a.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Enabled = false; });
        var b = Member();
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Enabled = false; });
        var foe = Monster(CreatureStatus.Okay);
        var (post, state, removed) = Setup(a, b, foe);
        post.DetermineCombatResults(a);
        Assert.True(state.PartyDefeated);
        Assert.False(state.CombatWon);
        Assert.Equal([a, b], removed);
        Assert.Equal(0, state.PartySize);
    }

    [Fact]
    public void AFledPartyKeepsOnlyTheRunnersAndRemovesTheRest()
    {
        var runner = Member();
        runner.Character = runner.Character.With(_w => { _w.Status = CreatureStatus.Running; _w.Enabled = false; });
        var left = Member();
        left.Character = left.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Enabled = false; });
        var foe = Monster(CreatureStatus.Okay);
        var (post, state, removed) = Setup(runner, left, foe);
        post.DetermineCombatResults(runner);
        Assert.True(state.PartyFled);
        Assert.False(state.PartyDefeated);
        Assert.Equal(0x81, state.CombatResult);
        Assert.Equal(CreatureStatus.Okay, runner.Character.Status);
        Assert.Equal([left], removed);
    }

    [Fact]
    public void ADuelInADemoOnlySettlesTheWinnersAndTheDying()
    {
        var winner = WithClass(Member(), CharacterClass.Fighter);
        var dying = Member();
        dying.Character = dying.Character.With(_w => { _w.Status = CreatureStatus.Dying; _w.Enabled = false; });
        var foe = Monster(CreatureStatus.Dead);
        var (post, state, removed) = Setup(winner, dying, foe);
        state.Duel = true;
        state.DemoMode = true;
        winner.Character = winner.Character.With(_w => { _w.Progression = winner.Character.Progression.With(_w => { _w.HighestLevel = 2; }); });
        post.DetermineCombatResults(winner);
        Assert.True(state.CombatWon);
        Assert.Equal(200, winner.Character.Progression.Experience);
        Assert.Equal(CreatureStatus.Unconscious, dying.Character.Status);
        Assert.Empty(removed);
    }

    [Fact]
    public void TheTreasurePileGivesUpAnItemOnceTaken()
    {
        var dead = Monster(CreatureStatus.Dead, 0, 0, 0, ResistanceEffectTests.Held(3), ResistanceEffectTests.Held(4));
        var (post, state, _) = Setup(Member(), dead);
        post.DetermineLootExp(Member());
        var menu = post.TakeMenuItems;
        var picked = menu[0];
        Assert.True(state.Treasure.Take(picked));
        Assert.Single(state.Treasure.Items);
        Assert.False(state.Treasure.Take(picked));
    }
}
