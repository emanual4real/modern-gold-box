using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2147-2169 SpellFear (spellDispatch 84, magic.pas:2712):
/// CollectConeTargets (magic.pas:1000-1128) from the caster toward the
/// aimed cell, 3 rays and reach 6, then each target from the first rolls
/// RollSavingThrow(tgt, 4, 0). One that fails takes effect 111 through
/// AddEffectWithMessage (fxengine.pas:1035-1055) for CalcSpellDuration(84)
/// at strength 0, onRemove 1, with "runs in terror", and is turned, set to
/// quick fight, made NPC 0xB3 and loses its target; one that saves prints
/// "is unaffected".
/// </summary>
public sealed class FearSpellTests
{
    private static readonly SpellId Fear = new(SpellKind.Fear);
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Fear);

        var profile = SourceCombatSpellCatalog.Create().Get(Fear);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(4, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(6, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Fear, profile.TargetMode);
        Assert.Equal("runs in terror", profile.EffectMessage);
        // gdconsts.pas:855-857: area 8, save type 4 negating, effect 111
        // for 0 + 1 a level.
        Assert.Equal(8, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Fear, definition.Effect);
        Assert.Equal(0, definition.DurationBase);
        Assert.Equal(1, definition.DurationPerLevel);
    }

    [Fact]
    public void TheConeIsCollectedFromTheCasterAndEveryTargetRunsInTerror()
    {
        // Caster at (1, 5) aims at (4, 5): the line extends to reach 6,
        // (7, 5); the side rays end at (7, 6), then (7, 4)
        // (magic.pas:1101-1112).
        var near = Target(2, "Near", new(3, 5));
        var aimed = Target(3, "Aimed", new(4, 5));
        var side = Target(4, "Side", new(7, 6));
        var past = Target(5, "Past", new(9, 5));
        var off = Target(6, "Off", new(4, 10));
        var (session, caster) = CreateEncounter(
            [near, aimed, side, past, off],
            level: 7);
        near.Target = caster.Character.Identity.Id;
        // One save each for the three cone targets, in cone order. No
        // duration draw: 0 + 1 a level is fixed. AddEffect runs no
        // handler.
        var random = new SequenceRandom(Fails, Fails, Fails);

        var result = Dispatch(session, caster, aimed, random);

        foreach (var feared in new[] { near, aimed, side })
        {
            var effect = Assert.Single(
                feared.Character.Effects,
                candidate => candidate.Id == KnownEffectIds.Fear);
            // magic.pas:2161: strength 0, onRemove 1, CalcSpellDuration(84)
            // is 0 + 1 * caster level.
            Assert.Equal(0, effect.Strength);
            Assert.Equal(1, effect.OnRemove);
            Assert.Equal(7, effect.Duration);
            // magic.pas:2162-2165.
            Assert.True(feared.Panicked);
            Assert.Equal(1, feared.Character.Runtime.QuickFight);
            Assert.Equal(0xB3, feared.Character.Identity.Npc);
            Assert.Null(feared.Target);
        }
        foreach (var missed in new[] { past, off })
        {
            Assert.False(missed.Character.HasEffect(KnownEffectIds.Fear));
            Assert.False(missed.Panicked);
        }
        Assert.False(caster.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Equal(3, result.AmountApplied);
        Assert.Equal(KnownEffectIds.Fear, result.EffectApplied);
        Assert.Equal(
            [
                "Near runs in terror",
                "Aimed runs in terror",
                "Side runs in terror",
            ],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ASavedTargetIsUnaffectedInLowerCase()
    {
        var first = Target(2, "Orc", new(3, 5));
        var second = Target(3, "Kobold", new(4, 5));
        var (session, caster) = CreateEncounter([first, second]);
        var random = new SequenceRandom(Saves, Fails);

        var result = Dispatch(session, caster, second, random);

        Assert.False(first.Character.HasEffect(KnownEffectIds.Fear));
        Assert.False(first.Panicked);
        Assert.Equal(0, first.Character.Runtime.QuickFight);
        Assert.Equal(0, first.Character.Identity.Npc);
        Assert.True(second.Character.HasEffect(KnownEffectIds.Fear));
        // magic.pas:2167: 'is unaffected' through PrintCreatureMessage.
        Assert.Equal(
            ["Orc is unaffected", "Kobold runs in terror"],
            TargetMessages(result));
        Assert.Contains(
            result.Events,
            step => step is CombatCreatureMessageEvent
            {
                Text: "is unaffected",
                Pause: true,
            } message &&
                message.Creature == first.Character.Identity.Id);
        Assert.Equal(1, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void AnNpcByteAboveSevenFIsKept()
    {
        // magic.pas:2164: npc := $B3 only when npc <= $7F.
        var target = Target(2, "Orc", new(3, 5));
        target.Character.Identity.SetNpc(0x80);
        var (session, caster) = CreateEncounter([target]);
        var random = new SequenceRandom(Fails);

        Dispatch(session, caster, target, random);

        Assert.Equal(0x80, target.Character.Identity.Npc);
        Assert.True(target.Panicked);
        random.AssertExhausted();
    }

    [Theory]
    // CheckSpellResistance (fxengine.pas:348-365): chance is the
    // resistance plus (11 - GetCasterLevel) * 5 = 10 + 8 * 5 = 50.
    [InlineData(50, false)]
    [InlineData(51, true)]
    public void AResistedTargetStillRunsInTerror(int d100, bool hasEffect)
    {
        var target = Target(2, "Orc", new(3, 5));
        target.Character.Runtime.MagicResistance = 10;
        var (session, caster) = CreateEncounter([target], level: 3);
        var random = new SequenceRandom(Fails, d100);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(
            hasEffect,
            target.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Equal(
            [hasEffect ? "Orc runs in terror" : "Orc is Unaffected"],
            TargetMessages(result));
        // SOURCE DEFECT (magic.pas:2160-2166): the fear state is set
        // whether or not condition 9 kept effect 111 off.
        Assert.True(target.Panicked);
        Assert.Equal(1, target.Character.Runtime.QuickFight);
        Assert.Equal(0xB3, target.Character.Identity.Npc);
        random.AssertExhausted();
    }

    [Fact]
    public void AGroundCellAimsTheConeAndTheAreaListIsIgnored()
    {
        // The aimed cell is the area-8 ground pick (cbtacts.pas:1201-1210);
        // SpellFear replaces spellTargets with the cone (magic.pas:2155).
        var inCone = Target(2, "Orc", new(3, 5));
        var listed = Target(3, "Kobold", new(1, 9));
        var (session, caster) = CreateEncounter([inCone, listed]);
        var random = new SequenceRandom(Fails);
        var cast = new CombatSpellCastOutcome(
            Fear,
            caster.Character.Identity.Id,
            listed.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: new(5, 5),
            AreaTargets: [listed.Character.Identity.Id]);

        var result = new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);

        Assert.True(inCone.Character.HasEffect(KnownEffectIds.Fear));
        Assert.False(listed.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Equal(["Orc runs in terror"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void FearOnTheCastersOwnSideIsKept()
    {
        // CollectConeTargets leaves out only the caster
        // (magic.pas:1118-1127), so an ally in the cone is frightened.
        var ally = Combatant(2, "Ally", new(3, 5), CombatSide.Player);
        ally.Character.SavingThrows.Set(4, SaveTarget);
        var enemy = Target(3, "Orc", new(5, 5));
        var (session, caster) = CreateEncounter([ally, enemy]);
        var random = new SequenceRandom(Fails, Fails);

        var result = Dispatch(session, caster, enemy, random);

        Assert.True(ally.Character.HasEffect(KnownEffectIds.Fear));
        Assert.True(ally.Panicked);
        Assert.Equal(
            ["Ally runs in terror", "Orc runs in terror"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState aimed,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Fear,
            caster.Character.Identity.Id,
            aimed.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: [aimed.Character.Identity.Id]);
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
        int level = 1)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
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
        CombatPosition position)
    {
        var target = Combatant(id, name, position, CombatSide.Enemy);
        target.Character.SavingThrows.Set(4, SaveTarget);
        return target;
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side)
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
        character.Runtime.Hostile = side == CombatSide.Player ? (sbyte)0 : (sbyte)1;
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
