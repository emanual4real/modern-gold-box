using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCastCommandTests
{
    [Fact]
    public void SupportsEveryCampCapableSourceSpellDefinition()
    {
        var dispatcher = new CampSpellHandlerDispatcher(
            new FixedRandom(1));

        foreach (var definition in KnownSpellDefinitions.All.Where(
                     definition =>
                         definition.CombatOk is 0 or 2 &&
                         definition.Targeting is 1 or 2 or 4))
        {
            Assert.True(
                dispatcher.Supports(definition.Id),
                $"Spell {definition.Id.ChampionsNumber} has no camp handler.");
        }
    }

    [Theory]
    [InlineData(19, 17, CharacterClass.Mage)]
    [InlineData(24, 20, CharacterClass.Cleric)]
    [InlineData(29, 24, CharacterClass.Mage)]
    [InlineData(30, 25, CharacterClass.Mage)]
    [InlineData(54, 41, CharacterClass.Mage)]
    [InlineData(88, 63, CharacterClass.Mage)]
    public void AppliesPortableProtectionAndDetectionSpellFamily(
        byte spellId,
        byte effectId,
        CharacterClass characterClass)
    {
        var caster = CreateCaster(1, characterClass);
        var target = CreateCaster(2, CharacterClass.Fighter);
        caster.Spells.SetMemorized(0, SpellId.FromChampions(spellId));
        var definition = KnownSpellDefinitions.All.Single(
            spell => spell.Id.ChampionsNumber == spellId);
        var selectedTarget =
            definition.Targeting == 1 ? caster : target;

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                selectedTarget,
                SpellId.FromChampions(spellId));

        Assert.True(result.Succeeded);
        Assert.Contains(
            selectedTarget.Effects,
            effect => effect.Id == EffectId.FromChampions(effectId));
    }

    [Fact]
    public void MirrorImageUsesSourceImageCountAndCasterLevelStrength()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Spells.SetMemorized(0, new(SpellKind.MirrorImage));

        var result = new CampCastCommand(new FixedRandom(3))
            .Execute(caster, caster, new(SpellKind.MirrorImage));

        Assert.True(result.Succeeded);
        var image = Assert.Single(
            caster.Effects,
            effect =>
                effect.Id == KnownEffectIds.MirrorImage);
        Assert.Equal((byte)0x31, image.Strength);
        Assert.Equal((ushort)2, image.Duration);
    }

    [Fact]
    public void PrayerAndRadiusInvisibilityApplyToSelectedSide()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var ally = CreateCaster(2, CharacterClass.Fighter);
        caster.Spells.SetMemorized(0, new(SpellKind.Prayer));

        var prayer = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster, ally], new(SpellKind.Prayer));

        Assert.Equal(2, prayer.EffectsRemoved);
        Assert.True(caster.HasEffect(KnownEffectIds.Prayer));
        Assert.True(ally.HasEffect(KnownEffectIds.Prayer));

        var mage = CreateCaster(3, CharacterClass.Mage);
        mage.Spells.SetMemorized(0, new(SpellKind.InvisibilityRadius));
        var mageAlly = CreateCaster(4, CharacterClass.Fighter);
        var invisible = new CampCastCommand(new FixedRandom(1))
            .Execute(mage, [mage, mageAlly], new(SpellKind.InvisibilityRadius));

        Assert.Equal(2, invisible.EffectsRemoved);
        Assert.True(mage.HasEffect(KnownEffectIds.Invisibility));
        Assert.True(mageAlly.HasEffect(KnownEffectIds.Invisibility));
    }

    [Fact]
    public void HasteCancelsSlowBeforeApplyingAndHonorsCasterLevelCap()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        var slowed = CreateCaster(2, CharacterClass.Fighter);
        slowed.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));
        var uncapped = CreateCaster(3, CharacterClass.Fighter);
        caster.Spells.SetMemorized(0, new(SpellKind.Haste));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [slowed, uncapped],
                new(SpellKind.Haste));

        Assert.Equal(0, result.EffectsRemoved);
        Assert.False(slowed.HasEffect(KnownEffectIds.Slowed));
        Assert.False(slowed.HasEffect(KnownEffectIds.Hasted));
        Assert.False(uncapped.HasEffect(KnownEffectIds.Hasted));
    }

    /// <summary>
    /// magic.pas:1771-1791 HasteSlowLogic through SpellHaste (lines
    /// 1793-1796), caster level 3. In list order: the hostile target is
    /// dropped without spending the budget; the slowed ally spends one and
    /// is only cured ('is Cured', fxengine.pas:712); the caster and the
    /// next ally spend the rest; the last ally is past the budget.
    /// ResolveSpell gives the kept two Haste at caster-level strength with
    /// 'is Hasted'; condition 18's EffHasted (effhndlr.pas:1124-1132) then
    /// sets $10, prints 'ages' and adds a year to each.
    /// </summary>
    [Fact]
    public void HasteFollowsHasteSlowLogicAndAges()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        caster.Spells.SetMemorized(0, new(SpellKind.Haste));
        var hostile = CreateCaster(2, CharacterClass.Fighter);
        hostile.Runtime.Hostile = 1;
        var slowed = CreateCaster(3, CharacterClass.Fighter);
        slowed.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));
        var ally = CreateCaster(4, CharacterClass.Fighter);
        var late = CreateCaster(5, CharacterClass.Fighter);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [hostile, slowed, caster, ally, late], new(SpellKind.Haste));

        Assert.Equal(
            [
                "Caster 1 casts Haste",
                "Caster 3 is Cured",
                "Caster 1 is Hasted",
                "Caster 4 is Hasted",
                "Caster 1 ages",
                "Caster 4 ages",
            ],
            result.PresentationEvents!.Select(e => e.Text));
        foreach (var hasted in new[] { caster, ally })
        {
            var effect = Assert.Single(hasted.Effects);
            Assert.Equal(KnownEffectIds.Hasted, effect.Id);
            Assert.Equal(0x13, effect.Strength);
            Assert.Equal(1, hasted.Identity.Age);
        }
        Assert.Empty(hostile.Effects);
        Assert.Empty(slowed.Effects);
        Assert.Empty(late.Effects);
        Assert.Equal(0, late.Identity.Age);
        Assert.Equal(2, result.EffectsRemoved);
    }

    /// <summary>
    /// fxengine.pas:1042-1045 AddEffectWithMessage: condition 9 stops the
    /// effect ('is Unaffected'): Minor Globe for a level 3 spell, or the
    /// magic resistance roll (fxengine.pas:348-365). With no Hasted node,
    /// condition 18 prints no 'ages'.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HasteConditionNineLeavesTargetUnaffected(bool minorGlobe)
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Spells.SetMemorized(0, new(SpellKind.Haste));
        var target = CreateCaster(2, CharacterClass.Fighter);
        if (minorGlobe)
        {
            target.AddEffect(new(KnownEffectIds.MinorGlobe, 10, 0, 0));
        }
        else
        {
            target.Runtime.MagicResistance = 10;
        }

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [target], new(SpellKind.Haste));

        Assert.Equal(
            ["Caster 1 casts Haste", "Caster 2 is Unaffected"],
            result.PresentationEvents!.Select(e => e.Text));
        Assert.False(target.HasEffect(KnownEffectIds.Hasted));
        Assert.Equal(0, target.Identity.Age);
    }

    /// <summary>
    /// magic.pas:1189-1192 SpellBless through ResolveSpell: condition 9
    /// is more than Minor Globe. Magic resistance (fxengine.pas:348-365,
    /// chance resistance + (11 - caster level) * 5) and Cancel Damage
    /// (effect 59) each leave a target 'is Unaffected'
    /// (fxengine.pas:1042-1045).
    /// </summary>
    [Fact]
    public void BlessConditionNineIsMoreThanMinorGlobe()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        caster.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        var resistant = CreateCaster(2, CharacterClass.Fighter);
        resistant.Runtime.MagicResistance = 10;
        var cancelled = CreateCaster(3, CharacterClass.Fighter);
        cancelled.AddEffect(new(KnownEffectIds.CancelDamage, 10, 0, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster, resistant, cancelled], new(SpellKind.BlessCleric));

        Assert.Equal(
            [
                "Caster 1 is Blessed",
                "Caster 2 is Unaffected",
                "Caster 3 is Unaffected",
            ],
            TargetMessages(result));
        Assert.True(caster.HasEffect(KnownEffectIds.Bless));
        Assert.False(resistant.HasEffect(KnownEffectIds.Bless));
        Assert.False(cancelled.HasEffect(KnownEffectIds.Bless));
    }

    /// <summary>
    /// Each plain ResolveSpell handler passes its own message: SpellShield
    /// (magic.pas:1317), SpellResistFire (1366), SpellInvisibility (1418),
    /// and SpellProtection (1224).
    /// </summary>
    [Theory]
    [InlineData(19, CharacterClass.Mage, "is shielded")]
    [InlineData(24, CharacterClass.Cleric, "is fire resistant")]
    [InlineData(30, CharacterClass.Mage, "is invisible")]
    [InlineData(54, CharacterClass.Mage, "is protected")]
    public void ResolveSpellHandlersUseTheirOwnMessage(
        byte spell,
        CharacterClass characterClass,
        string message)
    {
        var caster = CreateCaster(1, characterClass);
        caster.Spells.SetMemorized(0, SpellId.FromChampions(spell));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, SpellId.FromChampions(spell));

        Assert.Equal([$"Caster 1 {message}"], TargetMessages(result));
        Assert.True(caster.HasEffect(new(
            KnownSpellDefinitions.All.Single(d => d.Id == SpellId.FromChampions(spell)).Effect)));
    }

    /// <summary>
    /// magic.pas:2278-2281 SpellImmuneBreath: ResolveSpell with an empty
    /// message, so the effect is added and nothing prints
    /// (fxengine.pas:1051).
    /// </summary>
    [Fact]
    public void ImmuneBreathPrintsNothing()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var item = CreateScroll(new(SpellKind.Spell95), id: 11);
        caster.AddItem(item);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster], new(SpellKind.Spell95), SpellCastSource.FromItem(item));

        Assert.True(result.Succeeded, result.FailureReason);
        Assert.Empty(TargetMessages(result));
        Assert.True(caster.HasEffect(new(
            KnownSpellDefinitions.All.Single(d => d.Id == new SpellId(SpellKind.Spell95)).Effect)));
    }

    /// <summary>
    /// magic.pas:1255-1280 SpellEnlarge and 1282-1296 SpellReduce never
    /// run condition 9, so a Minor Globe does not stop them. Enlarge's
    /// failure prints a lowercase 'is unaffected' (line 1279); Reduce
    /// prints only on success (line 1294).
    /// </summary>
    [Fact]
    public void EnlargeAndReduceIgnoreMinorGlobe()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Spells.SetMemorized(0, new(SpellKind.Enlarge));
        caster.Spells.SetMemorized(1, new(SpellKind.Reduce));
        var target = CreateCaster(2, CharacterClass.Fighter);
        target.Abilities[Ability.Strength] = new(10, 10);
        target.AddEffect(new(KnownEffectIds.MinorGlobe, 10, 0, 0));
        var strong = CreateCaster(3, CharacterClass.Fighter);
        strong.Abilities[Ability.Strength] = new(19, 19);

        var enlarged = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.Enlarge));
        caster.Spells.SetMemorized(0, new(SpellKind.Enlarge));
        var unaffected = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, strong, new(SpellKind.Enlarge));
        var reduced = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.Reduce));
        var nothing = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.Reduce));

        Assert.Equal(["Caster 2 is stronger"], TargetMessages(enlarged));
        Assert.Equal(["Caster 3 is unaffected"], TargetMessages(unaffected));
        Assert.Equal(["Caster 2 has been reduced"], TargetMessages(reduced));
        Assert.Empty(TargetMessages(nothing));
        Assert.False(target.HasEffect(KnownEffectIds.StrengthBonusTwelve));
    }

    /// <summary>
    /// magic.pas:1933-1937 SpellPotionOfSpeed: RemoveEffectWithMessage
    /// prints 'is Cured' (fxengine.pas:712); otherwise ResolveSpell with
    /// 'is Speedy'.
    /// </summary>
    [Fact]
    public void PotionOfSpeedCuresSlowOrIsSpeedy()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        caster.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));
        var first = CreateScroll(new(SpellKind.Spell57), id: 11);
        var second = CreateScroll(new(SpellKind.Spell57), id: 12);
        caster.AddItem(first);
        caster.AddItem(second);

        var cured = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster], new(SpellKind.Spell57), SpellCastSource.FromItem(first));
        var speedy = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster], new(SpellKind.Spell57), SpellCastSource.FromItem(second));

        Assert.Equal(["Caster 1 is Cured"], TargetMessages(cured));
        Assert.Equal(["Caster 1 is Speedy"], TargetMessages(speedy));
        Assert.False(caster.HasEffect(KnownEffectIds.Slowed));
        Assert.True(caster.HasEffect(KnownEffectIds.Hasted));
    }

    /// <summary>
    /// magic.pas:2184-2194 SpellFireShield: two AddEffectWithMessage calls
    /// on curChar, each with condition 9; magic resistance stops both
    /// with 'is Unaffected'.
    /// </summary>
    [Fact]
    public void FireShieldRunsConditionNineOnEachEffect()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Runtime.MagicResistance = 10;
        caster.Spells.SetMemorized(0, new(SpellKind.FireShield));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster],
                new(SpellKind.FireShield),
                decision: new(FireShieldHot: true));

        Assert.Equal(
            ["Caster 1 is Unaffected", "Caster 1 is Unaffected"],
            TargetMessages(result));
        Assert.Empty(caster.Effects);
    }

    [Fact]
    public void SpiritualHammerAddsTimedEffectAndGeneratedItem()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        caster.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.SpiritualHammer));

        Assert.True(result.Succeeded);
        // magic.pas:1410-1414: ResolveSpell(spell, 0, True, ...) gives the
        // caster level (1) as strength, durPerLevel 1, and onRemove 1.
        Assert.Equal(
            new ActiveEffect(KnownEffectIds.SpiritualHammer, 1, 1, 1),
            caster.Effects.Single(effect =>
                effect.Id == KnownEffectIds.SpiritualHammer));
        Assert.Contains(
            caster.Inventory,
            item =>
                item.Type == KnownItemTypes.SpiritualHammer &&
                item.ThirdNameId == 121);
        // effhndlr.pas:980: handler 23 prints 'Gains an item'.
        Assert.EndsWith(
            " Gains an item",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// effhndlr.pas:954: a caster that already holds the hammer keeps that
    /// item and gains no message.
    /// </summary>
    [Fact]
    public void SpiritualHammerKeepsExistingHammerSilently()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var hammer = SpiritualHammerService.EnsureItem(caster, null);
        caster.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.SpiritualHammer));

        Assert.True(result.Succeeded);
        Assert.Same(hammer, SpiritualHammerService.FindItem(caster));
        Assert.Single(
            caster.Inventory,
            item => item.Type == KnownItemTypes.SpiritualHammer);
        Assert.Empty(TargetMessages(result));
    }

    /// <summary>
    /// A Minor Globe cancels the level-2 effect ('is Unaffected',
    /// fxengine.pas:1042-1045), but handler 23 still runs afterwards
    /// (magic.pas:1413) and grants the hammer.
    /// </summary>
    [Fact]
    public void SpiritualHammerGrantsHammerThroughMinorGlobe()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        caster.AddEffect(new(KnownEffectIds.MinorGlobe, 9, 3, 0));
        caster.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.SpiritualHammer));

        Assert.True(result.Succeeded);
        Assert.False(caster.HasEffect(KnownEffectIds.SpiritualHammer));
        Assert.NotNull(SpiritualHammerService.FindItem(caster));
        var messages = TargetMessages(result);
        Assert.Equal(2, messages.Length);
        Assert.EndsWith(" is Unaffected", messages[0]);
        Assert.EndsWith(" Gains an item", messages[1]);
    }

    private static string[] TargetMessages(CampCastResult result) =>
        (result.PresentationEvents ?? [])
            .Where(presentation =>
                presentation.Kind ==
                SpellPresentationEventKind.TargetMessage)
            .Select(presentation => presentation.Text!)
            .ToArray();

    [Fact]
    public void PortableItemSpellWrappersApplySourceState()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var speedScroll = CreateScroll(new(SpellKind.Spell57), id: 11);
        caster.AddItem(speedScroll);
        caster.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));

        var speed = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster],
                new(SpellKind.Spell57),
                SpellCastSource.FromItem(speedScroll));

        Assert.True(speed.Succeeded);
        Assert.False(caster.HasEffect(KnownEffectIds.Slowed));

        var healingScroll = CreateScroll(new(SpellKind.Spell62), id: 12);
        caster.AddItem(healingScroll);
        caster.CurrentHitPoints = 2;
        var healing = new CampCastCommand(new FixedRandom(2))
            .Execute(
                caster,
                [caster],
                new(SpellKind.Spell62),
                SpellCastSource.FromItem(healingScroll));

        Assert.True(healing.Succeeded);
        Assert.Equal(8, caster.CurrentHitPoints);

        var dustScroll = CreateScroll(new(SpellKind.ReflectSpellItem), id: 13);
        caster.AddItem(dustScroll);
        var dust = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster],
                new(SpellKind.ReflectSpellItem),
                SpellCastSource.FromItem(dustScroll));

        Assert.True(dust.Succeeded);
        Assert.True(caster.HasEffect(new EffectId(EffectKind.ReflectSpell)));
    }

    [Fact]
    public void OrdinaryChargedItemCastsAndIsConsumedThroughInventoryService()
    {
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(
                    9,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0xff,
                    0)),
        ]);
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var item = new Item(
            new(20),
            "Potion of Speed",
            new(1),
            new StandardItemData(1, 57, 0));
        caster.AddItem(item);
        caster.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));
        var itemUse = new ItemUseService(
            new ItemInventoryService(
                new CharacterInventoryCalculator(baseItems)));

        var result = new CampCastCommand(
            new FixedRandom(1),
            itemUse).Execute(
            caster,
            [caster],
            new(SpellKind.Spell57),
            SpellCastSource.FromItem(item));

        Assert.True(result.Succeeded);
        Assert.False(caster.HasEffect(KnownEffectIds.Slowed));
        Assert.DoesNotContain(item, caster.Inventory);
    }

    [Fact]
    public void RestorationPreservesSourceNoOpBehavior()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        caster.Spells.SetMemorized(0, new(SpellKind.Restoration));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.Restoration));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.EffectsRemoved);
        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void StrengthUsesTargetHitDieRollAndRecalculatesAbility()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        var target = CreateCaster(2, CharacterClass.Fighter);
        target.Abilities[Ability.Strength] = new(16, 16);
        target.Progression.BaseExceptionalStrength = 0;
        caster.Spells.SetMemorized(0, new(SpellKind.Strength));

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.Strength));

        Assert.True(result.Succeeded);
        var effect = Assert.Single(
            target.Effects,
            candidate => candidate.Id == KnownEffectIds.StrengthBonus);
        Assert.Equal((byte)102, effect.Strength);
        Assert.Equal(18, target.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void GiantStrengthUsesDeterministicStrength21Encoding()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var scroll = CreateScroll(new(SpellKind.Spell59), id: 14);
        caster.AddItem(scroll);
        caster.Abilities[Ability.Strength] = new(10, 10);

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(
                caster,
                [caster],
                new(SpellKind.Spell59),
                SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        var effect = Assert.Single(
            caster.Effects,
            candidate => candidate.Id == KnownEffectIds.GiantStrength);
        Assert.Equal((ushort)60, effect.Duration);
        Assert.Equal((byte)121, effect.Strength);
        Assert.Equal(21, caster.Abilities[Ability.Strength].Current);
        Assert.Equal(
            ["Caster 1 is stronger"],
            result.PresentationEvents!.Select(e => e.Text));
    }

    /// <summary>
    /// magic.pas:1957-1959 with fxengine.pas:757-762: base Strength 21 is
    /// not below 21, so 'is stronger' is not printed, but the effect is
    /// still added.
    /// </summary>
    [Fact]
    public void GiantStrengthOnStrength21TargetAddsEffectSilently()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var scroll = CreateScroll(new(SpellKind.Spell59), id: 14);
        caster.AddItem(scroll);
        caster.Abilities[Ability.Strength] = new(21, 21);

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(
                caster,
                [caster],
                new(SpellKind.Spell59),
                SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.Empty(result.PresentationEvents ?? []);
        Assert.Single(
            caster.Effects,
            candidate => candidate.Id == KnownEffectIds.GiantStrength);
    }

    [Fact]
    public void DispelMagicRollsTimedEffectsAndPreservesPermanentStrength()
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var target = CreateCaster(2, CharacterClass.Fighter);
        target.AddEffect(new(new(EffectKind.Effect24), 10, 1, 0));
        target.AddEffect(new(new(EffectKind.Effect24), 10, 255, 0));
        caster.Spells.SetMemorized(0, new(SpellKind.DispelMagic));

        var result = new CampCastCommand(new FixedRandom(50))
            .Execute(caster, target, new(SpellKind.DispelMagic));

        Assert.True(result.Succeeded, result.FailureReason);
        Assert.Equal(1, result.EffectsRemoved);
        Assert.Single(
            target.Effects,
            effect => effect.Id == new EffectId(EffectKind.Effect24));
    }

    [Fact]
    public void DispelMagicRemovingCoughingLeavesTheArmorClassInCamp()
    {
        // magic.pas:1650 RemoveEffect runs EffCoughing, which outside a
        // fight only recalculates (EH-3, user 2026-12-24). Without an item
        // catalog the stored armor class stays.
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var target = CreateCaster(2, CharacterClass.Fighter);
        target.Runtime.RearArmorClass = 5;
        target.AddEffect(new(KnownEffectIds.Coughing, 3, 1, 1));
        caster.Spells.SetMemorized(0, new(SpellKind.DispelMagic));

        var result = new CampCastCommand(new FixedRandom(50))
            .Execute(caster, target, new(SpellKind.DispelMagic));

        Assert.True(result.Succeeded, result.FailureReason);
        Assert.Equal(1, result.EffectsRemoved);
        Assert.False(target.HasEffect(KnownEffectIds.Coughing));
        Assert.Equal(5, target.Runtime.RearArmorClass);
    }

    [Theory]
    [InlineData(true, 50)]
    [InlineData(false, 54)]
    public void FireShieldUsesExplicitFlameChoice(
        bool hot,
        byte elementEffect)
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Spells.SetMemorized(0, new(SpellKind.FireShield));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster],
                new(SpellKind.FireShield),
                decision: new(FireShieldHot: hot));

        Assert.True(result.Succeeded);
        Assert.True(caster.HasEffect(EffectId.FromChampions(elementEffect)));
        Assert.True(caster.HasEffect(new EffectId(EffectKind.ShockAttacker)));
    }

    [Fact]
    public void FireShieldWithoutChoiceIsNotConsumed()
    {
        var caster = CreateCaster(1, CharacterClass.Mage);
        caster.Spells.SetMemorized(0, new(SpellKind.FireShield));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, [caster], new(SpellKind.FireShield));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Theory]
    [InlineData(36)]
    [InlineData(75)]
    [InlineData(90)]
    public void ReconstructedEmptyCampSpellsRemainNoOps(byte spellId)
    {
        var caster = CreateCaster(1, CharacterClass.Cleric);
        var scroll = CreateScroll(SpellId.FromChampions(spellId));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster],
                SpellId.FromChampions(spellId),
                SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.Empty(caster.Effects);
        Assert.Empty(caster.Inventory);
    }

    [Fact]
    public void BlessAppliesToAllSelectedPartyMembers()
    {
        var caster = CreateCharacter(1);
        var second = CreateCharacter(2);
        caster.Spells.SetMemorized(0, new(SpellKind.BlessCleric));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(
                caster,
                [caster, second],
                new(SpellKind.BlessCleric));

        Assert.True(result.Succeeded);
        Assert.Single(caster.Effects, effect =>
            effect.Id == KnownEffectIds.Bless &&
            effect.Duration == 6);
        Assert.Single(second.Effects, effect =>
            effect.Id == KnownEffectIds.Bless &&
            effect.Duration == 6);
    }

    [Fact]
    public void CombatOnlyItemUseAcceptedOutsideCombatSpendsTheItem()
    {
        // magic.pas:926-928 CastSpell: Yes to "Use it?" sets sel True
        // without casting; viewchar.pas:812-813 UseItem then removes the
        // spell from the scroll, and a scroll with no spells left goes.
        // SOURCE DEFECT: the spell is spent with no effect.
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var scroll = CreateScroll(new(SpellKind.BurningHands));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(SpellKind.BurningHands),
            SpellCastSource.FromItem(scroll),
            new(AcceptCombatOnlyItem: true));

        Assert.False(result.Succeeded);
        Assert.True(result.CombatOnlyItemAccepted);
        Assert.Empty(caster.Inventory);
    }

    [Fact]
    public void MemorizedCombatOnlySpellCanBeLostOnPrompt()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.BurningHands));
        caster.Abilities[Ability.Intelligence] = new(9, 9);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(SpellKind.BurningHands),
            decision: new(LoseCombatOnlySpell: true));

        Assert.False(result.Succeeded);
        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void ScrollCastConsumesLastMatchingEntryWithoutTouchingMemorizedSpells()
    {
        // viewchar.pas:806-814 and magic.pas:2588-2604: item casts use the
        // scroll and remove the last matching slot after a successful cast.
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var scroll = CreateScroll(new(SpellKind.CureLightWounds), new(SpellKind.CureLightWounds));
        caster.AddItem(scroll);
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8)).Execute(
            caster,
            [target],
            new(SpellKind.CureLightWounds),
            SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
        var data = Assert.IsType<ScrollData>(scroll.Variant);
        Assert.Equal(3, data.First.Spell.ChampionsNumber);
        Assert.Equal(0, data.Second.Spell.ChampionsNumber);
        var message = Assert.Single(
            result.PresentationEvents!);
        Assert.Equal(
            SpellPresentationEventKind.TargetMessage,
            message.Kind);
        Assert.Contains("is fully healed", message.Text);
    }

    [Fact]
    public void FinalScrollSpellRemovesScrollAfterSuccessfulCast()
    {
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        var scroll = CreateScroll(new(SpellKind.CureLightWounds));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(2)).Execute(
            caster,
            [caster],
            new(SpellKind.CureLightWounds),
            SpellCastSource.FromItem(scroll));

        Assert.True(result.Succeeded);
        Assert.Empty(caster.Inventory);
    }

    [Fact]
    public void ScrollReadAlreadyCheckedIsNotRolledAgain()
    {
        // viewchar.pas:796-804: UseItem makes the class/thief check
        // before CastSpell; a caller that made it passes it on, and the
        // cast neither rolls nor refuses a reader without the classes.
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            0);
        var scroll = CreateScroll(new(SpellKind.CureLightWounds));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(100)).Execute(
            caster,
            [caster],
            new(SpellKind.CureLightWounds),
            SpellCastSource.FromItem(scroll),
            new(ScrollReadChecked: true));

        Assert.True(result.Succeeded);
        Assert.False(result.ScrollReadFailed);
    }

    [Fact]
    public void FailedScrollCastDoesNotConsumeScroll()
    {
        var caster = CreateCharacter(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            0);
        caster.Progression.SetClassLevel((int)CharacterClass.Thief, 10);
        var scroll = CreateScroll(new(SpellKind.CureLightWounds));
        caster.AddItem(scroll);

        var result = new CampCastCommand(new FixedRandom(76)).Execute(
            caster,
            [caster],
            new(SpellKind.CureLightWounds),
            SpellCastSource.FromItem(scroll));

        Assert.False(result.Succeeded);
        // viewchar.pas:803-804: the failed read is the "oops!" branch.
        Assert.True(result.ScrollReadFailed);
        Assert.Single(caster.Inventory);
        Assert.Equal(
            3,
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell.ChampionsNumber);
    }

    [Fact]
    public void TargetingOneRejectsAPartyMemberOtherThanCaster()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.DetectMagicCleric));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.DetectMagicCleric));

        Assert.False(result.Succeeded);
        Assert.Contains("targets the caster", result.FailureReason);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void CuresTargetAndConsumesOneMemorizedSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        caster.Spells.SetMemorized(1, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8)).Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.True(result.Succeeded);
        Assert.Equal(5, result.HealingApplied);
        Assert.Equal(10, target.CurrentHitPoints);
        Assert.Single(caster.Spells.Memorized, spell => spell is { Pending: false });
        Assert.Collection(
            result.PresentationEvents!,
            message =>
                Assert.Contains(
                    "casts Cure Light Wounds",
                    message.Text),
            message =>
            {
                Assert.Equal(
                    SpellPresentationEventKind.TargetMessage,
                    message.Kind);
                Assert.Contains(
                    "is fully healed",
                    message.Text);
            });
    }

    [Fact]
    public void CureOnAnUnhurtTargetSaysItIsFullyHealed()
    {
        // fxengine.pas:1066 RestoreHitPoints with a False flag heals an unhurt creature, and charhlp.pas:1043 announces it.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = target.MaximumHitPoints;

        var result = new CampCastCommand(new FixedRandom(1)).Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.Equal($"{target.Identity.Name} is fully healed", result.PresentationEvents![^1].Text);
    }

    [Fact]
    public void NeutralizePoisonOnAnUnpoisonedTargetSaysItIsUnaffected()
    {
        // magic.pas:SpellNeutralizePoison (CoK 2005-2024).
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.NeutralizePoison));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1)).Execute(caster, target, new(SpellKind.NeutralizePoison));

        Assert.Equal($"{target.Identity.Name} is unaffected", result.PresentationEvents![^1].Text);
    }

    [Fact]
    public void DeityFourCureLightRollsTwiceItsDie()
    {
        var caster = CreateCharacter(1);
        caster.Identity.Deity = 4;
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2);
        target.MaximumHitPoints = 50;
        target.CurrentHitPoints = 1;

        var result = new CampCastCommand(new FixedRandom(4)).Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.Equal(8, result.HealingApplied);
    }

    [Fact]
    public void DeityFourCureSeriousAddsAThirdDie()
    {
        var caster = CreateCharacter(1);
        caster.Identity.Deity = 4;
        caster.Spells.SetMemorized(0, new(SpellKind.CureSeriousWounds));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.CureSeriousWounds));

        Assert.Equal(7, result.HealingApplied);
    }

    [Fact]
    public void CureCriticalHealsThreeDiceAndThree()
    {
        // DECIDED (user, 2026-12-24, MG-1): DKK magic.pas:2227-2236.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureCriticalWounds));
        var target = CreateCharacter(2);
        target.MaximumHitPoints = 50;
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.CureCriticalWounds));

        Assert.True(result.Succeeded);
        Assert.Equal(9, result.HealingApplied);
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null or { Pending: true }));
    }

    [Fact]
    public void InvisibilityToAnimalsAddsDarkQueensEffectInCamp()
    {
        // DECIDED (user, 2026-12-25): DKK magic.pas:2325-2328 with DQK's effect.
        var caster = CreateCaster(1, CharacterClass.Ranger);
        caster.Progression.SetClassLevel((int)CharacterClass.Ranger, 9);
        caster.Spells.SetMemorized(0, new(SpellKind.InvisibilityToAnimals));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(20))
            .Execute(caster, target, new(SpellKind.InvisibilityToAnimals));

        Assert.True(result.Succeeded);
        Assert.True(target.HasEffect(new EffectId(EffectKind.InvisibleToAnimals)));
    }

    [Fact]
    public void RaiseDeadRestoresOneHitPointAndTakesConstitution()
    {
        // DECIDED (user, 2026-12-24, MG-1): DKK magic.pas:2265-2284.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RaiseDead));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Constitution] = new(12, 12);
        target.Status = CreatureStatus.Dead;
        target.InPlay = false;
        target.CurrentHitPoints = 0;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.RaiseDead));

        Assert.True(result.Succeeded);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(11, target.Abilities[Ability.Constitution].Base);
    }

    [Fact]
    public void HealingBringsUnconsciousOutOfPlayCharacterBack()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2);
        target.Status = CreatureStatus.Unconscious;
        target.InPlay = false;
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.Equal(2, result.HealingApplied);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
    }

    [Fact]
    public void PendingSpellIsNotCastable()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(SpellKind.CureLightWounds));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void RandomDispelMagicMiscastsHalfTheTimeWithoutConsumingOrRemovingInvisibility()
    {
        // magic.pas:929-936 rolls 1d2 after the target checks and preserves the
        // spell and all effects when the roll is one.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        caster.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.False(result.Succeeded);
        Assert.Contains("miscasts", result.FailureReason);
        Assert.Contains("miscasts", Assert.Single(result.PresentationEvents!).Text);
        Assert.NotNull(caster.Spells.Memorized[0]);
        Assert.True(caster.HasEffect(KnownEffectIds.Invisibility));
    }

    [Fact]
    public void RandomDispelMagicAllowsOtherHalfOfRolls()
    {
        // magic.pas:929-936: FxEngine.RollDice(1, 2) only fails on one.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        caster.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.True(result.Succeeded);
        Assert.Equal(7, target.CurrentHitPoints);
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null or { Pending: true }));
    }

    [Fact]
    public void SuccessfulCastRemovesEveryInvisibilityCopyBeforeDispatch()
    {
        // magic.pas:962-970 removes all effect 25 nodes, consumes one
        // memorized spell, then calls spellDispatch.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        caster.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(2))
            .Execute(caster, target, new(SpellKind.CureLightWounds));

        Assert.True(result.Succeeded);
        Assert.False(caster.HasEffect(KnownEffectIds.Invisibility));
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null or { Pending: true }));
        Assert.Equal(7, target.CurrentHitPoints);
    }

    [Fact]
    public void CombatOnlySpellIsRejectedOutsideCombatWithoutConsumingIt()
    {
        // magic.pas:918-930 offers only Lose it / Use it for targeting mode
        // zero outside combat. The portable command exposes no discard UI, so
        // it fails closed until the caller supplies that interaction.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CauseLightWounds));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.CauseLightWounds));

        Assert.False(result.Succeeded);
        Assert.Contains("outside combat", result.FailureReason);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void AnimatedCasterCannotCast()
    {
        var caster = CreateCharacter(1);
        caster.Status = CreatureStatus.Animated;
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(SpellKind.CureLightWounds));

        Assert.False(result.Succeeded);
        Assert.Contains("no condition", result.FailureReason);
    }

    [Fact]
    public void CureBlindnessRemovesFirstBlindEffectAndConsumesSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureBlindness));
        var target = CreateCharacter(2);
        target.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        target.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.CureBlindness));

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.EffectsRemoved);
        Assert.Single(target.Effects);
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null or { Pending: true }));
        // magic.pas:1562-1563 and fxengine.pas:712: after the cast line,
        // 'is Cured', then 'can see'.
        Assert.Equal(
            [
                $"{caster.Identity.Name} casts Cure Blindness",
                $"{target.Identity.Name} is Cured",
                $"{target.Identity.Name} can see",
            ],
            result.PresentationEvents!.Select(e => e.Text));
    }

    [Fact]
    public void CureDiseaseRemovesDiseaseDamageAndHelplessEffects()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureDisease));
        var target = CreateCharacter(2);
        // magic.pas:1575-1586 suppresses removal handlers and recalculates Strength.
        target.Abilities[Ability.Strength] = new(16, 3);
        target.AddEffect(new(KnownEffectIds.Diseased, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.CureDisease));

        Assert.True(result.Succeeded);
        Assert.Equal(4, result.EffectsRemoved);
        Assert.Empty(target.Effects);
        Assert.Equal(16, target.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void CureDiseaseDoesNotRemoveOtherDiseaseEffectsWithoutStrengthEffect()
    {
        // magic.pas:1578-1585 guards 44/31 removal and Strength recalculation on effect 43.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureDisease));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(16, 3);
        target.AddEffect(new(KnownEffectIds.Diseased, 60, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));

        var result = new CampCastCommand(new FixedRandom(1)).Execute(caster, target, new(SpellKind.CureDisease));

        Assert.Equal(1, result.EffectsRemoved);
        Assert.Equal(3, target.Abilities[Ability.Strength].Current);
        Assert.True(target.HasEffect(KnownEffectIds.DiseaseHitPoints));
        Assert.True(target.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void CureDiseaseFailsExplicitlyDuringStrengthRecalculationForUnsupportedEquipment()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.CureDisease));
        var target = CreateCharacter(2);
        target.AddEffect(new(KnownEffectIds.Diseased, 10, 1, 1));
        target.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        target.AddItem(new(new(1), "Synthetic", new(1), new UnsupportedVariant()) { Equipped = true });

        Assert.Throws<ArgumentException>(
            () => new CampCastCommand(new FixedRandom(1))
                .Execute(caster, target, new(SpellKind.CureDisease)));

        Assert.Empty(target.Effects);
        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void SlowPoisonRevivesPoisonedTargetAndStartsTimers()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.SlowPoison));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;
        target.Status = CreatureStatus.Dead;
        target.InPlay = false;
        target.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.SlowPoison));

        Assert.True(result.Succeeded);
        Assert.True(result.TargetRestored);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
        Assert.Contains(target.Effects, effect =>
            effect.Id == KnownEffectIds.SlowPoison && effect.Duration == 3_780);
        Assert.Contains(target.Effects, effect =>
            effect.Id == KnownEffectIds.PoisonDamage && effect.Duration == 10);
    }

    [Fact]
    public void NeutralizePoisonClearsAllPoisonEffectsAndRestoresTarget()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.NeutralizePoison));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 0;
        target.Status = CreatureStatus.Dead;
        target.InPlay = false;
        target.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        target.AddEffect(new(KnownEffectIds.SlowPoison, 30, 1, 1));
        target.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.NeutralizePoison));

        Assert.True(result.Succeeded);
        Assert.True(result.TargetRestored);
        // magic.pas:SpellNeutralizePoison: the poison, the slow poison and its poison damage all go.
        Assert.Equal(3, result.EffectsRemoved);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, target.Status);
        Assert.True(target.InPlay);
        Assert.Empty(target.Effects);
    }

    [Fact]
    public void UnaffectedStatusCastStillConsumesSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.EffectsRemoved);
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null or { Pending: true }));
    }

    [Fact]
    public void RemoveCurseUnequipsFirstCursedItemWhenNoCurseEffectExists()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);
        var first = CreateCursedItem(1);
        var second = CreateCursedItem(2);
        target.AddItem(first);
        target.AddItem(second);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.EffectsRemoved);
        Assert.Equal(1, result.ItemsUnequipped);
        Assert.False(first.Equipped);
        Assert.True(second.Equipped);
    }

    [Fact]
    public void RemoveCurseCallsSpecialItemCallbackAndRecalculatesAbilities()
    {
        // magic.pas:1722-1727: a cursed special item is unequipped, its
        // special-effect handler is called with removed=true, then all six
        // abilities are recalculated.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(10, 22);
        target.Abilities[Ability.Constitution] = new(16, 17);
        var item = new Item(
            new(1),
            "Cursed strength item",
            new(1),
            new StandardItemData(0, 4, 0x85))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.ItemsUnequipped);
        Assert.False(item.Equipped);
        Assert.Equal(10, target.Abilities[Ability.Strength].Current);
        Assert.Equal(16, target.Abilities[Ability.Constitution].Current);
    }

    [Fact]
    public void RemoveCurseSpecialItemEffectCanRemoveGrantedEffect()
    {
        // magic.pas:1722-1727 dispatches kind 0/2 against the item effect.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);
        var item = new Item(
            new(1),
            "Cursed detect item",
            new(1),
            new StandardItemData(0, KnownEffectIds.DetectInvisibility.ChampionsNumber, 0x82))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);
        target.AddEffect(new(KnownEffectIds.DetectInvisibility, 0, 255, 1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.True(result.Succeeded);
        Assert.False(item.Equipped);
        Assert.False(target.HasEffect(KnownEffectIds.DetectInvisibility));
    }

    [Fact]
    public void RemoveCurseRunsImplementedItemRemovalCallback()
    {
        // magic.pas:1722-1727 removes through the override item callback, then
        // the granted effect's normal handler runs before all abilities recalc.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);
        target.Abilities[Ability.Strength] = new(10, 20);
        target.Progression.BaseExceptionalStrength = 0;
        var item = new Item(
            new(1),
            "Cursed strength effect",
            new(1),
            new StandardItemData(
                0,
                KnownEffectIds.StrengthBonusTwelve.ChampionsNumber,
                0x82))
        {
            Cursed = true,
            Equipped = true,
        };
        target.AddItem(item);
        target.AddEffect(new(
            KnownEffectIds.StrengthBonusTwelve,
            0,
            119,
            1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.True(result.Succeeded);
        Assert.False(item.Equipped);
        Assert.False(target.HasEffect(
            KnownEffectIds.StrengthBonusTwelve));
        Assert.Equal(10, target.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void RemoveCursePrefersActiveCurseEffectOverCursedItem()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(SpellKind.RemoveCurseCleric));
        var target = CreateCharacter(2);
        var cursedItem = CreateCursedItem(1);
        target.AddItem(cursedItem);
        target.AddEffect(new(KnownEffectIds.Cursed, 0, 1, 0));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.RemoveCurseCleric));

        Assert.Equal(1, result.EffectsRemoved);
        Assert.Equal(0, result.ItemsUnequipped);
        Assert.True(cursedItem.Equipped);
        // magic.pas:1713-1714 and fxengine.pas:712: after the cast line,
        // 'is Cured', then 'is un-cursed'.
        Assert.Equal(
            [
                $"{caster.Identity.Name} casts Remove Curse",
                $"{target.Identity.Name} is Cured",
                $"{target.Identity.Name} is uncursed",
            ],
            result.PresentationEvents!.Select(e => e.Text));
    }

    private static Character CreateCharacter(int id)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        return character;
    }

    private static Character CreateCaster(
        int id,
        CharacterClass characterClass)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Caster {id}",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(10, 10);
        character.Abilities[Ability.Intelligence] = new(10, 10);
        character.Progression.SetClassLevel(
            (int)characterClass,
            1);
        return character;
    }

    private static Item CreateCursedItem(int id) =>
        new(
            new(id),
            $"Cursed item {id}",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Cursed = true,
            Equipped = true,
        };

    private static Item CreateScroll(
        SpellId first,
        SpellId? second = null,
        int id = 10) =>
        new(
            new(id),
            "Scroll",
            new(40),
            new ScrollData(
                new(first, false),
                new(second ?? new(0), false),
                new(new(0), false)));

    private sealed record UnsupportedVariant : ItemVariant;

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
