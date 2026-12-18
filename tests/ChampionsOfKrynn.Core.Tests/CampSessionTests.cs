using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSessionTests
{
    [Fact]
    public void OwnsDeterministicGameClock()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        session.Clock.Advance(GameClockUnit.Minute, 5);

        Assert.Equal(5, session.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void KeepsZoneClockWordsCurrentWhileTimePasses()
    {
        // The source clock is the zone 0 words at $18C-$198; AdvanceTime
        // writes every component back to them (gametime.pas:201-208).
        var session = new CampSession(new Party([CreateCharacter()]));
        session.RestoreModernState(
            [0, 8, 5, 23, 4, 2, 1],
            0,
            0,
            new Dictionary<int, int>());
        var world = session.GetOrCreateWorldState();

        Assert.Equal(
            [0, 0, 8, 0, 5, 0, 23, 0, 4, 0, 2, 0, 1, 0],
            world.Zone0.Slice(0x18C, 14).ToArray());

        session.AdvanceTime(2);

        Assert.Equal(
            [0, 0, 0, 0, 0, 0, 0, 0, 5, 0, 2, 0, 1, 0],
            world.Zone0.Slice(0x18C, 14).ToArray());
    }

    [Fact]
    public void ReadsClockWordsWrittenToTheWorldState()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateWorldState();

        world.Zone0Storage.Span[0x192] = 6;

        Assert.Equal(6, session.Clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void RestFlagCanLeaveASoleRenewedEffectUnagedUntilNextRest()
    {
        // gametime.pas:507,535 resets flags once per rest and advances five minutes;
        // 123-150 saves the tail's nil successor before its handler appends renewal.
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));
        var session = new CampSession(new Party([character]));

        var first = session.AdvanceRestTime(25);

        Assert.Equal(9, character.CurrentHitPoints);
        Assert.Single(first.ExpiredEffects);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);

        var second = session.AdvanceRestTime(10);
        Assert.Equal(8, character.CurrentHitPoints);
        Assert.Single(second.ExpiredEffects);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestFlagSeesRenewalsAfterOriginalTailOrHeadRestart(bool diseaseFirst)
    {
        // gametime.pas:126-150 scans the next node after the original tail, or
        // restarts at the head when the second (tail) node is removed.
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        var disease = new ActiveEffect(KnownEffectIds.DiseaseHitPoints, 5, 7, 1);
        var permanent = new ActiveEffect(new(5), 0, 0, 0);
        character.AddEffect(diseaseFirst ? disease : permanent);
        character.AddEffect(diseaseFirst ? permanent : disease);

        var advance = new CampSession(new Party([character])).AdvanceRestTime(15);

        Assert.Equal(8, character.CurrentHitPoints);
        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.Equal(10, Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.DiseaseHitPoints).Duration);
    }

    [Fact]
    public void RestUsesFiveMinuteTicksForHeadRevisit()
    {
        // gametime.pas:130-147,535: 18->13->8->3, and 6->1->expired.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 18, 1, 0));
        character.AddEffect(new(new(8), 6, 1, 0));
        character.AddEffect(new(new(19), 0, 1, 0));

        var advance = new CampSession(new Party([character])).AdvanceRestTime(10);

        Assert.Equal(3, character.Effects[0].Duration);
        Assert.Equal(new EffectId(8), Assert.Single(advance.ExpiredEffects).Id);
    }

    [Theory]
    [InlineData(0, 18, 0)]
    [InlineData(7, 9, 1)]
    public void RestAdapterHandlesZeroAndPartialTicks(int minutes, int headDuration, int expiredCount)
    {
        // gametime.pas:130-147,535: the adapter's last two-minute step also revisits the head.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 18, 1, 0));
        character.AddEffect(new(new(8), 6, 1, 0));
        character.AddEffect(new(new(19), 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceRestTime(minutes);

        Assert.Equal(headDuration, character.Effects[0].Duration);
        Assert.Equal(expiredCount, advance.ExpiredEffects.Count);
        Assert.Equal(minutes, session.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void RestFlagsAreIndependentForEachPartyMember()
    {
        // gametime.pas:118-150 tracks one effect flag for each party member.
        var first = CreateCharacter();
        var second = new Character(
            new CharacterIdentity(new(2), "Second", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        first.CurrentHitPoints = second.CurrentHitPoints = 10;
        first.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 5, 1, 1));
        second.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 5, 1, 1));
        second.AddEffect(new(new(5), 0, 0, 0));

        var advance = new CampSession(new Party([first, second])).AdvanceRestTime(15);

        Assert.Equal(9, first.CurrentHitPoints);
        Assert.Equal(8, second.CurrentHitPoints);
        Assert.Equal(3, advance.ExpiredEffects.Count);
    }

    [Fact]
    public void RestoreAfterEnterPreservesLoadedSpellPreparation()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(3), pending: true);
        character.Spells.SetPreparationElapsedMinutes(120);
        var session = new CampSession(new Party([character]));

        session.Enter();
        session.RestoreModernState(
            session.Clock.Snapshot(),
            0,
            0,
            new Dictionary<int, int> { [1] = 120 });

        Assert.Null(character.Spells.Memorized[0]);
        Assert.Equal(120, character.Spells.SpellPreparationElapsedMinutes);
    }

    [Fact]
    public void AdvancesTimedEffectsAndClockTogether()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 10, 1, 0));
        character.AddEffect(new(new(8), 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Single(character.Effects);
        Assert.Equal(new EffectId(8), character.Effects[0].Id);
        Assert.Single(advance.ExpiredEffects);
        Assert.Equal(new EffectId(5), advance.ExpiredEffects[0].Id);
        Assert.Equal(0, session.Clock[GameClockUnit.Minute]);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void LeavesTimedEffectWithRemainingDuration()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 15, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Equal(5, character.Effects[0].Duration);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 15)]
    public void ExpiringSecondEffectRevisitsHeadUnlessSecondWasTail(bool hasTail, int expectedDuration)
    {
        // gametime.pas:123-147: removing the second node resumes at the head,
        // except the original tail sets done before it is removed.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 25, 1, 0));
        character.AddEffect(new(new(8), 10, 1, 0));
        if (hasTail) character.AddEffect(new(new(19), 0, 1, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedDuration, character.Effects[0].Duration);
        Assert.Equal(new EffectId(8), Assert.Single(advance.ExpiredEffects).Id);
    }

    [Fact]
    public void HeadCanExpireDuringSecondNodeRevisit()
    {
        // gametime.pas:130-147 revisits and ages the head after the second node expires.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 15, 1, 0));
        character.AddEffect(new(new(8), 10, 1, 0));
        character.AddEffect(new(new(19), 0, 1, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(new[] { new EffectId(8), new EffectId(5) },
            advance.ExpiredEffects.Select(effect => effect.Id));
        Assert.Equal(new EffectId(19), Assert.Single(character.Effects).Id);
    }

    [Fact]
    public void EndTransformationRemovalAddsExplosionEffectsAndRemovesTransformationEffects()
    {
        // effhndlr.pas:1338-1347: effects 59 and 60 replace the ending
        // transformation and remove effects 4, 32, 48, and 57.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.EndTransformation, 6, 255, 1));
        character.AddEffect(new(new(4), 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Animated, 0, 255, 0));
        character.AddEffect(new(new(48), 0, 255, 0));
        character.AddEffect(new(new(57), 0, 255, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(6);

        Assert.True(advance.ExpiredEffects.Single().HandlerApplied);
        Assert.True(character.HasEffect(KnownEffectIds.CancelDamage));
        Assert.Equal(0, Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.CancelDamage).Duration);
        Assert.True(character.HasEffect(KnownEffectIds.ExplodeOnRemoval));
        Assert.Equal(3, Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.ExplodeOnRemoval).Duration);
        Assert.False(character.HasEffect(new(4)));
        Assert.False(character.HasEffect(KnownEffectIds.Animated));
        Assert.False(character.HasEffect(new(48)));
        Assert.False(character.HasEffect(new(57)));
    }

    [Fact]
    public void ExplodeOnRemovalMarksCharacterGoneAndCompletesOutsideCombat()
    {
        // effhndlr.pas:1356-1378: removal kills the creature. The adjacent
        // damage reads the arena CombatDoneCleanup freed (SOURCE DEFECT),
        // and KillCreature (fxengine.pas:245-262) has nothing left undone.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(3);
        var expired = Assert.Single(advance.ExpiredEffects);

        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
        Assert.Equal(CreatureStatus.Gone, character.Status);
        Assert.False(character.InPlay);
    }

    [Fact]
    public void AgingRemovesSpecificDuplicateEffectAndPreservesOriginalTailBoundary()
    {
        // gametime.pas:126-140 passes the exact node and stops at the original tail;
        // effhndlr.pas:1064-1068,1245-1269 appends two new effects.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.Abilities[Ability.Strength] = new(10, 10);
        character.AddEffect(new(KnownEffectIds.Diseased, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Diseased, 10, 2, 1));
        character.AddEffect(new(new(5), 0, 1, 0));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.Diseased && effect.Duration == 0);
        Assert.Equal(60, Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.DiseaseStrength).Duration);
        Assert.Equal(10, Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.DiseaseHitPoints).Duration);
    }

    [Fact]
    public void RepeatedEffectInstanceIsAgedAsTwoSeparateNodes()
    {
        // fxengine.pas:637-658 allocates a separate node on each AddEffect call.
        var character = CreateCharacter();
        var effect = new ActiveEffect(new(5), 15, 1, 0);
        character.AddEffect(effect);
        character.AddEffect(effect);

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(2, character.Effects.Count);
        Assert.All(character.Effects, current => Assert.Equal(5, current.Duration));
    }

    [Fact]
    public void PortableOnRemoveHandlerCompletesForPoisoned()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(55), 5, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(5);

        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.Equal(1, expired.OnRemove);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(55)]
    [InlineData(91)]
    [InlineData(113)]
    [InlineData(116)]
    public void CampExpiryRunsSourceNoStateRemovalHandlers(byte effectId)
    {
        // effhndlr.pas:890,908-914,1324,1897,2065,2084 are source no-op on
        // removal because the handler has no stateful removed branch.
        var character = CreateCharacter();
        character.AddEffect(new(new(effectId), 5, 1, 1));

        var expired = Assert.Single(
            new CampSession(new Party([character]))
                .AdvanceTime(5)
                .ExpiredEffects);

        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void RenewAndLastingInvisibilityRemovalHandlersAddSourceNodes()
    {
        var character = CreateCharacter();
        character.AddEffect(new(
            KnownEffectIds.RenewInvisibility,
            5,
            1,
            1));
        character.AddEffect(new(
            KnownEffectIds.LastingInvisibility,
            5,
            1,
            1));

        var expired = new CampSession(new Party([character]))
            .AdvanceTime(5)
            .ExpiredEffects;

        Assert.All(expired, effect =>
        {
            Assert.True(effect.HandlerApplied);
            Assert.False(effect.HandlerIncomplete);
        });
        Assert.Collection(
            character.Effects,
            effect => Assert.Equal(
                new ActiveEffect(
                    KnownEffectIds.Invisibility,
                    1,
                    12,
                    0),
                effect),
            effect => Assert.Equal(
                new ActiveEffect(
                    KnownEffectIds.Invisibility,
                    255,
                    255,
                    0),
                effect));
    }

    [Fact]
    public void SlowPoisonExpiryKillsPoisonedCharacterAndClearsPoisonEffects()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(0, character.CurrentHitPoints);
        Assert.False(character.InPlay);
        Assert.Empty(character.Effects);
        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Theory]
    [InlineData(CreatureStatus.Okay, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Animated, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Running, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Unconscious, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Dying, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Dead, CreatureStatus.Dead, 5, true)]
    [InlineData(CreatureStatus.Stoned, CreatureStatus.Stoned, 5, true)]
    [InlineData(CreatureStatus.Gone, CreatureStatus.Gone, 5, true)]
    [InlineData(CreatureStatus.Removed, CreatureStatus.Dead, 0, false)]
    [InlineData(CreatureStatus.Exploded, CreatureStatus.Dead, 0, false)]
    public void SlowPoisonExpiryUsesKillCreatureStatusGuard(
        CreatureStatus initialStatus,
        CreatureStatus expectedStatus,
        byte expectedHitPoints,
        bool expectedInPlay)
    {
        // effhndlr.pas:924-934 removes poison even when KillCreature is a no-op;
        // fxengine.pas:245-256 skips dead, stoned, and gone statuses.
        var character = CreateCharacter();
        character.Status = initialStatus;
        character.CurrentHitPoints = 5;
        character.InPlay = true;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedStatus, character.Status);
        Assert.Equal(expectedHitPoints, character.CurrentHitPoints);
        Assert.Equal(expectedInPlay, character.InPlay);
        Assert.Empty(character.Effects);
        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void SlowPoisonDeathRemovesFirstHitPointZeroEffects()
    {
        // fxengine.pas:250-256,687-695 and gdconsts.pas:310-311:
        // KillCreature removes the first matching node for each HP-zero effect.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 1));
        character.AddEffect(new(KnownEffectIds.Helpless, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Helpless, 0, 2, 0));
        character.AddEffect(new(new(11), 0, 1, 1));
        character.AddEffect(new(new(5), 0, 3, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(new[] { KnownEffectIds.Helpless, new EffectId(5) },
            character.Effects.Select(effect => effect.Id));
        Assert.Equal(2, character.Effects[0].Strength);
        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.True(expired.HandlerApplied);
        Assert.False(expired.HandlerIncomplete);
    }

    [Fact]
    public void SlowPoisonDeathRunsSideRemovalCallbacks()
    {
        // fxengine.pas:250-256, 286-287 and gdconsts.pas:310-311.
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.Runtime.QuickFight = 1;
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 5, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Charm, 0, 64, 1));
        character.AddEffect(new(KnownEffectIds.ConfusedBerserk, 0, 2, 1));

        var result = new CampSession(new Party([character])).AdvanceRestTime(5);

        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(2, character.Runtime.Hostile);
        Assert.Equal(0, character.Identity.Npc);
        Assert.Equal(0, character.Runtime.QuickFight);
        Assert.False(Assert.Single(result.ExpiredEffects).HandlerIncomplete);
    }

    [Fact]
    public void SpiritualHammerExpiryRemovesHammerItem()
    {
        // effhndlr.pas:937-953 removes the matching hammer item on removal.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.SpiritualHammer, 5, 1, 1));
        character.AddItem(new(
            new(1),
            "Spiritual Hammer",
            KnownItemTypes.SpiritualHammer,
            new StandardItemData(0, KnownEffectIds.SpiritualHammer, 0x80),
            thirdNameId: 121)
        {
            Plus = 1,
        });

        var result = new CampSession(new Party([character])).AdvanceRestTime(5);

        Assert.Empty(character.Inventory);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void ClearStinkingCloudExpiryRemovesCloudEffect()
    {
        // effhndlr.pas:1138-1205 clears the matching caster cloud
        // node and redraws remaining cloud/acid pool terrain.
        var character = CreateCharacter();
        character.AddEffect(new(
            KnownEffectIds.ClearStinkingCloud,
            5,
            16,
            1));
        var terrain = new CombatTerrainState();
        terrain.CreateStinkingCloud(
            character.Identity.Id,
            1,
            new CombatPosition(2, 2));

        var result = new CampSession(new Party([character]), terrain).AdvanceRestTime(5);

        Assert.False(character.HasEffect(KnownEffectIds.ClearStinkingCloud));
        Assert.Empty(terrain.Clouds);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void AcidPoolExpiryRemovesTimedPoolEffect()
    {
        // effhndlr.pas:1785-1815 drains the matching pool and removes
        // effect 80; the bounded terrain state removes the matching pool node.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.RemoveAcidPool, 5, 0, 1));
        var terrain = new CombatTerrainState();
        terrain.CreateAcidPool(
            character.Identity.Id,
            0,
            new CombatPosition(3, 3));

        var result = new CampSession(new Party([character]), terrain).AdvanceRestTime(5);

        Assert.False(character.HasEffect(KnownEffectIds.RemoveAcidPool));
        Assert.Empty(terrain.AcidPools);
        Assert.Equal(
            KnownEffectIds.RemoveAcidPool,
            Assert.Single(result.ExpiredEffects).Id);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void TimedLevelBucketEffectExpiryRecalculatesKnightBucket()
    {
        // effhndlr.pas:2028-2031 recalculates Knight level bucket on removal.
        var character = CreateCharacter();
        character.Progression.SetClassLevel((int)CharacterClass.Knight, 8);
        character.Progression.SetEarlierClassLevel((int)CharacterClass.Knight, 7);
        character.Progression.DualClassThreshold = -1;
        character.AddEffect(new(KnownEffectIds.RecalcLevelBucket, 5, 255, 1));

        var result = new CampSession(new Party([character])).AdvanceRestTime(5);

        Assert.Equal(3, character.Progression.LevelBucket);
        Assert.Empty(character.Effects);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void TimedFearExpiryRestoresNpcAndQuickFightState()
    {
        // effhndlr.pas:2037-2045 clears $B3 AI control and quick-fight on removal.
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.Runtime.QuickFight = 1;
        character.AddEffect(new(KnownEffectIds.Fear, 5, 255, 1));

        var result = new CampSession(new Party([character])).AdvanceRestTime(5);

        Assert.Equal((byte)0, character.Identity.Npc);
        Assert.Equal(0, character.Runtime.QuickFight);
        Assert.Empty(character.Effects);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Theory]
    [InlineData(11, 64, 1)]
    [InlineData(107, 255, -1)]
    public void TimedSideEffectExpiryRunsRemovalHandler(byte id, byte strength, sbyte hostile)
    {
        // gametime.pas:130-147 and fxengine.pas:286-287 invoke before unlinking.
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.AddEffect(new(new(id), 5, strength, 1));

        var result = new CampSession(new Party([character])).AdvanceRestTime(5);

        Assert.Equal(hostile, character.Runtime.Hostile);
        Assert.Equal(0, character.Identity.Npc);
        Assert.Empty(character.Effects);
        Assert.True(Assert.Single(result.ExpiredEffects).HandlerApplied);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(11)]
    [InlineData(21)]
    [InlineData(23)]
    [InlineData(27)]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(91)]
    [InlineData(106)]
    [InlineData(107)]
    [InlineData(111)]
    [InlineData(118)]
    [InlineData(119)]
    public void SlowPoisonDeathCleansEachSourceHitPointZeroEffect(byte effectId)
    {
        // gdconsts.pas:310-311 supplies all 16 IDs for fxengine.pas:687-692.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(new(effectId), 0, 1, 0));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.False(character.HasEffect(new(effectId)));
    }

    [Fact]
    public void SlowPoisonExpiryDoesNotCleanUpEffectsForAnAlreadyStonedCharacter()
    {
        // fxengine.pas:248-256 skips HP-zero cleanup for stoned characters.
        var character = CreateCharacter();
        character.Status = CreatureStatus.Stoned;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Helpless, 0, 1, 0));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(KnownEffectIds.Helpless, Assert.Single(character.Effects).Id);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    [Fact]
    public void SlowPoisonExpiryRemovesOnlyFirstMatchingPoisonNodes()
    {
        // fxengine.pas:276-283 removes the first matching node when passed nil;
        // effhndlr.pas:928-934 locks the poison-damage removal handler.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 2, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 3, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 4, 1));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(new byte[] { 2, 4 }, character.Effects.Select(effect => effect.Strength));
        Assert.Equal(new[] { KnownEffectIds.Poisoned, KnownEffectIds.PoisonDamage },
            character.Effects.Select(effect => effect.Id));
    }

    [Fact]
    public void SlowPoisonExpiryDoesNothingLethalWithoutPoisonedEffect()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void PoisonDamageTicksEveryTenMinutesAndRenews()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(25);

        Assert.Equal(8, character.CurrentHitPoints);
        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.PoisonDamage, renewed.Id);
        Assert.Equal(7, renewed.Strength);
        Assert.Equal(5, renewed.Duration);
        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.All(advance.ExpiredEffects, effect =>
        {
            Assert.True(effect.HandlerApplied);
            Assert.Equal(1, effect.DamageApplied);
        });
    }

    [Fact]
    public void PoisonDamageDoesNotReduceOneHitPoint()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 1;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(1, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void PoisonRenewalDoesNotDamageWhenCancellationIsActive()
    {
        // effhndlr.pas:879-885 calls InflictNonWeaponDamage after renewal;
        // fxengine.pas:396-403,978-989 and effhndlr.pas:1350-1354 cancel it.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
        var renewed = Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.PoisonDamage);
        Assert.Equal(10, renewed.Duration);
        Assert.Equal(7, renewed.Strength);
    }

    [Fact]
    public void RestKeepsPoisonRenewalsWhenDamageIsCancelled()
    {
        // gametime.pas:130-150,507,535: removing the second tail restarts
        // at the head and finds the renewed timed poison for later rest ticks.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceRestTime(25);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.All(advance.ExpiredEffects, effect => Assert.Equal(0, effect.DamageApplied));
        Assert.Equal(5, Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.PoisonDamage).Duration);
    }

    [Theory]
    [InlineData(true, 5, 0)]
    [InlineData(false, 4, 1)]
    public void SimultaneousPoisonDamageAndCancellationFollowListOrder(
        bool poisonFirst, byte expectedHitPoints, int expectedDamage)
    {
        // gametime.pas:126-140 ages in list order; fxengine.pas:278-287
        // invokes the removal handler before unlinking the current node.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        var poison = new ActiveEffect(KnownEffectIds.PoisonDamage, 10, 7, 1);
        var cancellation = new ActiveEffect(KnownEffectIds.CancelDamage, 10, 0, 0);
        character.AddEffect(poisonFirst ? poison : cancellation);
        character.AddEffect(poisonFirst ? cancellation : poison);

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedHitPoints, character.CurrentHitPoints);
        Assert.Equal(expectedDamage, Assert.Single(advance.ExpiredEffects,
            effect => effect.Id == KnownEffectIds.PoisonDamage).DamageApplied);
    }

    [Theory]
    [InlineData(CreatureStatus.Okay, true, 4, true, 1)]
    [InlineData(CreatureStatus.Animated, true, 4, true, 1)]
    [InlineData(CreatureStatus.Running, true, 0, false, 1)]
    [InlineData(CreatureStatus.Unconscious, true, 0, false, 1)]
    [InlineData(CreatureStatus.Dying, true, 0, false, 1)]
    [InlineData(CreatureStatus.Dead, true, 0, false, 1)]
    [InlineData(CreatureStatus.Stoned, true, 0, false, 1)]
    [InlineData(CreatureStatus.Gone, true, 0, false, 1)]
    [InlineData(CreatureStatus.Removed, true, 0, false, 1)]
    [InlineData(CreatureStatus.Exploded, true, 0, false, 1)]
    [InlineData(CreatureStatus.Okay, false, 5, false, 0)]
    [InlineData(CreatureStatus.Unconscious, false, 5, false, 0)]
    public void PoisonDamageUsesNoncombatInPlayAndStatusRules(
        CreatureStatus status, bool inPlay, byte expectedHitPoints, bool expectedInPlay, int expectedDamage)
    {
        // fxengine.pas:989-1004 applies damage only in play;
        // charhlp.pas:1310-1342 clears HP and inPlay for non-active statuses.
        var character = CreateCharacter();
        character.Status = status;
        character.InPlay = inPlay;
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedHitPoints, character.CurrentHitPoints);
        Assert.Equal(expectedInPlay, character.InPlay);
        Assert.Equal(status, character.Status);
        Assert.Equal(expectedDamage, Assert.Single(advance.ExpiredEffects).DamageApplied);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void PoisonRenewalUsesBooleanOnRemoveFlag()
    {
        // effhndlr.pas:878-885 and 724-732 pass True to AddEffect,
        // whose onRemove field is Ord(True) in fxengine.pas:651-657.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 2));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(1, Assert.Single(character.Effects).OnRemove);
    }

    [Fact]
    public void SlowPoisonExpirySuppressesPoisonDamageRenewal()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Empty(character.Effects);
    }

    [Fact]
    public void PoisonDamageBeforeSlowPoisonExpiresInSourceOrder()
    {
        // gametime.pas:126-140 processes nodes in list order;
        // effhndlr.pas:877-885,923-934 damages before slow poison clears its renewal.
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(9, character.CurrentHitPoints);
        Assert.Empty(character.Effects);
        Assert.Equal(new[] { KnownEffectIds.PoisonDamage, KnownEffectIds.SlowPoison },
            advance.ExpiredEffects.Select(effect => effect.Id));
    }

    [Fact]
    public void DiseaseStrengthRenewalReducesStrengthEveryHour()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(10, 10);
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 7, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(60);

        Assert.Equal(9, character.Abilities[Ability.Strength].Current);
        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.DiseaseStrength, renewed.Id);
        Assert.Equal(60, renewed.Duration);
        Assert.True(Assert.Single(advance.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void DiseaseStrengthAtFloorMakesCharacterHelpless()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(3, 3);
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(60);

        Assert.True(character.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void DiseaseHitPointRenewalDamagesAndRenews()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(4, character.CurrentHitPoints);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseActivationStartsBothPeriodicEffects()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.Abilities[Ability.Strength] = new(10, 10);
        character.AddEffect(new(KnownEffectIds.Diseased, 1, 4, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1);

        Assert.True(character.HasEffect(KnownEffectIds.DiseaseStrength));
        Assert.True(character.HasEffect(KnownEffectIds.DiseaseHitPoints));
        Assert.Equal(9, character.Abilities[Ability.Strength].Current);
        Assert.Equal(4, character.CurrentHitPoints);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseHitPointHandlerDoesNotDamageOutOfPlayCharacter()
    {
        // effhndlr.pas:1257-1269 calls InflictNonWeaponDamage;
        // fxengine.pas:985-988 only inflicts damage when in play.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.InPlay = false;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void DiseaseDamageIsCancelledButItsTimerIsRenewed()
    {
        // fxengine.pas:978-988,396-403; effhndlr.pas:1350-1354.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
        var renewed = Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.DiseaseHitPoints);
        Assert.Equal(10, renewed.Duration);
        Assert.Equal(7, renewed.Strength);
    }

    [Theory]
    [InlineData(true, 5, 0)]
    [InlineData(false, 4, 1)]
    public void SimultaneousDiseaseDamageAndCancellationFollowListOrder(
        bool diseaseFirst, byte expectedHitPoints, int expectedDamage)
    {
        // gametime.pas:126-140 removes one effect at a time; fxengine.pas:278-287
        // runs its handler while the current and later nodes are still linked.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        var disease = new ActiveEffect(KnownEffectIds.DiseaseHitPoints, 10, 7, 1);
        var cancellation = new ActiveEffect(KnownEffectIds.CancelDamage, 10, 0, 0);
        character.AddEffect(diseaseFirst ? disease : cancellation);
        character.AddEffect(diseaseFirst ? cancellation : disease);

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedHitPoints, character.CurrentHitPoints);
        Assert.Equal(expectedDamage, Assert.Single(advance.ExpiredEffects,
            effect => effect.Id == KnownEffectIds.DiseaseHitPoints).DamageApplied);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SimultaneousHelplessAndDiseaseStrengthFollowListOrder(bool diseaseFirst, bool expectedHelpless)
    {
        // effhndlr.pas:1249-1254 checks for effect 31 during its own removal;
        // gametime.pas:126-140 processes the original nodes in order.
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(3, 3);
        var disease = new ActiveEffect(KnownEffectIds.DiseaseStrength, 10, 1, 1);
        var helpless = new ActiveEffect(KnownEffectIds.Helpless, 10, 255, 0);
        character.AddEffect(diseaseFirst ? disease : helpless);
        character.AddEffect(diseaseFirst ? helpless : disease);

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(expectedHelpless, character.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void DiseaseAtOneHitPointStillAddsHelplessWhenDamageIsCancelled()
    {
        // effhndlr.pas:1259-1269 adds helpless without attempting damage at HP <= 1.
        var character = CreateCharacter();
        character.CurrentHitPoints = 1;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(1, character.CurrentHitPoints);
        Assert.True(character.HasEffect(KnownEffectIds.Helpless));
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseDamagesAnimatedCharacterWithoutChangingStatus()
    {
        // charhlp.pas:1316-1342 keeps an animated creature in play above zero HP.
        var character = CreateCharacter();
        character.Status = CreatureStatus.Animated;
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Animated, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(4, character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(CreatureStatus.Unconscious)]
    [InlineData(CreatureStatus.Dead)]
    public void DiseaseDamagePutsInconsistentNonActiveStatusesOutOfPlay(CreatureStatus status)
    {
        // charhlp.pas:1310-1342 sets HP to zero and clears inPlay unless status is Okay or Animated.
        var character = CreateCharacter();
        character.Status = status;
        character.CurrentHitPoints = 5;
        character.InPlay = true;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(status, character.Status);
        Assert.False(character.InPlay);
        Assert.Equal(0, character.CurrentHitPoints);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void RegenerationRenewsAndRestoresEligibleCharacter()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(20, 20);
        character.Status = CreatureStatus.Unconscious;
        character.InPlay = false;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 9;
        character.AddEffect(new(KnownEffectIds.Regeneration, 60, 255, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(60);

        Assert.Equal(10, character.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(60, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void ConstitutionRegenerationCoversEveryConstitutionAndHealDomain()
    {
        // effhndlr.pas:1395-1399 renews for Constitution 20+ and restores 1 HP.
        for (var constitution = 0; constitution <= byte.MaxValue; constitution++)
        {
            for (var hp = 0; hp <= 20; hp++)
            {
                var character = CreateCharacter();
                character.Abilities[Ability.Constitution] =
                    new((byte)constitution, (byte)constitution);
                character.Status = hp == 0
                    ? CreatureStatus.Unconscious
                    : CreatureStatus.Okay;
                character.InPlay = hp != 0;
                character.MaximumHitPoints = 20;
                character.CurrentHitPoints = (byte)hp;
                character.AddEffect(new(
                    KnownEffectIds.Regeneration,
                    60,
                    255,
                    1));

                new CampSession(new Party([character])).AdvanceTime(60);

                if (constitution >= 20)
                {
                    Assert.Equal(
                        hp >= 20 ? 20 : hp + 1,
                        character.CurrentHitPoints);
                    Assert.True(character.InPlay);
                    Assert.Equal(60, Assert.Single(character.Effects).Duration);
                }
                else
                {
                    Assert.Empty(character.Effects);
                    Assert.Equal(hp, character.CurrentHitPoints);
                }
            }
        }
    }

    [Fact]
    public void InvisibilityRenewalAddsOneMinuteInvisibleEffect()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.RenewInvisibility, 1, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(1);

        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.Invisibility, renewed.Id);
        Assert.Equal(1, renewed.Duration);
        Assert.Equal(12, renewed.Strength);
        Assert.Equal(0, renewed.OnRemove);
    }

    [Fact]
    public void RestoresOneHitPointAfterTwentyFourHours()
    {
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1_440);

        Assert.Equal(6, character.CurrentHitPoints);
        var healing = Assert.Single(advance.NaturalHealing);
        Assert.Equal(1, healing.HitPointsRestored);
    }

    [Fact]
    public void RestHealsAfterTheBoundaryTickEffectsBeforeLaterEffects()
    {
        // gametime.pas:337-357,532-537: effects age, then 288th rest tick heals.
        // effhndlr.pas:1256-1266: disease deals one HP and renews after ten minutes.
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 2;
        var session = new CampSession(new Party([character]));
        session.AdvanceRestTime(1_435);
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 5, 1, 1));
        character.AddEffect(new(new(5), 0, 0, 0));

        var advance = session.AdvanceRestTime(15);

        Assert.Equal(1, character.CurrentHitPoints);
        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.Equal(1, Assert.Single(advance.NaturalHealing).HitPointsRestored);
        Assert.Equal(10, session.NaturalHealingElapsedMinutes);
    }

    [Theory]
    [InlineData(CreatureStatus.Okay, true, CreatureStatus.Okay, true, 6)]
    [InlineData(CreatureStatus.Okay, false, CreatureStatus.Okay, false, 6)]
    [InlineData(CreatureStatus.Animated, true, CreatureStatus.Animated, true, 6)]
    [InlineData(CreatureStatus.Animated, false, CreatureStatus.Animated, false, 6)]
    [InlineData(CreatureStatus.Unconscious, false, CreatureStatus.Okay, true, 6)]
    [InlineData(CreatureStatus.Dying, false, CreatureStatus.Okay, true, 6)]
    [InlineData(CreatureStatus.Unconscious, true, CreatureStatus.Unconscious, true, 6)]
    [InlineData(CreatureStatus.Dying, true, CreatureStatus.Dying, true, 6)]
    [InlineData(CreatureStatus.Running, false, CreatureStatus.Running, false, 5)]
    [InlineData(CreatureStatus.Dead, false, CreatureStatus.Dead, false, 5)]
    [InlineData(CreatureStatus.Stoned, false, CreatureStatus.Stoned, false, 5)]
    [InlineData(CreatureStatus.Gone, false, CreatureStatus.Gone, false, 5)]
    [InlineData(CreatureStatus.Removed, false, CreatureStatus.Removed, false, 5)]
    [InlineData(CreatureStatus.Exploded, false, CreatureStatus.Exploded, false, 5)]
    public void RestHealingUsesSourceStatusesAndInPlayTransitions(
        CreatureStatus status,
        bool inPlay,
        CreatureStatus expectedStatus,
        bool expectedInPlay,
        int expectedHitPoints)
    {
        // gametime.pas:345-347; fxengine.pas:1064-1086, RestoreHitPoints(..., 1, False).
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        character.Status = status;
        character.InPlay = inPlay;

        var advance = new CampSession(new Party([character])).AdvanceRestTime(1_440);

        Assert.Equal(expectedHitPoints, character.CurrentHitPoints);
        Assert.Equal(expectedStatus, character.Status);
        Assert.Equal(expectedInPlay, character.InPlay);
        Assert.Equal(expectedHitPoints > 5 ? 1 : 0, advance.NaturalHealing.Count);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(255)]
    public void RestHealingClampsAfterSourceByteAddition(int maximum)
    {
        // fxengine.pas:1067-1072: byte addition occurs before clamping to hpMax.
        for (var current = 0; current <= byte.MaxValue; current++)
        {
            var character = CreateCharacter();
            character.CurrentHitPoints = (byte)current;
            character.MaximumHitPoints = (byte)maximum;

            new CampSession(new Party([character])).AdvanceRestTime(1_440);

            var expected = current == 255 ? 0 : current >= maximum ? maximum : current + 1;
            Assert.Equal(expected, character.CurrentHitPoints);
        }
    }

    [Fact]
    public void RestHealingCanReviveAtMaximumWithoutReportingHitPointGain()
    {
        // fxengine.pas:1066-1086 applies the noncombat transition even at full HP.
        var character = CreateCharacter();
        character.MaximumHitPoints = 0;
        character.CurrentHitPoints = 0;
        character.Status = CreatureStatus.Unconscious;
        character.InPlay = false;

        var advance = new CampSession(new Party([character])).AdvanceRestTime(1_440);

        Assert.Equal(0, character.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Empty(advance.NaturalHealing);
    }

    [Fact]
    public void RestHealingCarriesAcrossCallsAndAggregatesMultipleDays()
    {
        // gametime.pas:341-355: healTicks persists between rests and resets every 288 ticks.
        var character = CreateCharacter();
        character.CurrentHitPoints = 1;
        character.MaximumHitPoints = 10;
        var session = new CampSession(new Party([character]));

        session.AdvanceRestTime(1_000);
        var advance = session.AdvanceRestTime(2_000);

        Assert.Equal(3, character.CurrentHitPoints);
        Assert.Equal(2, Assert.Single(advance.NaturalHealing).HitPointsRestored);
        Assert.Equal(120, session.NaturalHealingElapsedMinutes);
    }

    [Fact]
    public void EnteringCampResetsHealingCarryFromPreviousVisit()
    {
        // camp.pas:1141 resets healTicks on entry; gametime.pas:342-355 heals at 288 ticks.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.MaximumHitPoints = 10;
        var session = new CampSession(new Party([character]));
        session.Enter();
        session.AdvanceRestTime(1_435);
        session.Exit();

        session.Enter();
        var first = session.AdvanceRestTime(5);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Empty(first.NaturalHealing);
        Assert.Equal(5, session.NaturalHealingElapsedMinutes);
        var second = session.AdvanceRestTime(1_435);
        Assert.Equal(6, character.CurrentHitPoints);
        Assert.Single(second.NaturalHealing);
    }

    [Fact]
    public void EnteringActiveCampFailsWithoutResettingHealingCarry()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        session.Enter();
        session.AdvanceRestTime(1_435);

        Assert.Throws<InvalidOperationException>(session.Enter);
        Assert.Equal(1_435, session.NaturalHealingElapsedMinutes);
    }

    [Fact]
    public void EnteringCampResetsRestoredHealingCarry()
    {
        // camp.pas:1141 resets healTicks regardless of prior state.
        var session = new CampSession(new Party([CreateCharacter()]));
        session.RestoreModernState(session.Clock.Snapshot(), 1_435, 0, new Dictionary<int, int>());

        session.Enter();

        Assert.Equal(0, session.NaturalHealingElapsedMinutes);
    }

    [Fact]
    public void NaturalHealingCarriesAcrossInterruptedRests()
    {
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(1_000);
        var advance = session.AdvanceTime(440);

        Assert.Equal(6, character.CurrentHitPoints);
        Assert.Single(advance.NaturalHealing);
    }

    [Fact]
    public void NaturalHealingDoesNotReviveDisabledOrHealthyCharacter()
    {
        var disabled = CreateCharacter();
        disabled.MaximumHitPoints = 10;
        disabled.CurrentHitPoints = 5;
        disabled.Status = CreatureStatus.Unconscious;
        var healthy = new Character(
            new CharacterIdentity(new(2), "Healthy", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
            CurrentHitPoints = 10,
        };
        var session = new CampSession(new Party([disabled, healthy]));

        var advance = session.AdvanceTime(1_440);

        Assert.Empty(advance.NaturalHealing);
        Assert.Equal(5, disabled.CurrentHitPoints);
    }

    [Fact]
    public void RestStepsShareOneSetOfEffectFlags()
    {
        // gametime.pas:505 sets the effect flags once per rest, and
        // gametime.pas:97-106,125,135 only ages flagged members; the
        // renewal a removal handler appends is therefore left unaged
        // for the remaining steps of the same rest.
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));
        var session = new CampSession(new Party([character]));
        session.BeginRest();

        session.AdvanceRestStep();
        session.AdvanceRestStep();
        var renewed = character.Effects.Single(
            effect => effect.Id == KnownEffectIds.DiseaseHitPoints)
            .Duration;
        for (var step = 0; step < 6; step++)
        {
            session.AdvanceRestStep();
        }

        Assert.Equal(
            renewed,
            character.Effects.Single(
                effect => effect.Id == KnownEffectIds.DiseaseHitPoints)
                .Duration);
        Assert.Equal(40, session.Clock[GameClockUnit.Minute] +
            10 * session.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void RestStepRequiresAStartedRest()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        Assert.Throws<InvalidOperationException>(
            () => session.AdvanceRestStep());
    }

    [Fact]
    public void EnteringCampClearsTheRestTime()
    {
        // camp.pas:1142.
        var session = new CampSession(new Party([CreateCharacter()]));
        session.RestTime.SetHoursAndMinutes(255);

        session.Enter();

        Assert.True(session.RestTime.IsZero);
    }

    [Fact]
    public void DayRolloverStepsTheTopBorderOrnaments()
    {
        // gametime.pas:170-176: the clock's hour carry calls
        // ClockDisplay; gametime.pas:46-75 steps the second ornament's
        // phase on every second call.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateWorldState();

        session.AdvanceRestTime(1_440);
        Assert.Equal(2, world.TopJunction(1));
        session.AdvanceRestTime(1_440);

        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(2, world.TopJunction(0));
        Assert.Equal(2, world.TopJunction(2));
    }

    [Fact]
    public void RestTimeHourCarryAlsoStepsTheOrnaments()
    {
        // SOURCE DEFECT: gametime.pas:185-187 validates the rest time
        // with the game clock's routine, so its hour carry calls
        // ClockDisplay (gametime.pas:176) although no time has passed.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateWorldState();

        for (var hour = 0; hour < 48; hour++)
        {
            session.RestTime.Add(RestTimeField.Hours);
        }

        Assert.Equal(2, session.RestTime.Days);
        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(0, session.Clock[GameClockUnit.Day]);
    }

    [Fact]
    public void GameTimeAdvanceAgesEffectsInTenMinuteSteps()
    {
        // gametime.pas:195-210: AdvanceTime(3, 2) is thirty minutes,
        // aged as three steps of ten (gametime.pas:116-158).
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 25, 1, 0));
        character.AddEffect(new(new(8), 45, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(3, GameClockUnit.TenMinutes);

        Assert.Equal(3, session.Clock[GameClockUnit.TenMinutes]);
        Assert.Equal(new EffectId(5), Assert.Single(advance.ExpiredEffects).Id);
        Assert.Equal(15, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void OverlandHoursAgeEffectsBySixtyMinutesAnHour()
    {
        // explore.pas:306 AdvanceTime(12, 3): 12 * 6 * 10 = 720 minutes
        // (gametime.pas:110-115).
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 700, 1, 0));
        character.AddEffect(new(new(8), 800, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(12, GameClockUnit.Hour);

        Assert.Equal(12, session.Clock[GameClockUnit.Hour]);
        Assert.Equal(80, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void TicksAgeEffectsAsMinutes()
    {
        // SOURCE DEFECT: gametime.pas:112 converts only units above
        // minutes, so five ticks age effects by five minutes.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 10, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(5, GameClockUnit.Tick);

        Assert.Equal(5, session.Clock[GameClockUnit.Tick]);
        Assert.Equal(0, session.Clock[GameClockUnit.Minute]);
        Assert.Equal(5, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void LargeSpansWrapTheWordMinuteTotal()
    {
        // gametime.pas:90,113: the span in minutes is a Word. Two months
        // are 86400 minutes, which wraps to 20864.
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 30_000, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(2, GameClockUnit.Month);

        Assert.Equal(2, session.Clock[GameClockUnit.Month]);
        Assert.Equal(30_000 - 20_864, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void GameTimeDayCarriesStepTheOrnaments()
    {
        // ValidateClock calls ClockDisplay on each day carry
        // (gametime.pas:174), whatever advanced the clock.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateWorldState();

        session.AdvanceTime(24, GameClockUnit.Hour);
        Assert.Equal(2, world.TopJunction(1));
        session.AdvanceTime(24, GameClockUnit.Hour);

        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(2, session.Clock[GameClockUnit.Day]);
    }

    [Fact]
    public void GameTimeYearCarryAgesTheParty()
    {
        // ValidateClock ages each member on a year carry
        // (gametime.pas:175-180).
        var character = CreateCharacter();
        character.Identity.Age = 20;
        var session = new CampSession(new Party([character]));
        session.RestoreModernState(
            [0, 0, 0, 0, 29, 11, 255],
            0,
            0,
            new Dictionary<int, int>());

        session.AdvanceTime(1, GameClockUnit.Day);

        Assert.Equal(21, character.Identity.Age);
    }

    [Fact]
    public void GameTimeDoesNotHeal()
    {
        // AdvanceTime has no healing; only camp rest heals
        // (gametime.pas:195-210, 536).
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(2, GameClockUnit.Day);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, session.NaturalHealingElapsedMinutes);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
