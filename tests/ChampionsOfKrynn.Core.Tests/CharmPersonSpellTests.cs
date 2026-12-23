using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1237-1251 SpellCharmPerson (spellDispatch 10 and 106,
/// magic.pas:2638, 2734): the type and size check on spellTargets[1],
/// ResolveSpell (magic.pas:841-874) with strength hostile * 128 + level,
/// onRemove True and "is charmed", then EffCharm (effhndlr.pas:835-856)
/// on the target's first Charm node.
/// </summary>
public sealed class CharmPersonSpellTests
{
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Theory]
    [InlineData(10)]
    [InlineData(106)]
    public void ProfileUsesTheSpellTableValues(byte spellId)
    {
        var spell = SpellId.FromChampions(spellId);
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);

        var profile = SourceCombatSpellCatalog.Create().Get(spell);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(1, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(12, profile.Range);
        Assert.Equal(0, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.CharmPerson, profile.TargetMode);
        Assert.Equal(
            CombatSpellStrengthMode.CasterSideTimes128PlusLevel,
            profile.StrengthMode);
        Assert.Equal(1, profile.OnRemove);
        Assert.Equal("is charmed", profile.EffectMessage);
        // gdconsts.pas:633-635, 921-923: area 4 is one pick.
        Assert.Equal(4, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Charm, definition.Effect);
    }

    [Theory]
    // magic.pas:1243: charType above 1 or iconDimensions above 1.
    [InlineData(2, 1)]
    [InlineData(0, 2)]
    public void TargetOfTheWrongTypeOrSizeIsUnaffectedWithoutASave(
        byte characterType,
        byte iconDimensions)
    {
        var target = Target(2, "Ogre", CombatSide.Enemy, hostile: 1);
        target.Character.Identity.SetCharacterType(characterType);
        var sized = WithIconDimensions(target, iconDimensions);
        var (session, caster) = CreateEncounter(sized);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, new(SpellKind.CharmPersonMage), sized, random);

        Assert.False(sized.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(CombatSide.Enemy, sized.Side);
        // magic.pas:1244: PrintCreatureMessage(tgt, 'is unaffected', 10,
        // True), lower case.
        var message = Assert.Single(
            result.Events.OfType<CombatCreatureMessageEvent>());
        Assert.Equal("is unaffected", message.Text);
        Assert.True(message.Pause);
        random.AssertExhausted();
    }

    [Theory]
    // CalcSpellDuration (magic.pas:823-824): 60 + 60 * level 3.
    [InlineData(10, 3, 240)]
    // spellTbl[106] has durBase and durPerLevel 0.
    [InlineData(106, 3, 0)]
    public void PartyCasterCharmsAnEnemyOntoThePartySide(
        byte spellId,
        int level,
        int duration)
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter(target, level);
        target.Target = caster.Character.Identity.Id;
        var random = new SequenceRandom(Fails);

        var result = Dispatch(session, caster, SpellId.FromChampions(spellId), target, random);

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        // magic.pas:1245 hostile 0 * 128 + level; EffCharm
        // (effhndlr.pas:845-846) adds $20 and the old side (1) * 64.
        Assert.Equal(level + 0x20 + 0x40, effect.Strength);
        Assert.Equal(duration, effect.Duration);
        Assert.Equal(1, effect.OnRemove);
        // Lines 847-850: new side from bit 7, quick fight, NPC $B3, no
        // target, CountTeams.
        Assert.Equal(0, target.Character.Runtime.Hostile);
        Assert.Equal(1, target.Character.Runtime.QuickFight);
        Assert.Equal(0xB3, target.Character.Identity.Npc);
        Assert.Equal(CombatSide.Player, target.Side);
        Assert.Null(target.Target);
        Assert.Equal(2, session.CountInPlay(CombatSide.Player));
        Assert.Equal(0, session.CountInPlay(CombatSide.Enemy));
        // Line 854.
        Assert.Equal(100, target.Character.Runtime.Morale);
        Assert.Equal(["Guard is charmed"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void EnemyCasterCharmsAPartyMemberAndRemovalRestoresTheSide()
    {
        var member = Target(2, "Tanis", CombatSide.Player, hostile: 0);
        var (session, caster) = CreateEncounter(member, casterSide: CombatSide.Enemy);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, new(SpellKind.CharmPersonMage), member, random);

        var effect = Assert.Single(
            member.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        // Bit 7 is the caster's side (1); bit 6 the target's own (0).
        Assert.Equal(0x80 + 0x20 + 1, effect.Strength);
        Assert.Equal(1, member.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Enemy, member.Side);

        // effhndlr.pas:837-842: removal restores bit 6 and clears NPC $B3.
        Assert.True(member.Character.RemoveEffect(KnownEffectIds.Charm));
        Assert.Equal(0, member.Character.Runtime.Hostile);
        Assert.Equal(0, member.Character.Identity.Npc);
        Assert.Equal(0, member.Character.Runtime.QuickFight);
    }

    // effhndlr.pas:837-842, charhlp.pas:1363-1375: when the charm ends in
    // combat the combatant's side follows the restored hostile byte.
    [Fact]
    public void CombatRemovalOfCharmRestoresTheCombatantSide()
    {
        var member = Target(2, "Tanis", CombatSide.Player, hostile: 0);
        var (session, caster) = CreateEncounter(member, casterSide: CombatSide.Enemy);
        Dispatch(session, caster, new(SpellKind.CharmPersonMage), member, new SequenceRandom(Fails));
        Assert.Equal(CombatSide.Enemy, member.Side);
        var effect = Assert.Single(
            member.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);

        member.Character.RemoveEffectWithResult(KnownEffectIds.Charm, effect);
        CombatEffectLifecycleService.ApplyRemoval(member, effect);

        Assert.Equal(CombatSide.Player, member.Side);
        Assert.Equal(0, member.Character.Runtime.Hostile);
    }

    [Fact]
    public void ExpiredCharmRestoresAnEnemyToItsOwnSide()
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter(target);
        Dispatch(session, caster, new(SpellKind.CharmPersonMage), target, new SequenceRandom(Fails));
        Assert.Equal(CombatSide.Player, target.Side);
        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);

        target.Character.RemoveEffectWithResult(KnownEffectIds.Charm, effect);
        CombatEffectLifecycleService.ApplyExpired(
            target,
            new AgedEffect(
                target.Character.Identity.Id,
                KnownEffectIds.Charm,
                effect.Strength,
                effect.OnRemove));

        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Equal(1, target.Character.Runtime.Hostile);
    }

    // effhndlr.pas:2011-2014: Confused Berserk removal sets hostile to the
    // node's strength, so the combatant's side follows it.
    [Theory]
    [InlineData(0, CombatSide.Player)]
    [InlineData(1, CombatSide.Enemy)]
    public void CombatRemovalOfConfusedBerserkRestoresTheCombatantSide(
        byte strength,
        CombatSide expected)
    {
        var member = Target(2, "Tanis", CombatSide.Player, hostile: 0);
        var other = expected == CombatSide.Player
            ? CombatSide.Enemy
            : CombatSide.Player;
        member.SetSide(other);
        var effect = new ActiveEffect(
            KnownEffectIds.ConfusedBerserk,
            0,
            strength,
            1);
        member.Character.AddEffect(effect);

        member.Character.RemoveEffectWithResult(
            KnownEffectIds.ConfusedBerserk,
            effect);
        CombatEffectLifecycleService.ApplyRemoval(member, effect);

        Assert.Equal(expected, member.Side);
    }

    // effhndlr.pas:835-856: conditions 15 and 19 run EffCharm; its first call
    // on a node (bit 5 clear) clears the target and moves the side.
    [Theory]
    [InlineData(15)]
    [InlineData(19)]
    public void CharmConditionFirstCallMovesTheSideAndClearsTheTarget(
        byte condition)
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter(target);
        target.Target = caster.Character.Identity.Id;
        // Bit 7 clear: hostile becomes 0; bit 5 clear: a first call.
        target.Character.AddEffect(new(KnownEffectIds.Charm, 0, 1, 1));

        new CombatEffectConditionService(new SequenceRandom())
            .Dispatch(session, target, condition);

        Assert.Equal(0, target.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Player, target.Side);
        Assert.Null(target.Target);

        // The node is now marked (bit 5): a second call changes nothing.
        target.SetSide(CombatSide.Enemy);
        target.Target = caster.Character.Identity.Id;
        new CombatEffectConditionService(new SequenceRandom())
            .Dispatch(session, target, condition);
        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Equal(caster.Character.Identity.Id, target.Target);
    }

    // effhndlr.pas:835-856: the condition 17 (morale) call of EffCharm sets
    // morale 100 and, on a first call, clears the target and moves the side.
    [Fact]
    public void CharmMoraleConditionFirstCallMovesTheSideAndClearsTheTarget()
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (_, caster) = CreateEncounter(target);
        target.Target = caster.Character.Identity.Id;
        target.Character.AddEffect(new(KnownEffectIds.Charm, 0, 1, 1));

        var morale = CombatEffectConditionService.ApplyMoraleCondition(
            target,
            10);

        Assert.Equal(100, morale);
        Assert.Equal(CombatSide.Player, target.Side);
        Assert.Null(target.Target);
    }

    [Fact]
    public void ASavedTargetIsUnaffectedAndKeepsItsSide()
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter(target);
        target.Target = caster.Character.Identity.Id;
        var random = new SequenceRandom(Saves);

        var result = Dispatch(session, caster, new(SpellKind.CharmPersonMage), target, random);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(1, target.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Equal(caster.Character.Identity.Id, target.Target);
        // fxengine.pas:1045: AddEffectWithMessage's own "is Unaffected".
        Assert.Equal(["Guard is Unaffected"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ImmunityToSleepAndCharmStopsAFailedSave()
    {
        // Effect 96 (effhndlr.pas:1930) cancels the pending Charm through
        // condition 9 (fxengine.pas:1042-1045).
        var target = Target(2, "Elf", CombatSide.Enemy, hostile: 1);
        target.Character.AddEffect(
            new(KnownEffectIds.ImmuneSleepCharm, 0, 0, 0));
        var (session, caster) = CreateEncounter(target);
        var random = new SequenceRandom(Fails);

        var result = Dispatch(session, caster, new(SpellKind.CharmPersonMage), target, random);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Equal(["Elf is Unaffected"], TargetMessages(result));
    }

    [Fact]
    public void RecharmingReplacesATimedCharmAndTakesTheNewCasterSide()
    {
        // A party member charmed by the enemy (bit 7 = 1, saved side 0)
        // is charmed back by the party. AddEffectWithMessage
        // (fxengine.pas:1046-1048) removes the timed node, whose removal
        // restores side 0; the new node then saves 0 and takes side 0.
        var member = Target(2, "Tanis", CombatSide.Enemy, hostile: 1);
        member.Character.AddEffect(
            new(KnownEffectIds.Charm, 60, 0x80 + 0x20 + 1, 1));
        member.Character.Identity.SetNpc(0xB3);
        member.Character.Runtime.QuickFight = 1;
        var (session, caster) = CreateEncounter(member, level: 2);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, new(SpellKind.CharmPersonMage), member, random);

        var effect = Assert.Single(
            member.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        Assert.Equal(2 + 0x20, effect.Strength);
        // CalcSpellDuration (magic.pas:823-824): 60 + 60 * level 2.
        Assert.Equal(180, effect.Duration);
        Assert.Equal(0, member.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Player, member.Side);
    }

    [Fact]
    public void ASavingTargetWithAPermanentCharmOnlyRunsTheMarkedHandler()
    {
        // magic.pas:1247-1248: HasEffect finds the existing (marked) node
        // even though the save stopped the new one, so EffCharm only sets
        // morale (effhndlr.pas:844, 854).
        var target = Target(2, "Guard", CombatSide.Player, hostile: 0);
        target.Character.AddEffect(
            new(KnownEffectIds.Charm, 0, 0x20 + 0x40 + 1, 1));
        var (session, caster) = CreateEncounter(target, casterSide: CombatSide.Enemy);
        target.Target = new CharacterId(1);
        var random = new SequenceRandom(Saves);

        Dispatch(session, caster, new(KrynnSpells.CharmPersonGift), target, random);

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        Assert.Equal(0x20 + 0x40 + 1, effect.Strength);
        Assert.Equal(0, target.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Player, target.Side);
        Assert.Equal(new CharacterId(1), target.Target);
        Assert.Equal(100, target.Character.Runtime.Morale);
    }

    [Fact]
    public void ANewCharmBesideAKeptPermanentCharmIsLeftUnmarked()
    {
        // A party member charmed by an enemy's spell 106 (duration 0, bit 7
        // set) is charmed again by the party with 106. AddEffectWithMessage
        // (fxengine.pas:1046-1048) keeps the duration-0 node, AddEffect
        // (fxengine.pas:637-655) appends the new one without a handler, and
        // magic.pas:1247-1248 runs EffCharm on the first, marked node only:
        // the member stays on the enemy side.
        var member = Target(2, "Tanis", CombatSide.Enemy, hostile: 1);
        member.Character.AddEffect(
            new(KnownEffectIds.Charm, 0, 0x80 + 0x20 + 1, 1));
        var (session, caster) = CreateEncounter(member, level: 2);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, new(KrynnSpells.CharmPersonGift), member, random);

        Assert.Equal(
            [0x80 + 0x20 + 1, 2],
            member.Character.Effects
                .Where(candidate => candidate.Id == KnownEffectIds.Charm)
                .Select(candidate => (int)candidate.Strength));
        Assert.Equal(1, member.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Enemy, member.Side);
        random.AssertExhausted();
    }

    [Fact]
    public void AnEmptyPickDoesNothing()
    {
        var target = Target(2, "Guard", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter(target);
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.CharmPersonMage),
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: []);
        var random = new SequenceRandom();

        new CombatSpellEffectDispatcher(SourceCombatSpellCatalog.Create(), random)
            .Dispatch(session, cast);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Charm));
        random.AssertExhausted();
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            spell,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: [target.Character.Identity.Id]);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        CombatantState target,
        int level = 1,
        CombatSide casterSide = CombatSide.Player)
    {
        var caster = Combatant(
            1,
            "Caster",
            new(1, 1),
            casterSide,
            hostile: casterSide == CombatSide.Player ? (sbyte)0 : (sbyte)1);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            (sbyte)level);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);
        var session = new CombatSession(
            [caster, target],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster);
    }

    private static CombatantState Target(
        int id,
        string name,
        CombatSide side,
        sbyte hostile)
    {
        var target = Combatant(id, name, new(5, 5), side, hostile);
        target.Character.SavingThrows.Set(4, SaveTarget);
        return target;
    }

    private static CombatantState WithIconDimensions(
        CombatantState combatant,
        byte iconDimensions)
    {
        var source = combatant.Character;
        var character = new Character(source.Identity, new(), new())
        {
            CurrentHitPoints = source.CurrentHitPoints,
            MaximumHitPoints = source.MaximumHitPoints,
            Appearance = new() { IconDimensions = iconDimensions },
        };
        character.Runtime.Hostile = source.Runtime.Hostile;
        character.SavingThrows.Set(4, SaveTarget);
        return new(
            character,
            combatant.Side,
            combatant.Position,
            combatant.IsPartyMember);
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side,
        sbyte hostile)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Appearance = new() { IconDimensions = 1 },
        };
        character.Runtime.Hostile = hostile;
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                throw new InvalidOperationException(
                    $"Unexpected draw {index + 1} ({minimumInclusive}-{maximumInclusive}).");
            }
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }

        public void AssertExhausted() =>
            Assert.Equal(values.Length, index);
    }
}
