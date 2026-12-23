using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1984-1987 SpellDustOfDisappearance (spellDispatch 63,
/// magic.pas:2691): ResolveSpell(currentSpell, 0, False, 0, 0,
/// 'is invisible'). spellTbl[63] (gdconsts.pas:792-794): castClass 4,
/// cast time 0, range base 0, area 7, no save, effect 71.
/// </summary>
public sealed class DustOfDisappearanceSpellTests
{
    [Fact]
    public void ProfileAndPicksFollowTheSpellTable()
    {
        var definition = Definition();
        var profile = SourceCombatSpellCatalog.Create().Get(new(SpellKind.ReflectSpellItem));

        Assert.Equal(0, profile.CastTime);
        Assert.Equal(0, profile.Range);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal("is invisible", profile.EffectMessage);
        Assert.Equal(0, profile.OnRemove);
        Assert.Equal(7, definition.Area);
        Assert.Equal(EffectKind.ReflectSpell, definition.Effect);
        Assert.Equal(0, definition.SaveEffect);
        // cbtacts.pas:1217: (area and 3) + 1 = 4 separate picks.
        Assert.True(CombatSpellTargetSelection.UsesPicks(definition));
        Assert.Equal(4, CombatSpellTargetSelection.SeparatePickCount(definition));
    }

    [Fact]
    public void ItemRangeIsOneCell()
    {
        // magic.pas:801-803 CalcSpellRange for an item: rangePerLevel * 6 +
        // rangeBase = 0, and range 0 with a nonzero area becomes 1.
        var (_, caster, _) = Encounter(CharacterClass.Cleric);

        Assert.Equal(
            1,
            MagicSpellRules.CalculateSpellRange(
                caster.Character,
                Definition(),
                castByItem: true));
    }

    /// <summary>
    /// Four picks, the caster among them (only 23 and 49 refuse the caster,
    /// cbtacts.pas:1225-1227). ResolveSpell walks spellTargets 1 to
    /// spellTargetCount (magic.pas:853), so each pick gets effect 71 in pick
    /// order. CalcSpellDuration (magic.pas:820-823) rolls 2d10 * 10 per
    /// target in combat. Strength is GetCasterLevel (magic.pas:851): 12
    /// for castClass 4 when the user has a cleric or mage level
    /// (charhlp.pas:1514-1515); the item rule at lines 1517-1518 skips castClass 4.
    /// </summary>
    [Fact]
    public void FourPicksEachGetEffect71InPickOrder()
    {
        var (session, caster, allies) = Encounter(CharacterClass.Cleric);
        var picks = new[] { allies[1], allies[0], caster, allies[2] };
        var random = new SequenceRandom(1, 2, 3, 4, 5, 6, 10, 10);

        var result = Use(session, caster, picks, random);

        Assert.Equal(
            [30, 70, 110, 200],
            picks.Select(pick => (int)Assert.Single(pick.Character.Effects).Duration));
        Assert.All(
            picks,
            pick =>
            {
                var effect = Assert.Single(pick.Character.Effects);
                Assert.Equal(KnownEffectIds.ReflectSpell, effect.Id);
                Assert.Equal(12, effect.Strength);
                Assert.Equal(0, effect.OnRemove);
            });
        Assert.Empty(allies[3].Character.Effects);
        Assert.Equal(
            [
                "Second is invisible",
                "First is invisible",
                "Caster is invisible",
                "Third is invisible",
            ],
            TargetMessages(result));
        Assert.Equal(4, result.AmountApplied);
        random.AssertExhausted();
    }

    /// <summary>
    /// charhlp.pas:1463-1467: a user with no cleric or mage level (and
    /// knight below 9, ranger below 8) has caster level 6 for any spell.
    /// </summary>
    [Fact]
    public void ANonCasterGivesStrengthSix()
    {
        var (session, caster, allies) = Encounter(CharacterClass.Fighter);
        var random = new SequenceRandom(1, 1);

        Use(session, caster, [allies[0]], random);

        Assert.Equal(6, Assert.Single(allies[0].Character.Effects).Strength);
        random.AssertExhausted();
    }

    /// <summary>
    /// cbtacts.pas:1240 and 1243: leaving the aim menu after two picks ends
    /// the loop with spellTargetCount 2, and the spell is cast on those two.
    /// </summary>
    [Fact]
    public void LeavingTheAimMenuCastsOnThePicksMade()
    {
        var (_, caster, allies) = Encounter(CharacterClass.Cleric);
        var selection = CombatSpellTargetSelection.Begin(
            Definition(),
            caster,
            computer: false,
            new SequenceRandom(),
            0);

        selection.Offer(allies[0]);
        selection.Offer(allies[1]);
        Assert.False(selection.Complete);
        selection.Cancel();

        Assert.True(selection.Complete);
        Assert.True(selection.Cast);
        Assert.Equal([allies[0], allies[1]], selection.Targets);
        Assert.Same(allies[1], selection.AimTarget);
    }

    private static SpellDefinition Definition() =>
        KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == new SpellId(SpellKind.ReflectSpellItem));

    /// <summary>
    /// The player's item use (viewchar.pas:770-791) through the
    /// coordinator, with the picks SelectCombatTargets made.
    /// </summary>
    private static CombatSpellEffectResult Use(
        CombatSession session,
        CombatantState caster,
        IReadOnlyList<CombatantState> picks,
        IRandom random)
    {
        // viewchar.pas:772: an item casts its effect and $7F.
        var dust = new Item(
            new(10),
            "Dust",
            new(1),
            new StandardItemData(1, 63, 0))
        {
            Equipped = true,
        };
        caster.Character.AddItem(dust);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(1),
                new(9, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0xff, 0)),
        ]);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(random),
            SourceCombatSpellCatalog.Create(),
            baseItems: baseItems);

        var action = coordinator.ExecutePlayerSpell(
            session,
            caster,
            picks[^1],
            new(SpellKind.ReflectSpellItem),
            SpellCastSource.FromItem(dust),
            picks);

        return Assert.IsType<CombatSpellEffectResult>(action.Spell);
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static (
        CombatSession Session,
        CombatantState Caster,
        IReadOnlyList<CombatantState> Allies) Encounter(
        CharacterClass casterClass)
    {
        var caster = Combatant(1, "Caster", new(5, 5), CombatSide.Player);
        caster.Character.Progression.SetClassLevel((int)casterClass, 1);
        var allies = new[]
        {
            Combatant(2, "First", new(4, 5), CombatSide.Player),
            Combatant(3, "Second", new(6, 5), CombatSide.Player),
            Combatant(4, "Third", new(5, 4), CombatSide.Player),
            Combatant(5, "Fourth", new(5, 6), CombatSide.Player),
        };
        var enemy = Combatant(6, "Enemy", new(12, 12), CombatSide.Enemy);
        var session = new CombatSession(
            [caster, .. allies, enemy],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster, allies);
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
        return new(character, side, position, side == CombatSide.Player);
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
