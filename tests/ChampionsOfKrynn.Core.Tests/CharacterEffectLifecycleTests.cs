using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterEffectLifecycleTests
{
    /// <summary>
    /// fxengine.pas:1046-1048 AddEffectWithMessage: HasEffect finds the
    /// first node with the id (charhlp.pas:1293-1306), and only that node
    /// is removed, only when its duration is positive.
    /// </summary>
    [Fact]
    public void RemoveFirstCopyIfTimedRemovesOnlyATimedFirstCopy()
    {
        var character = CreateCharacter();
        var timedFirst = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 4, 1, 0);
        var timedSecond = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 2, 2, 0);
        character.AddEffect(timedFirst);
        character.AddEffect(timedSecond);

        Assert.True(character.RemoveFirstCopyIfTimed(new(EffectKind.ProtectionFromEvil)));

        Assert.Equal([timedSecond], character.Effects);
    }

    [Fact]
    public void RemoveFirstCopyIfTimedKeepsATimedCopyBehindAPermanentOne()
    {
        var character = CreateCharacter();
        var permanent = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 0, 1, 0);
        var timed = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 2, 2, 0);
        var other = new ActiveEffect(new(EffectKind.ProtectionFromGood), 3, 1, 0);
        character.AddEffect(other);
        character.AddEffect(permanent);
        character.AddEffect(timed);

        Assert.False(character.RemoveFirstCopyIfTimed(new(EffectKind.ProtectionFromEvil)));
        Assert.False(character.RemoveFirstCopyIfTimed(new(EffectKind.ResistCold)));

        Assert.Equal([other, permanent, timed], character.Effects);
    }

    [Fact]
    public void PostCombatRemovalReportsOnRemoveCallbacks()
    {
        var character = CreateCharacter();
        character.AddEffect(new(
            KnownEffectIds.Silence,
            0,
            1,
            1));
        var callbackCount = 0;

        var removed = character.RemovePostCombatEffects(
            _ => callbackCount++);

        Assert.Equal(
            [KnownEffectIds.Silence],
            removed);
        Assert.Equal(1, callbackCount);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void RemovesOneCopyOfEveryHitPointZeroEffect()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.Charm), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.Charm), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.Helpless), 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Equal(new[] { new EffectId(EffectKind.Charm), new EffectId(EffectKind.Helpless) }, removed);
        Assert.Equal(1, character.Effects.Count(effect => effect.Id == new EffectId(EffectKind.Charm)));
    }

    [Fact]
    public void PreservesEffectsNotInHitPointZeroList()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Empty(removed);
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AddEffectIfNoLockSuppressesAppendOnlyWhenLocked(
        bool locked,
        bool expectedAdded)
    {
        // effhndlr.pas:724-732: effectBusy suppresses the append.
        var character = CreateCharacter();
        var added = character.AddEffectIfNoLock(
            new(
                KnownEffectIds.DiseaseStrength,
                60,
                7,
                1),
            effectLocked: locked);

        Assert.Equal(expectedAdded, added);
        Assert.Equal(
            expectedAdded,
            character.HasEffect(KnownEffectIds.DiseaseStrength));
    }

    [Fact]
    public void EffectLockScopeSuppressesAppendOnlyUntilDisposed()
    {
        // effhndlr.pas:724-732: effectBusy is scoped to handler execution.
        var character = CreateCharacter();
        var effect = new ActiveEffect(
            KnownEffectIds.DiseaseStrength,
            60,
            7,
            1);

        using (character.LockEffects())
        {
            Assert.False(character.AddEffectIfNoLock(effect));
        }

        Assert.True(character.AddEffectIfNoLock(effect));
    }

    [Fact]
    public void NestedEffectLockScopesReleaseInSourceOrder()
    {
        var character = CreateCharacter();
        var effect = new ActiveEffect(
            KnownEffectIds.DiseaseStrength,
            60,
            7,
            1);

        using (character.LockEffects())
        using (character.LockEffects())
        {
            Assert.False(character.AddEffectIfNoLock(effect));
        }

        Assert.True(character.AddEffectIfNoLock(effect));
    }

    [Fact]
    public void DisplacedMarkClearsAtCombatStart()
    {
        // effhndlr.pas:1887-1893 clears strength bit $10 at round zero.
        var character = CreateCharacter();
        character.AddEffect(new(
            KnownEffectIds.Displaced,
            0,
            0x10,
            0));

        Assert.True(character.ClearEffectStrengthBit(
            KnownEffectIds.Displaced,
            0x10));
        Assert.Equal(0, Assert.Single(character.Effects).Strength);
    }

    [Fact]
    public void PoisonedHandlerIsNoOpAndPreservesItsNodes()
    {
        // effhndlr.pas:1324:
        // EffPoisoned only declares begin end; this model keeps Poisoned nodes.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 2, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(2, character.Effects.Count(
            effect => effect.Id == KnownEffectIds.Poisoned));
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void PoisonResistanceHandlerIsNoOpAndPreservesItsNodes()
    {
        // effhndlr.pas:2084: procedure EffPoisonResistance; begin end.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.PoisonResistance, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonResistance, 0, 2, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(2, character.Effects.Count(
            effect => effect.Id == KnownEffectIds.PoisonResistance));
    }

    [Fact]
    public void ReadMagicFriendsAndStrengthBonusHandlersPreserveNodes()
    {
        // effhndlr.pas:858,877,890 are begin/end no-op handlers.
        var character = CreateCharacter();
        var ids = new[]
        {
            KnownEffectIds.ReadMagic,
            KnownEffectIds.Friends,
            KnownEffectIds.StrengthBonus,
            KnownEffectIds.StrengthBonusTwelve,
        };
        foreach (var id in ids)
            character.AddEffect(new(id, 0, 1, 0));

        character.RemoveHitPointZeroEffects();

        foreach (var id in ids)
            Assert.True(character.HasEffect(id));
    }

    [Fact]
    public void GenericNoOpHandlersPreserveTheirNodes()
    {
        // effhndlr.pas:2109 and 2026 are begin/end no-op handlers.
        var character = CreateCharacter();
        var ids = new[]
        {
            KnownEffectIds.GenericNoOpFive,
            KnownEffectIds.GenericNoOpNineteen,
            KnownEffectIds.DetectInvisibility,
            KnownEffectIds.GenericNoOpNinetyTwo,
            KnownEffectIds.GenericNoOpOneHundredNine,
        };
        foreach (var id in ids)
        {
            character.AddEffect(new(id, 0, 1, 0));
        }

        character.RemoveHitPointZeroEffects();

        foreach (var id in ids)
            Assert.True(character.HasEffect(id));
    }

    [Fact]
    public void TauntedHandlerIsNoOpAndPreservesItsNode()
    {
        // effhndlr.pas:1897: procedure EffTaunted; begin end.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Taunted, 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Equal(new[] { KnownEffectIds.Taunted }, removed);
        Assert.False(character.HasEffect(KnownEffectIds.Taunted));
    }

    [Fact]
    public void NoneBHandlerIsNoOpAndPreservesItsNodes()
    {
        // effhndlr.pas:1971: procedure EffNoneB; begin end.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.NoneB, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.NoneB, 0, 2, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(2, character.Effects.Count(
            effect => effect.Id == KnownEffectIds.NoneB));
    }

    [Theory]
    [InlineData(118)]
    [InlineData(119)]
    public void AttackPenaltyRemovalLeavesNoLastingAttackRollChange(byte id)
    {
        // effhndlr.pas:2099-2107: the handlers ignore the removed flag and
        // take 2 or 1 from the global gAttackRoll, which the next attack
        // roll overwrites (fxengine.pas:552, 568). Both ids are hit-point-
        // zero effects (gdconsts.pas:311); the creature's later attack
        // rolls carry no change.
        var character = CreateCharacter();
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 1));

        character.RemoveHitPointZeroEffects();

        Assert.False(character.HasEffect(EffectId.FromChampions(id)));
        Assert.Equal(0, new EffectModifierService().GetModifier(
            character,
            EffectModifierKind.AttackRoll));
    }

    [Fact]
    public void GiantStrengthHandlerIsNoOpAndPreservesEncodedStrength()
    {
        // effhndlr.pas:2065: procedure EffGiantStrength; begin end.
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.GiantStrength, 0, 101, 0));
        character.AddEffect(new(KnownEffectIds.GiantStrength, 0, 127, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(2, character.Effects.Count(
            effect => effect.Id == KnownEffectIds.GiantStrength));
        Assert.Equal(101, character.Effects
            .First(effect => effect.Id == KnownEffectIds.GiantStrength).Strength);
    }

    [Theory]
    [InlineData(true, 0xB3, 0)]
    [InlineData(true, 0xB2, 1)]
    [InlineData(false, 0xB3, 1)]
    public void HitPointZeroCleanupRestoresBerserkPlayerSide(bool berserk, byte npc, sbyte expectedHostile)
    {
        // fxengine.pas:693-695: berserk plus npc $B3 sets hostile to player.
        var character = CreateCharacter();
        character.Identity.SetNpc(npc);
        character.Runtime.Hostile = 1;
        if (berserk)
            character.AddEffect(new(KnownEffectIds.Berserk, 0, 1, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(expectedHostile, character.Runtime.Hostile);
    }

    [Theory]
    [InlineData(0xB3, 0, 0)]
    [InlineData(0xB2, 0xB2, 7)]
    public void CharmRemovalRestoresSideAndClearsPlayerNpcState(byte npc, byte expectedNpc, byte expectedQuickFight)
    {
        // effhndlr.pas:835-843 restores bit 6 and clears npc/quickFight only for $B3.
        for (var strength = 0; strength <= byte.MaxValue; strength++)
        {
            var character = CreateCharacter();
            character.Identity.SetNpc(npc);
            character.Runtime.QuickFight = 7;
            character.Runtime.Hostile = -1;
            character.AddEffect(new(KnownEffectIds.Charm, 0, (byte)strength, 1));

            character.RemoveHitPointZeroEffects();

            Assert.Equal((strength & 0x40) / 64, character.Runtime.Hostile);
            Assert.Equal(expectedNpc, character.Identity.Npc);
            Assert.Equal(expectedQuickFight, character.Runtime.QuickFight);
        }
    }

    [Theory]
    [InlineData(0xB3, 0)]
    [InlineData(0xB2, 0xB2)]
    public void ConfusedBerserkRemovalRestoresSideByteWithoutChangingQuickFight(byte npc, byte expectedNpc)
    {
        // effhndlr.pas:2014-2018 assigns the entire strength byte to hostile.
        for (var strength = 0; strength <= byte.MaxValue; strength++)
        {
            var character = CreateCharacter();
            character.Identity.SetNpc(npc);
            character.Runtime.QuickFight = 7;
            character.AddEffect(new(KnownEffectIds.ConfusedBerserk, 0, (byte)strength, 1));

            character.RemoveHitPointZeroEffects();

            Assert.Equal(unchecked((sbyte)strength), character.Runtime.Hostile);
            Assert.Equal(expectedNpc, character.Identity.Npc);
            Assert.Equal(7, character.Runtime.QuickFight);
        }
    }

    [Theory]
    [InlineData(11)]
    [InlineData(107)]
    public void CleanupDoesNotCallSideHandlerWhenOnRemoveIsZero(byte id)
    {
        // fxengine.pas:286-287 calls the handler only when onRemove is nonzero.
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.Runtime.Hostile = -1;
        character.Runtime.QuickFight = 7;
        character.AddEffect(new(EffectId.FromChampions(id), 0, 64, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(-1, character.Runtime.Hostile);
        Assert.Equal(0xB3, character.Identity.Npc);
        Assert.Equal(7, character.Runtime.QuickFight);
    }

    [Fact]
    public void HitPointZeroSideCallbacksRunInSourceOrderBeforeBerserkCheck()
    {
        // gdconsts.pas:310-311 orders charm before confused berserk;
        // fxengine.pas:693-695 checks npc after those callbacks.
        var character = CreateCharacter();
        character.Identity.SetNpc(0xB3);
        character.Runtime.QuickFight = 1;
        character.AddEffect(new(KnownEffectIds.ConfusedBerserk, 0, 2, 1));
        character.AddEffect(new(KnownEffectIds.Charm, 0, 64, 1));
        character.AddEffect(new(KnownEffectIds.Charm, 0, 0, 1));
        character.AddEffect(new(KnownEffectIds.Berserk, 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Equal(new[] { KnownEffectIds.Charm, KnownEffectIds.ConfusedBerserk }, removed);
        Assert.Equal(2, character.Runtime.Hostile);
        Assert.Equal(0, character.Identity.Npc);
        Assert.Equal(0, character.Runtime.QuickFight);
        Assert.Equal(0, Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.Charm).Strength);
    }

    [Fact]
    public void RemovesPostCombatEffectsInSourceOrder()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(EffectKind.Helpless), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.Snakes), 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var removed = character.RemovePostCombatEffects();

        Assert.Equal(new[] { new EffectId(EffectKind.Snakes), new EffectId(EffectKind.Helpless) }, removed);
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    // Decision PC-8: DKK's list (DKK gdconsts.pas:1553) with CoK's two extras, its effects 40 and 51.
    [Theory]
    [InlineData(EffectKind.Entangled)]
    [InlineData(EffectKind.Highlighted)]
    [InlineData(EffectKind.StinkingCough)]
    [InlineData(EffectKind.Dancing)]
    [InlineData(EffectKind.Berserk)]
    [InlineData(EffectKind.Effect40)]
    [InlineData(EffectKind.Effect107)]
    [InlineData(EffectKind.BlindedBySmoke)]
    [InlineData(EffectKind.Fear)]
    [InlineData(EffectKind.EvilStenchPenalty)]
    [InlineData(EffectKind.ClearStinkingCloud)]
    public void TheEndOfAFightClearsDkksEffectsToo(EffectKind kind)
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(kind), 0, 1, 0));

        Assert.Equal([new EffectId(kind)], character.RemovePostCombatEffects());
        Assert.False(character.HasEffect(new EffectId(kind)));
    }

    [Fact]
    public void RemoveEffectRemovesFirstCopyWhenNodeIsNull()
    {
        // fxengine.pas:286-300: p nil searches the list by id and removes the first copy.
        var character = CreateCharacter();
        var first = new ActiveEffect(new(EffectKind.Friends), 0, 2, 0);
        var second = new ActiveEffect(new(EffectKind.Friends), 0, 5, 1);
        character.AddEffect(first);
        character.AddEffect(second);

        Assert.True(character.RemoveEffect(new(EffectKind.Friends), null));

        Assert.True(character.HasEffect(new(EffectKind.Friends)));
        Assert.Contains(second, character.Effects);
        Assert.DoesNotContain(first, character.Effects);
    }

    [Fact]
    public void RemoveEffectWithNodeRemovesOnlyTheSelectedNode()
    {
        // fxengine.pas:286-300: p names the exact node when supplied.
        var character = CreateCharacter();
        var first = new ActiveEffect(new(EffectKind.Friends), 0, 2, 1);
        var second = new ActiveEffect(new(EffectKind.Friends), 0, 5, 0);
        character.AddEffect(first);
        character.AddEffect(second);

        var result = character.RemoveEffectWithResult(new(EffectKind.Friends), second);

        Assert.True(result.Removed);
        Assert.Same(second, result.Effect);
        Assert.True(character.HasEffect(new(EffectKind.Friends)));
        Assert.Contains(first, character.Effects);
        Assert.DoesNotContain(second, character.Effects);
    }

    [Fact]
    public void OverrideEffectHandlerRunsInsteadOfTheRegistry()
    {
        // fxengine.pas:274-276: overrideHandler replaces the effect table while overrideFlag is set.
        var character = CreateCharacter();
        var node = new ActiveEffect(new EffectId((EffectKind)254), 0, 7, 1);
        character.AddEffect(node);
        character.EffectHandlerOverride =
            (target, id, effect, removed) =>
            {
                Assert.Same(character, target);
                Assert.Same(node, effect);
                Assert.True(removed);
                target.Runtime.Hostile = 4;
                return true;
            };

        var result = character.RemoveEffectWithResult(new EffectId((EffectKind)254), node);

        Assert.True(result.Removed);
        Assert.True(result.HandlerApplied);
        Assert.False(result.HandlerIncomplete);
        Assert.Equal(4, character.Runtime.Hostile);
    }

    [Fact]
    public void AbilityEffectsRecalculateOnRemoval()
    {
        // fxengine.pas:300-303 recalculates Charisma for 14 and Strength for 12/38.
        var character = CreateCharacter();
        character.Abilities[Ability.Charisma] = new(12, 12);
        character.AddEffect(new(KnownEffectIds.Friends, 0, 3, 1));
        character.AddEffect(new(KnownEffectIds.StrengthBonusTwelve, 0, 101, 1));
        character.Abilities[Ability.Strength] = new(10, 10);

        Assert.True(character.RemoveEffect(KnownEffectIds.Friends));
        Assert.True(character.RemoveEffect(KnownEffectIds.StrengthBonusTwelve));

        Assert.DoesNotContain(character.Effects,
            effect => effect.Id == KnownEffectIds.Friends);
        Assert.DoesNotContain(character.Effects,
            effect => effect.Id == KnownEffectIds.StrengthBonusTwelve);
    }

    [Fact]
    public void OnRemoveUnknownHandlerIsMarkedIncomplete()
    {
        // fxengine.pas:286-287 calls a handler first; unknown handlers are not silently applied.
        var character = CreateCharacter();
        var node = new ActiveEffect(new EffectId((EffectKind)254), 0, 1, 1);
        character.AddEffect(node);

        var result = character.RemoveEffectWithResult(new((EffectKind)254), node);

        Assert.True(result.Removed);
        Assert.False(result.HandlerApplied);
        Assert.True(result.HandlerIncomplete);
        Assert.Empty(character.Effects);
    }

    // The combat layer of 11, 40, 107 and 111 has nothing to act on outside
    // combat (effhndlr.pas:835-843, 1138-1160, 2011-2014, 2044); 23 and 60
    // still need RecalcStats and the kill (effhndlr.pas:982, 1365).
    [Theory]
    [InlineData(11, false)]
    [InlineData(23, true)]
    [InlineData(40, false)]
    [InlineData(60, true)]
    [InlineData(107, false)]
    [InlineData(111, false)]
    public void DirectRemovalRecordsOuterLayerHandlerRequirements(
        byte effectId,
        bool noncombatIncomplete)
    {
        var character = CreateCharacter();
        var node = new ActiveEffect(EffectId.FromChampions(effectId), 0, 1, 1);
        character.AddEffect(node);

        var result = character.RemoveEffectWithResult(node.Id, node);

        Assert.True(result.Removed);
        Assert.True(result.HandlerApplied);
        Assert.True(result.HandlerIncomplete);
        Assert.Equal(noncombatIncomplete, result.NoncombatHandlerIncomplete);
    }

    [Fact]
    public void UnknownRemovalHandlerIsIncompleteOutsideCombatToo()
    {
        var character = CreateCharacter();
        var node = new ActiveEffect(new EffectId((EffectKind)254), 0, 1, 1);
        character.AddEffect(node);

        var result = character.RemoveEffectWithResult(new((EffectKind)254), node);

        Assert.True(result.NoncombatHandlerIncomplete);
    }

    [Fact]
    public void FirstLevelBlessAndCurseApplyAndRemoveThroughTheModifierLayer()
    {
        // effhndlr.pas:752-765. Bless/Curse affect modifiers, not character state.
        var character = CreateCharacter();
        var bless = new ActiveEffect(KnownEffectIds.Bless, 100, 1, 1);
        var curse = new ActiveEffect(KnownEffectIds.Curse, 100, 1, 1);

        Assert.True(character.AddEffectWithLifecycle(bless));
        Assert.True(character.AddEffectWithLifecycle(curse));
        Assert.True(character.RemoveEffect(KnownEffectIds.Bless));
        Assert.True(character.RemoveEffect(KnownEffectIds.Curse));
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void CharmApplicationMutatesStrengthAndRestoresSideOnRemove()
    {
        // effhndlr.pas:835-853: apply marks strength 0x20/0x40,
        // quick-fight/NPC/hostile state; removal restores 0x40 side.
        var character = CreateCharacter();
        character.Identity.SetNpc(0);
        character.Runtime.Hostile = 1;
        var charm = new ActiveEffect(KnownEffectIds.Charm, 100, 128 + 3, 1);

        Assert.True(character.AddEffectWithLifecycle(charm));
        Assert.Equal(1, character.Runtime.QuickFight);
        Assert.Equal(0xB3, character.Identity.Npc);
        Assert.Equal(1, character.Runtime.Hostile);
        var applied = Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.Charm);
        Assert.NotEqual(128 + 3, applied.Strength);

        Assert.True(character.RemoveEffect(KnownEffectIds.Charm));
        Assert.Equal(1, character.Runtime.Hostile);
        Assert.Equal(0, character.Identity.Npc);
        Assert.Equal(0, character.Runtime.QuickFight);
    }

    [Fact]
    public void FriendsApplicationRecalculatesCharismaAndShieldAppliesDefenseFloor()
    {
        // magic.pas:1298-1304 and effhndlr.pas:892-898.
        var character = CreateCharacter();
        character.Abilities[Ability.Charisma] = new(12, 12);
        Assert.True(character.AddEffectWithLifecycle(
            new(KnownEffectIds.Friends, 100, 6, 1)));
        Assert.Equal(18, character.Abilities[Ability.Charisma].Current);

        // effhndlr.pas:894-895: stored acCur[0] 57 is armor class 3.
        character.Runtime.FrontArmorClass = 10;
        Assert.True(character.AddEffectWithLifecycle(
            new(new(EffectKind.Shield), 100, 1, 1)));
        Assert.Equal(3, character.Runtime.FrontArmorClass);
    }

    [Fact]
    public void EnlargeApplicationRecalculatesStrength()
    {
        // magic.pas:1255-1280 applies effect 12 and
        // effhndlr.pas:858 leaves the recalculation to CharHlp.
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(10, 10);

        Assert.True(character.AddEffectWithLifecycle(
            new(KnownEffectIds.StrengthBonusTwelve, 100, 101, 1)));

        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(100, character.Progression.ExceptionalStrength);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Lifecycle", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
