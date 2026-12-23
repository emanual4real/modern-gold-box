using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1771-1791 HasteSlowLogic through 48 Haste (magic.pas:
/// 1793-1796) and 55 Slow (magic.pas:1924-1927) in combat.
/// </summary>
public sealed class CombatHasteSlowTests
{
    private static readonly CharacterId CasterId = new(1);

    /// <summary>
    /// spellTbl[48] and [55] (gdconsts.pas:747-749, 768-770): cast time 3,
    /// range base 6 and 9.
    /// </summary>
    [Theory]
    [InlineData(48, 3, 6)]
    [InlineData(55, 3, 9)]
    public void CatalogHasHasteAndSlowProfiles(byte spell, byte castTime, byte range)
    {
        var profile = SourceCombatSpellCatalog.Create().Get(SpellId.FromChampions(spell));

        Assert.Equal(CombatSpellTargetMode.HasteSlow, profile.TargetMode);
        Assert.Equal(castTime, profile.CastTime);
        Assert.Equal(range, profile.Range);
    }

    /// <summary>
    /// Lines 1780-1786 with SpellHaste's team (the caster's hostile byte):
    /// the caster level 3 budget is spent in list order by own-side
    /// targets only. The enemy is dropped; the slowed ally spends one and
    /// is only cured ('is Cured', fxengine.pas:712). Line 1787:
    /// ResolveSpell gives the kept ones Hasted at caster-level strength
    /// with 'is Hasted'. Lines 1788-1790: EffHasted then sets $10 on that
    /// strength, prints 'ages' and adds a year (effhndlr.pas:1124-1132).
    /// </summary>
    [Fact]
    public void HasteCuresSlowOrHastesOwnSideThenAges()
    {
        var (session, all) = Arena(
            (CombatSide.Player, 0),
            (CombatSide.Enemy, 1),
            (CombatSide.Player, 0),
            (CombatSide.Player, 0));
        var (caster, enemy, slowed, ally) = (all[0], all[1], all[2], all[3]);
        slowed.Character.AddEffect(new(KnownEffectIds.Slowed, 5, 3, 0));
        slowed.Character.AddEffect(new(KnownEffectIds.Slowed, 5, 4, 0));

        var result = Dispatch(session, 48, all);

        Assert.Equal(
            [
                "3: is Cured (pause)",
                "Character 1 is Hasted",
                "Character 4 is Hasted",
                "1: ages (pause)",
                "4: ages (pause)",
            ],
            Describe(result.Events));
        foreach (var hasted in new[] { caster, ally })
        {
            var effect = Assert.Single(hasted.Character.Effects);
            Assert.Equal(KnownEffectIds.Hasted, effect.Id);
            Assert.Equal(0x13, effect.Strength);
            Assert.Equal(21, hasted.Character.Identity.Age);
        }
        // RemoveEffectWithMessage removes only the first Slowed node.
        Assert.Equal(4, Assert.Single(slowed.Character.Effects).Strength);
        Assert.Empty(enemy.Character.Effects);
        Assert.Equal(20, slowed.Character.Identity.Age);
        Assert.Equal(3, result.AmountApplied);
    }

    /// <summary>
    /// Line 1781: the budget is the caster level (3), so a fourth own-side
    /// target is dropped.
    /// </summary>
    [Fact]
    public void HasteReachesNoMoreTargetsThanTheCasterLevel()
    {
        var (session, all) = Arena(
            (CombatSide.Player, 0),
            (CombatSide.Player, 0),
            (CombatSide.Player, 0),
            (CombatSide.Player, 0));

        Dispatch(session, 48, all);

        Assert.All(
            all.Take(3),
            target => Assert.True(
                target.Character.HasEffect(KnownEffectIds.Hasted)));
        Assert.Empty(all[3].Character.Effects);
    }

    /// <summary>
    /// SpellSlow's team is EnemyTeam(curChar) (charhlp.pas:1353-1360): a
    /// player caster's enemies. A hasted enemy is only cured; the other
    /// enemy takes Slowed with 'is Slowed'; the caster is dropped. Slowed
    /// draws no 'ages'.
    /// </summary>
    [Fact]
    public void SlowCuresHasteOrSlowsTheEnemyTeam()
    {
        var (session, all) = Arena(
            (CombatSide.Player, 0),
            (CombatSide.Enemy, 1),
            (CombatSide.Enemy, 1));
        var (caster, hasted, other) = (all[0], all[1], all[2]);
        hasted.Character.AddEffect(new(KnownEffectIds.Hasted, 5, 0x13, 0));

        var result = Dispatch(session, 55, all);

        Assert.Equal(
            ["2: is Cured (pause)", "Character 3 is Slowed"],
            Describe(result.Events));
        Assert.Empty(caster.Character.Effects);
        Assert.Empty(hasted.Character.Effects);
        var slowed = Assert.Single(other.Character.Effects);
        Assert.Equal(KnownEffectIds.Slowed, slowed.Id);
        Assert.Equal(3, slowed.Strength);
    }

    /// <summary>
    /// An enemy caster's Slow takes the player side (EnemyTeam gives
    /// PLAYER for any hostile byte but 0).
    /// </summary>
    [Fact]
    public void EnemySlowTargetsThePlayerSide()
    {
        var (session, all) = Arena(
            (CombatSide.Enemy, 1),
            (CombatSide.Player, 0));

        Dispatch(session, 55, all);

        Assert.Empty(all[0].Character.Effects);
        Assert.True(all[1].Character.HasEffect(KnownEffectIds.Slowed));
    }

    /// <summary>
    /// fxengine.pas:1046-1048 keeps an untimed Hasted copy, so the new one
    /// goes behind it. TriggerEffect's HasEffect finds that first copy,
    /// which already has $10, so nothing ages.
    /// </summary>
    [Fact]
    public void FirstHastedCopyWithAgedBitDoesNotAgeAgain()
    {
        var (session, all) = Arena((CombatSide.Player, 0));
        all[0].Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0x11, 0));

        var result = Dispatch(session, 48, all);

        Assert.Equal(["Character 1 is Hasted"], Describe(result.Events));
        Assert.Equal(
            [0x11, 0x03],
            all[0].Character.Effects.Select(effect => (int)effect.Strength));
        Assert.Equal(20, all[0].Character.Identity.Age);
    }

    /// <summary>
    /// cbtacts.pas:222-238 BeginRound runs condition 18 (fxengine.pas:
    /// 459-461) for both attack rates and movement. EffHasted
    /// (effhndlr.pas:1124-1132) ages the creature and prints 'ages' only on
    /// the first trigger, marking strength bit $10; later triggers only
    /// double the rate.
    /// </summary>
    [Fact]
    public void FirstRoundTriggerAgesOnceWithMessage()
    {
        var combatant = new CombatantState(
            Character(1),
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.Character.AddEffect(new(KnownEffectIds.Hasted, 0, 0x01, 0));
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        _ = session.TakeEvents();

        session.BeginRound();

        Assert.Equal(
            ["1: ages (pause)"],
            Describe(session.TakeEvents().OfType<CombatCreatureMessageEvent>()));
        Assert.Equal(21, combatant.Character.Identity.Age);
        Assert.Equal(0x11, Assert.Single(combatant.Character.Effects).Strength);

        while (session.AdvanceTurn())
        {
        }
        session.EndRound();
        _ = session.TakeEvents();
        session.BeginRound();

        Assert.DoesNotContain(
            session.TakeEvents().OfType<CombatCreatureMessageEvent>(),
            message => message.Text == "ages");
        Assert.Equal(21, combatant.Character.Identity.Age);
    }

    /// <summary>
    /// The source has no condition 18 when a combat record is built, so the
    /// port's seeded movement must not consume Haste's first trigger.
    /// </summary>
    [Fact]
    public void BuildingCombatantDoesNotAge()
    {
        var character = Character(1);
        character.AddEffect(new(KnownEffectIds.Hasted, 0, 0x01, 0));

        _ = new CombatantState(character, CombatSide.Player, new(1, 1), true);

        Assert.Equal(20, character.Identity.Age);
        Assert.Equal(0x01, Assert.Single(character.Effects).Strength);
    }

    /// <summary>effhndlr.pas:1129: Inc on the Word age wraps.</summary>
    [Fact]
    public void HasteAgingWrapsWordAge()
    {
        var character = Character(1);
        character.Identity.Age = ushort.MaxValue;
        character.AddEffect(new(KnownEffectIds.Hasted, 0, 0x01, 0));
        var aged = 0;

        var rate = new RateEffectService().Apply(
            character,
            24,
            EffectModifierKind.MovementRate,
            () => aged++);

        Assert.Equal(48, rate);
        Assert.Equal(1, aged);
        Assert.Equal(0, character.Identity.Age);
    }

    private static IReadOnlyList<string> Describe(IEnumerable<CombatEvent> events) =>
        events.Select(e => e switch
        {
            CombatCreatureMessageEvent message =>
                $"{message.Creature.Value}: {message.Text}" +
                (message.Pause ? " (pause)" : ""),
            CombatSpellPresentationEvent presentation =>
                presentation.Presentation.Text ?? "",
            _ => e.ToString()!,
        }).ToArray();

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        byte spell,
        IReadOnlyList<CombatantState> targets)
    {
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            CasterId,
            targets[0].Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: targets[0].Position,
            AreaTargets: targets
                .Select(target => target.Character.Identity.Id)
                .ToArray());
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState[] Combatants) Arena(
        params (CombatSide Side, sbyte Hostile)[] members)
    {
        var combatants = members
            .Select((member, index) =>
            {
                var combatant = new CombatantState(
                    Character(index + 1),
                    member.Side,
                    new(1 + index * 2, 1),
                    member.Side == CombatSide.Player);
                combatant.Character.Runtime.Hostile = member.Hostile;
                return combatant;
            })
            .ToArray();
        var session = new CombatSession(combatants, new FixedRandom(1));
        session.Start();
        session.BeginRound();
        session.TakeEvents();
        return (session, combatants);
    }

    /// <summary>A cleric 1 / mage 3, age 20: caster level 3 for 48 and 55.</summary>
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
        character.Identity.Age = 20;
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
