using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Effect expiry on the noncombat clock (gametime.pas:85-159
/// TimeOutEffects) for the removal handlers whose outer layer is combat
/// state, and KillCreature outside combat (fxengine.pas:245-262) with its
/// condition-13 triggers (fxengine.pas:437-441).
/// </summary>
public sealed class NoncombatEffectAgingTests
{
    // effhndlr.pas:835-843 EffCharm on removal: hostile from strength bit
    // $40; npc $B3 returns to 0 with quickFight 0. Nothing else is left
    // outside combat.
    [Fact]
    public void CharmExpiryRestoresTheCharacterAndCompletes()
    {
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.Runtime.QuickFight = 1;
        character.Runtime.Hostile = 1;
        character.AddEffect(new(KnownEffectIds.Charm, 1, 0x20, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(1);

        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
        Assert.Equal(0, character.Runtime.Hostile);
        Assert.Equal(0, character.Identity.Npc);
        Assert.Equal(0, character.Runtime.QuickFight);
    }

    // effhndlr.pas:916-922 (21), 734-740 and 1989-1995 (27, 31, 51-53,
    // 106), 1997-2019 (107), 2037-2046 (111): their combat half writes
    // through combatAddr^, which outside combat is nil or stale.
    [Theory]
    [InlineData(21)]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    [InlineData(107)]
    [InlineData(111)]
    public void CombatOnlyRemovalLayersCompleteOutsideCombat(byte id)
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(id), 1, 0, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(1);

        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(21)]
    [InlineData(27)]
    [InlineData(107)]
    [InlineData(111)]
    public void CombatOnlyRemovalLayersStillNeedTheCombatLayerInCombat(byte id)
    {
        Assert.True(EffectHandlerDispatcher.RemovalNeedsOuterLayer(new(id)));
        Assert.False(
            EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer(new(id)));
    }

    [Theory]
    [InlineData(23)]
    [InlineData(30)]
    [InlineData(60)]
    public void RemovalLayersWithNoncombatWorkStayFlagged(byte id) =>
        Assert.True(
            EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer(new(id)));

    // effhndlr.pas:1026-1031 EffCoughing: RecalcStats, then acCur[1] above
    // 52 drops by 2 (armor class below 8 rises by 2), and acCur[0] takes it.
    [Theory]
    [InlineData(4, 6)]
    [InlineData(7, 9)]
    [InlineData(8, 10)]
    [InlineData(10, 10)]
    public void CoughingExpiryRecalculatesThenWorsensArmorClass(
        int recalculated,
        int expected)
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Coughing, 1, 0, 1));
        var recalculations = 0;
        var session = new CampSession(new Party([character]))
        {
            StatsRecalculation = member =>
            {
                recalculations++;
                member.Runtime.RearArmorClass = recalculated;
                member.Runtime.FrontArmorClass = recalculated;
            },
        };

        var advance = session.AdvanceTime(1);

        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.False(expired.HandlerIncomplete);
        Assert.Equal(1, recalculations);
        Assert.Equal(expected, character.Runtime.RearArmorClass);
        Assert.Equal(expected, character.Runtime.FrontArmorClass);
        Assert.Empty(advance.Messages);
    }

    [Fact]
    public void CoughingExpiryWithoutAnItemCatalogIsIncomplete()
    {
        var character = CreateCharacter();
        character.Runtime.RearArmorClass = 5;
        character.AddEffect(new(KnownEffectIds.Coughing, 1, 0, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(1);

        Assert.True(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
        Assert.Equal(7, character.Runtime.RearArmorClass);
        Assert.Equal(7, character.Runtime.FrontArmorClass);
    }

    // fxengine.pas:254 RemoveEffectsHp0 removes 30 (gdconsts.pas:311),
    // whose handler recalculates and adjusts the armor class.
    [Fact]
    public void PoisonDeathRunsTheCoughRemovalWithTheItemCatalog()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.Coughing, 0, 0, 1));
        var recalculations = 0;
        var session = new CampSession(new Party([character]))
        {
            StatsRecalculation = member =>
            {
                recalculations++;
                member.Runtime.RearArmorClass = 3;
            },
        };

        var advance = session.AdvanceTime(10);

        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
        Assert.Equal(1, recalculations);
        Assert.Equal(5, character.Runtime.RearArmorClass);
        Assert.False(character.HasEffect(KnownEffectIds.Coughing));
    }

    // effhndlr.pas:860-873 EffReviveAsMad and fxengine.pas:1084-1104
    // ReviveDeadCreature, which IsValidCreatureLoc lets through outside
    // combat (cbtmap.pas:616). The effect 32 trigger that follows
    // (fxengine.pas:440) finds the creature Okay and does nothing.
    [Fact]
    public void PoisonDeathWithReviveAsMadRevivesTheMember()
    {
        var character = PoisonedToDie();
        character.Spells.SetMemorized(0, new SpellId(1));
        character.AddEffect(new(KnownEffectIds.ReviveAsMad, 0, 255, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(20, character.CurrentHitPoints);
        Assert.Equal(
            [
                new CreatureMessage(character.Identity.Id, "dies from poison", true),
                new CreatureMessage(character.Identity.Id, "goes mad!", true),
            ],
            advance.Messages);
        Assert.Equal(
            new[]
            {
                KnownEffectIds.Animated,
                KnownEffectIds.Immolate,
                KnownEffectIds.CombatBonus,
                KnownEffectIds.EndTransformation,
            },
            character.Effects.Select(effect => effect.Id));
        var end = character.Effects[3];
        Assert.Equal(6, end.Duration);
        Assert.Equal(1, end.OnRemove);
        Assert.All(character.Spells.Memorized, Assert.Null);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    // effhndlr.pas:1037-1055 EffTransformOnDeath.
    [Fact]
    public void PoisonDeathWhileAnimatedArisesInANewForm()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.Animated, 0, 255, 0));
        character.AddEffect(new(KnownEffectIds.Immolate, 0, 255, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.Equal(20, character.CurrentHitPoints);
        Assert.Equal(
            new CreatureMessage(character.Identity.Id, "Arises in a new form", true),
            advance.Messages[1]);
        Assert.Equal(
            new[]
            {
                KnownEffectIds.CancelDamage,
                KnownEffectIds.ExplodeOnRemoval,
                KnownEffectIds.ZapNearbyEnemy,
            },
            character.Effects.Select(effect => effect.Id));
        var explode = character.Effects[1];
        Assert.Equal(3, explode.Duration);
        Assert.Equal(0, explode.OnRemove);
    }

    // effhndlr.pas:1503-1515 EffQueueExplosion: out of play, exploded, and
    // effect 68 removed; the queue is emptied at combat start.
    [Fact]
    public void PoisonDeathWhileFeeblemindedExplodes()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.Feebleminded, 0, 255, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Exploded, character.Status);
        Assert.False(character.HasEffect(KnownEffectIds.Feebleminded));
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    // effhndlr.pas:1522-1577 EffCreateAcidPool: effect 80 for 1d6 minutes
    // with onRemove set, and 'dissolves into acid!'.
    [Fact]
    public void PoisonDeathWithAcidPoolAddsEffectEightyAndSaysSo()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.CreateAcidPool, 0, 255, 0));
        var random = new RecordingRandom(4);
        var session = new CampSession(new Party([character]))
        {
            EffectRandom = random,
        };

        var advance = session.AdvanceTime(10);

        Assert.Equal([(1, 6)], random.Calls);
        var pool = Assert.Single(
            character.Effects,
            effect => effect.Id == KnownEffectIds.RemoveAcidPool);
        Assert.Equal(4, pool.Duration);
        Assert.Equal(0, pool.Strength);
        Assert.Equal(1, pool.OnRemove);
        Assert.Equal(
            new CreatureMessage(character.Identity.Id, "dissolves into acid!", false),
            advance.Messages[1]);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    [Fact]
    public void PoisonDeathWithAcidPoolAndNoRandomIsIncomplete()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.CreateAcidPool, 0, 255, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.False(character.HasEffect(KnownEffectIds.RemoveAcidPool));
        Assert.True(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    // effhndlr.pas:1477: the d20 is the first operand, so it is drawn even
    // though no attacker stands next to the creature outside combat.
    [Fact]
    public void PoisonDeathWithDisarmAttackerDrawsTheDieOnly()
    {
        var character = PoisonedToDie();
        character.AddEffect(new(KnownEffectIds.DisarmAttacker, 0, 255, 0));
        var random = new RecordingRandom(1);
        var session = new CampSession(new Party([character]))
        {
            EffectRandom = random,
        };

        var advance = session.AdvanceTime(10);

        Assert.Equal([(1, 20)], random.Calls);
        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    private static Character PoisonedToDie()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.InPlay = true;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        return character;
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());

    private sealed class RecordingRandom(int value) : IRandom
    {
        public List<(int, int)> Calls { get; } = [];

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Calls.Add((minimumInclusive, maximumInclusive));
            return value;
        }
    }
}
