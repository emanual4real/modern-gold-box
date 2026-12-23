using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Group A of docs/krynn/cok/completed/combat-spells.md: handlers that are one
/// ResolveSpell call (magic.pas:841-874) with no damage.
/// </summary>
public sealed class CombatResolveSpellProfileTests
{
    /// <summary>
    /// Every group A dispatch entry (magic.pas:2629-2735) with its handler's
    /// message and onRemove argument and its strength rule.
    /// </summary>
    [Theory]
    [InlineData(19, "is shielded", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(24, "is fire resistant", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(25, "is silenced", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(102, "is silenced", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(28, null, true, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(29, "is affected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(77, "is affected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(30, "is invisible", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(50, "is invisible", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(32, "is duplicated", false, CombatSpellStrengthMode.MirrorImage)]
    [InlineData(33, "is weakened", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(38, "is blind", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(40, "is diseased", true, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(42, "is praying", false, CombatSpellStrengthMode.CasterLevelPlusSide)]
    [InlineData(44, "has been cursed!", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(100, "has been cursed!", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(45, "is blinking", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(54, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(88, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(61, "is paralyzed", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(63, "is invisible", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(95, null, false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(96, null, false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(97, null, false, CombatSpellStrengthMode.CasterLevel)]
    // magic.pas:1217-1220 SpellDetection (spellDispatch 5, 11, 103).
    [InlineData(5, "is affected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(11, "is affected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(103, "is affected", false, CombatSpellStrengthMode.CasterLevel)]
    // magic.pas:1222-1225 SpellProtection (spellDispatch 6, 7, 16, 17,
    // 52, 53, 69, 101).
    [InlineData(6, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(7, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(16, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(17, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(52, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(53, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(69, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    [InlineData(101, "is protected", false, CombatSpellStrengthMode.CasterLevel)]
    // magic.pas:1227-1230 SpellResistCold (spellDispatch 8).
    [InlineData(8, "is cold-resistant", false, CombatSpellStrengthMode.CasterLevel)]
    public void SourceCatalogResolvesGroupASpellsLikeTheirHandlers(
        byte spell,
        string? message,
        bool onRemove,
        CombatSpellStrengthMode strength)
    {
        var profile = SourceCombatSpellCatalog.Create().Get(SpellId.FromChampions(spell));
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == SpellId.FromChampions(spell));

        Assert.True(profile.CombatAllowed);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal(CombatSpellEffectKind.None, profile.EffectKind);
        // Every group A handler passes damage 0 to ResolveSpell.
        Assert.Equal(0, profile.DiceCount);
        Assert.Equal(CombatSpellDamageMode.Fixed, profile.DamageMode);
        Assert.Equal(message, profile.EffectMessage);
        Assert.Equal(onRemove ? 1 : 0, profile.OnRemove);
        Assert.Equal(strength, profile.StrengthMode);
        Assert.Equal(spell == 28, profile.GrantsSpiritualHammer);
        Assert.Equal(definition.CastTime, profile.CastTime);
    }

    /// <summary>
    /// The "message only" handlers SpellDetection, SpellProtection and
    /// SpellResistCold (magic.pas:1217-1230) are one ResolveSpell(spell, 0,
    /// False, 0, 0, msg) call: effect, duration and save come from
    /// spellTbl (gdconsts.pas:618-629, 636-638, 651-656, 759-764, 810-812, 906-914),
    /// strength is GetCasterLevel (magic.pas:851) and onRemove is 0. The
    /// fixture caster is cleric 1 / mage 3, so castClass 0 gives level 1
    /// and castClass 3 level 3; an item cast gives 6 for any castClass but
    /// 4 (charhlp.pas:1517-1518). CalcSpellDuration (magic.pas:829) is
    /// durBase + durPerLevel * level.
    /// </summary>
    [Theory]
    [InlineData(5, false, 5, 10, 1, "is affected")]
    [InlineData(11, false, 5, 6, 3, "is affected")]
    [InlineData(103, true, 5, 10, 6, "is affected")]
    [InlineData(6, false, 8, 3, 1, "is protected")]
    [InlineData(7, false, 9, 3, 1, "is protected")]
    [InlineData(16, false, 8, 6, 3, "is protected")]
    [InlineData(17, false, 9, 6, 3, "is protected")]
    [InlineData(52, false, 45, 6, 3, "is protected")]
    [InlineData(53, false, 46, 6, 3, "is protected")]
    [InlineData(69, false, 45, 10, 1, "is protected")]
    [InlineData(101, true, 45, 12, 6, "is protected")]
    [InlineData(8, false, 10, 10, 1, "is cold-resistant")]
    public void MessageOnlyHandlersAddTheirSpellTableEffect(
        byte spell,
        bool usedItem,
        byte effect,
        ushort duration,
        byte strength,
        string message)
    {
        var (session, caster, _) = Arena();
        AdvanceTo(session, caster);
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            Source: new(usedItem
                ? SpellCastSourceKind.Item
                : SpellCastSourceKind.Memorized));

        var result = new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Dispatch(session, cast);

        Assert.Equal(
            new ActiveEffect(EffectId.FromChampions(effect), duration, strength, 0),
            Assert.Single(caster.Character.Effects));
        Assert.Equal(
            $"Character 1 {message}",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// fxengine.pas:1046-1049 AddEffectWithMessage removes a copy with a
    /// positive duration before adding the new one; a copy at duration 0
    /// stays, so the target then carries both.
    /// </summary>
    [Fact]
    public void ProtectionTenFootRadiusKeepsAZeroDurationCopy()
    {
        var (session, caster, _) = Arena();
        AdvanceTo(session, caster);
        var permanent = new ActiveEffect(new(EffectKind.ProtectionFromEvilRadius), 0, 9, 0);
        caster.Character.AddEffect(permanent);
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.ProtectionFromEvil10Radius),
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            Source: SpellCastSource.Memorized);

        new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Dispatch(session, cast);

        Assert.Equal(
            [permanent, new ActiveEffect(new(EffectKind.ProtectionFromEvilRadius), 6, 3, 0)],
            caster.Character.Effects);
    }

    /// <summary>
    /// fxengine.pas:1046-1048 checks only the first node HasEffect finds
    /// (charhlp.pas:1293-1306). When that node has duration 0, a timed
    /// copy behind it is not removed, so a second cast leaves two timed
    /// copies.
    /// </summary>
    [Fact]
    public void ProtectionKeepsATimedCopyBehindAZeroDurationCopy()
    {
        var (session, caster, _) = Arena();
        AdvanceTo(session, caster);
        var permanent = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 0, 9, 0);
        var timed = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 2, 9, 0);
        caster.Character.AddEffect(permanent);
        caster.Character.AddEffect(timed);
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.ProtectionFromEvilMage),
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            Source: SpellCastSource.Memorized);

        new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Dispatch(session, cast);

        Assert.Equal(
            [permanent, timed, new ActiveEffect(new(EffectKind.ProtectionFromEvil), 6, 3, 0)],
            caster.Character.Effects);
    }

    /// <summary>
    /// magic.pas:1315-1318 SpellShield with spellTbl[19] (castClass 3,
    /// durPerLevel 5, effect 17): a level-3 mage gets effect 17 for 15 at
    /// strength 3 (ResolveSpell eff 0, line 851).
    /// </summary>
    [Fact]
    public void ShieldAppliesEffectSeventeenWithMessage()
    {
        var (session, caster, _) = Arena();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Shield));

        var result = Cast(session, caster, caster, 19, new FixedRandom(1));

        Assert.Equal(
            new ActiveEffect(new(EffectKind.Shield), 15, 3, 0),
            Assert.Single(caster.Character.Effects));
        Assert.Equal(
            "Character 1 is shielded",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// magic.pas:1430-1431: strength is RollDice(1, 4) shl 4 ORed with the
    /// caster level, for each die face; durPerLevel 2 gives 6 at level 3.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void MirrorImagePacksImageCountAboveCasterLevel(int face)
    {
        var (session, caster, _) = Arena();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.MirrorImage));

        var result = Cast(session, caster, caster, 32, new FixedRandom(face));

        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.MirrorImage,
                6,
                checked((byte)((face << 4) | 3)),
                0),
            Assert.Single(caster.Character.Effects));
        Assert.Equal(
            "Character 1 is duplicated",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// magic.pas:1702-1703: strength is GetCasterLevel + hostile * 16, for
    /// both hostile values; spellTbl[42] is castClass 0 with durPerLevel 1.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PrayerEncodesCasterSideInStrength(sbyte hostile)
    {
        var (session, caster, _) = Arena();
        caster.Character.Runtime.Hostile = hostile;
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Prayer));

        var result = Cast(session, caster, caster, 42, new FixedRandom(1));

        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.Prayer,
                1,
                checked((byte)(1 + hostile * 16)),
                0),
            Assert.Single(caster.Character.Effects));
        Assert.Equal(
            "Character 1 is praying",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// magic.pas:1410-1414: ResolveSpell with onRemove True and no message,
    /// then effect handler 23, which adds the hammer and prints 'Gains an
    /// item' (effhndlr.pas:954-980).
    /// </summary>
    [Fact]
    public void SpiritualHammerAddsOnRemoveEffectAndGrantsHammer()
    {
        var (session, caster, _) = Arena();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = Cast(session, caster, caster, 28, new FixedRandom(1));

        Assert.Equal(
            new ActiveEffect(KnownEffectIds.SpiritualHammer, 1, 1, 1),
            Assert.Single(caster.Character.Effects));
        Assert.NotNull(SpiritualHammerService.FindItem(caster.Character));
        Assert.Equal(
            "Character 1 Gains an item",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// effhndlr.pas:954: a target that already has the hammer keeps it and
    /// gains no second one and no message.
    /// </summary>
    [Fact]
    public void SpiritualHammerOnHammerHolderPrintsNothing()
    {
        var (session, caster, _) = Arena();
        var hammer = SpiritualHammerService.EnsureItem(caster.Character, null);
        var items = caster.Character.Inventory.Count;
        caster.Character.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = Cast(session, caster, caster, 28, new FixedRandom(1));

        Assert.Equal(items, caster.Character.Inventory.Count);
        // Adding effect 23 does not run the removal path
        // (fxengine.pas:637-656 AddEffect calls no handler).
        Assert.Same(hammer, SpiritualHammerService.FindItem(caster.Character));
        Assert.Empty(TargetMessages(result));
    }

    /// <summary>
    /// A Minor Globe cancels a spell below level 4 at condition 9
    /// (effhndlr.pas:1402-1406), so AddEffectWithMessage prints
    /// 'is Unaffected' and adds nothing (fxengine.pas:1042-1045).
    /// </summary>
    [Fact]
    public void MinorGlobeLeavesShieldUnaffectedWithMessage()
    {
        var (session, caster, _) = Arena();
        var globe = new ActiveEffect(KnownEffectIds.MinorGlobe, 9, 3, 0);
        caster.Character.AddEffect(globe);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Shield));

        var result = Cast(session, caster, caster, 19, new FixedRandom(1));

        Assert.Equal(globe, Assert.Single(caster.Character.Effects));
        Assert.Equal(
            "Character 1 is Unaffected",
            Assert.Single(TargetMessages(result)));
    }

    /// <summary>
    /// magic.pas:1412-1413: handler 23 runs after ResolveSpell even when the
    /// Minor Globe cancelled the effect, so the hammer is still granted and
    /// its message follows 'is Unaffected'.
    /// </summary>
    [Fact]
    public void SpiritualHammerGrantsHammerThroughMinorGlobe()
    {
        var (session, caster, _) = Arena();
        caster.Character.AddEffect(
            new(KnownEffectIds.MinorGlobe, 9, 3, 0));
        caster.Character.Spells.SetMemorized(0, new(SpellKind.SpiritualHammer));

        var result = Cast(session, caster, caster, 28, new FixedRandom(1));

        Assert.False(
            caster.Character.HasEffect(KnownEffectIds.SpiritualHammer));
        Assert.NotNull(SpiritualHammerService.FindItem(caster.Character));
        Assert.Equal(
            ["Character 1 is Unaffected", "Character 1 Gains an item"],
            TargetMessages(result));
    }

    /// <summary>
    /// SOURCE DEFECT: spellTbl[100] has effect 0 (gdconsts.pas:903-905), so
    /// ResolveSpell adds no effect and prints nothing (magic.pas:868),
    /// though the spell is spent.
    /// </summary>
    [Fact]
    public void SecondBestowCurseIsSpentWithoutEffect()
    {
        var (session, caster, enemy) = Arena();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.BestowCurse2));

        var result = Cast(session, caster, caster, 100, new FixedRandom(1));

        Assert.Empty(caster.Character.Effects);
        Assert.Empty(enemy.Character.Effects);
        Assert.Empty(TargetMessages(result));
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.BestowCurse2));
    }

    /// <summary>
    /// spellTbl[50] area 9 is a radius-1 ground area
    /// (cbtacts.pas:1194-1204); SpellInvisibility resolves each creature
    /// in it with effect 25 (durBase 0, durPerLevel 0) at strength 3.
    /// </summary>
    [Fact]
    public void InvisibilityTenFootRadiusResolvesEveryCreatureInArea()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        var far = Combatant(3, CombatSide.Player, new(6, 1));
        var enemy = Combatant(4, CombatSide.Enemy, new(9, 9));
        var session = Session(caster, ally, far, enemy);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.InvisibilityRadius));
        AdvanceTo(session, caster);
        var catalog = SourceCombatSpellCatalog.Create();
        var random = new FixedRandom(1);
        var command = new CombatSpellCommand(catalog, random);
        var cast = command.BeginAtPosition(
            session,
            caster,
            new(1, 1),
            new(SpellKind.InvisibilityRadius));
        if (cast.Delayed)
        {
            AdvanceTo(session, caster);
            cast = command.CompleteAtPosition(session, caster, new(1, 1));
        }

        var result = new CombatSpellEffectDispatcher(catalog, random)
            .Dispatch(session, cast);

        foreach (var target in new[] { caster, ally })
        {
            Assert.Equal(
                new ActiveEffect(KnownEffectIds.Invisibility, 0, 3, 0),
                Assert.Single(target.Character.Effects));
        }
        Assert.Empty(far.Character.Effects);
        Assert.Equal(
            ["Character 1 is invisible", "Character 2 is invisible"],
            TargetMessages(result).Order());
    }

    private static CombatSpellEffectResult Cast(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        byte spell,
        IRandom random)
    {
        AdvanceTo(session, caster);
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, random);
        var cast = command.Begin(session, caster, target, SpellId.FromChampions(spell));
        if (cast.Delayed)
        {
            AdvanceTo(session, caster);
            cast = command.Complete(session, caster, target);
        }
        Assert.True(cast.Completed);
        return new CombatSpellEffectDispatcher(catalog, random)
            .Dispatch(session, cast);
    }

    private static string[] TargetMessages(
        CombatSpellEffectResult result) =>
        (result.PresentationEvents ?? [])
            .Concat((result.SideApplications ?? [])
                .SelectMany(application =>
                    application.PresentationEvents))
            .Where(presentation =>
                presentation.Kind ==
                SpellPresentationEventKind.TargetMessage)
            .Select(presentation => presentation.Text!)
            .ToArray();

    private static void AdvanceTo(
        CombatSession session,
        CombatantState combatant)
    {
        while (!ReferenceEquals(session.Current, combatant))
        {
            Assert.True(session.AdvanceTurn());
        }
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy) Arena()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(5, 1));
        return (Session(caster, enemy), caster, enemy);
    }

    private static CombatSession Session(
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position) =>
        new(
            Character(id),
            side,
            position,
            side == CombatSide.Player);

    /// <summary>
    /// A cleric 1 / mage 3: caster level 1 for castClass 0 spells and 3
    /// for castClass 3 (CasterLevelRules, charhlp.pas GetCasterLevel).
    /// </summary>
    private static Character Character(int id)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                Race.Human,
                CharacterClass.ClericFighterMage,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
