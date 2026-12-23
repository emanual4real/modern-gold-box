using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2094-2107 SpellCharmMonsters (spellDispatch 81,
/// magic.pas:2709): ApplyEffectToTargets(0, 'is charmed')
/// (magic.pas:1137-1168), then EffCharm (effhndlr.pas:835-856) on each
/// picked creature's first Charm node, in pick order.
/// </summary>
public sealed class CharmMonstersSpellTests
{
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var spell = new SpellId(SpellKind.CharmMonsters);
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);

        var profile = SourceCombatSpellCatalog.Create().Get(spell);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(4, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(6, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.EffectToTargets, profile.TargetMode);
        Assert.Equal(CombatSpellSaveModifier.None, profile.SaveModifier);
        Assert.True(profile.RunsCharmHandler);
        Assert.Equal("is charmed", profile.EffectMessage);
        // gdconsts.pas:846-848: area 5 weighted picks, duration 0.
        Assert.Equal(5, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Charm, definition.Effect);
        Assert.Equal(0, definition.DurationBase);
        Assert.Equal(0, definition.DurationPerLevel);
    }

    [Fact]
    public void TheLastPickIsForcedToSaveAndTheOthersAreCharmedToThePartySide()
    {
        var first = Target(2, "Orc", CombatSide.Enemy, hostile: 1);
        var last = Target(3, "Goblin", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter([first, last], level: 3);
        first.Target = caster.Character.Identity.Id;
        // magic.pas:1155-1157: the last listed target rolls no save; only
        // the first rolls.
        var random = new SequenceRandom(Fails);

        var result = Dispatch(session, caster, random, first, last);

        var effect = Assert.Single(
            first.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        // magic.pas:1165: caster-level strength; EffCharm adds $20 and the
        // old side (1) * 64 (effhndlr.pas:845-846).
        Assert.Equal(3 + 0x20 + 0x40, effect.Strength);
        Assert.Equal(0, effect.Duration);
        Assert.Equal(0, effect.OnRemove);
        Assert.Equal(0, first.Character.Runtime.Hostile);
        Assert.Equal(1, first.Character.Runtime.QuickFight);
        Assert.Equal(0xB3, first.Character.Identity.Npc);
        Assert.Equal(CombatSide.Player, first.Side);
        Assert.Null(first.Target);
        Assert.False(last.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(CombatSide.Enemy, last.Side);
        // Last to first (line 1144).
        Assert.Equal(
            ["Goblin is Unaffected", "Orc is charmed"],
            TargetMessages(result));
        Assert.Equal(1, session.CountInPlay(CombatSide.Enemy));
        random.AssertExhausted();
    }

    [Fact]
    public void ASinglePickIsAlwaysUnaffected()
    {
        // SOURCE DEFECT: the forced save also takes a lone pick.
        var target = Target(2, "Orc", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter([target]);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, random, target);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Equal(["Orc is Unaffected"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ASavedTargetIsUnaffected()
    {
        var first = Target(2, "Orc", CombatSide.Enemy, hostile: 1);
        var last = Target(3, "Goblin", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter([first, last]);
        var random = new SequenceRandom(Saves);

        var result = Dispatch(session, caster, random, first, last);

        Assert.False(first.Character.HasEffect(KnownEffectIds.Charm));
        Assert.Equal(CombatSide.Enemy, first.Side);
        Assert.Equal(
            ["Goblin is Unaffected", "Orc is Unaffected"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void AnEnemyCasterLeavesACharmedPartyMemberOnThePartySide()
    {
        // SOURCE DEFECT: strength is the caster level alone, so bit 7 stays
        // clear and EffCharm sets hostile 0 whoever cast the spell; the
        // member still becomes a quick fighter with NPC $B3.
        var member = Target(2, "Tanis", CombatSide.Player, hostile: 0);
        var other = Target(3, "Sturm", CombatSide.Player, hostile: 0);
        var (session, caster) = CreateEncounter(
            [member, other],
            level: 5,
            casterSide: CombatSide.Enemy);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, random, member, other);

        var effect = Assert.Single(
            member.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Charm);
        Assert.Equal(5 + 0x20, effect.Strength);
        Assert.Equal(0, member.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Player, member.Side);
        Assert.Equal(1, member.Character.Runtime.QuickFight);
        Assert.Equal(0xB3, member.Character.Identity.Npc);

        // SOURCE DEFECT: onRemove 0 (magic.pas:1166), so removal runs no
        // handler and the NPC value stays $B3.
        Assert.True(member.Character.RemoveEffect(KnownEffectIds.Charm));
        Assert.Equal(0xB3, member.Character.Identity.Npc);
        Assert.Equal(1, member.Character.Runtime.QuickFight);
    }

    [Fact]
    public void ACharmedTargetKeepsItsMarkedNodeAndGainsAnUnmarkedOne()
    {
        // fxengine.pas:1046-1048 keeps a duration-0 node; AddEffect
        // (fxengine.pas:637-655) appends the new one and runs no handler,
        // and the handler loop (magic.pas:2104-2106) reaches only the first,
        // marked node, which sets morale and nothing else.
        var first = Target(2, "Orc", CombatSide.Player, hostile: 0);
        first.Character.AddEffect(new(KnownEffectIds.Charm, 0, 1 + 0x20 + 0x40, 0));
        var last = Target(3, "Goblin", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter([first, last], level: 2);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, random, first, last);

        Assert.Equal(
            [1 + 0x20 + 0x40, 2],
            first.Character.Effects
                .Where(candidate => candidate.Id == KnownEffectIds.Charm)
                .Select(candidate => (int)candidate.Strength));
        Assert.Equal(0, first.Character.Runtime.Hostile);
        Assert.Equal(CombatSide.Player, first.Side);
        Assert.Equal(100, first.Character.Runtime.Morale);
    }

    [Fact]
    public void ACharmedCreatureIsNoLongerAnAdjacentEnemyOfTheParty()
    {
        // CountTeams (charhlp.pas:1363-1375) after the side change: the
        // session counts sides live.
        var first = Target(2, "Orc", CombatSide.Enemy, hostile: 1);
        var second = Target(3, "Kobold", CombatSide.Enemy, hostile: 1);
        var last = Target(4, "Goblin", CombatSide.Enemy, hostile: 1);
        var (session, caster) = CreateEncounter([first, second, last]);
        var random = new SequenceRandom(Fails, Fails);

        Dispatch(session, caster, random, first, second, last);

        Assert.Equal(3, session.CountInPlay(CombatSide.Player));
        Assert.Equal(1, session.CountInPlay(CombatSide.Enemy));
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        IRandom random,
        params CombatantState[] picks)
    {
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.CharmMonsters),
            caster.Character.Identity.Id,
            picks[^1].Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: picks
                .Select(pick => pick.Character.Identity.Id)
                .ToArray());
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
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
            [caster, .. targets],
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
        var target = Combatant(id, name, new((byte)(3 + id), 5), side, hostile);
        target.Character.SavingThrows.Set(4, SaveTarget);
        return target;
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
