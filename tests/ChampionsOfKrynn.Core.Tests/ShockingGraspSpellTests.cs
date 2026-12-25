using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1319-1323 SpellShockingGrasp:
/// ResolveSpell(spell, 0, False, RollDamageDice(1, 8) + GetCasterLevel, 12,
/// ''). Spell 20 has range base 255 (gdconsts), so ResolveSpell
/// (magic.pas:857-864) rolls AttackRoll(curChar, target, acCur[0])
/// (fxengine.pas:562-587); a miss sets damage to 0.
/// </summary>
public sealed class ShockingGraspSpellTests
{
    // THAC0 20 is stored as thac0Adj 40 (viewchar.pas:270 shows 60 -
    // thac0Adj); armor class 10 is stored as acCur[0] 50.
    private const byte Thac0Adj = 40;
    private const int ArmorClass = 10;

    [Theory]
    [InlineData(1, 3, 4)]
    [InlineData(5, 8, 13)]
    [InlineData(9, 1, 10)]
    public void HitDealsOneD8PlusCasterLevel(
        sbyte casterLevel,
        int die,
        int expected)
    {
        // The d8 is drawn in the handler before ResolveSpell, then the
        // d20; 20 always hits (fxengine.pas:570).
        var (session, cast, _, target) = CreateCast(casterLevel);

        var result = Dispatch(session, cast, die, 20);

        Assert.Equal(expected, result.AmountRolled);
        Assert.Equal(expected, result.AmountApplied);
        Assert.Equal(30 - expected, target.Character.CurrentHitPoints);
    }

    [Fact]
    public void NaturalOneMissesAndDealsNoDamage()
    {
        // fxengine.pas:569: only a roll above 1 can hit; ResolveSpell then
        // sets damage to 0 (magic.pas:861-863). The target's armor class
        // is easy enough for any other roll.
        var (session, cast, _, target) = CreateCast(3);
        target.Character.Runtime.FrontArmorClass = 40;

        var result = Dispatch(session, cast, 5, 1);

        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(30, target.Character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(9, false)]
    public void HitNeedsRollPlusThac0ToReachStoredArmorClass(
        int roll,
        bool hits)
    {
        // fxengine.pas:584: gAttackRoll + thac0Adj >= acCur[0];
        // 10 + 40 >= 50.
        var (session, cast, _, target) = CreateCast(3);

        var result = Dispatch(session, cast, 5, roll);

        Assert.Equal(hits ? 8 : 0, result.AmountApplied);
        Assert.Equal(hits ? 22 : 30, target.Character.CurrentHitPoints);
    }

    [Fact]
    public void BlindTargetIsEasierToHitOnlyThroughItsArmorClass()
    {
        // magic.pas:859 runs condition 11; EffBlind (effhndlr.pas:1056-1062)
        // lowers acCur[0] by 4 and gAttackRoll by 4, but AttackRoll then
        // replaces gAttackRoll with the d20 (fxengine.pas:568). So
        // 6 + 40 >= 46 hits.
        var (session, cast, _, target) = CreateCast(3);
        target.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = Dispatch(session, cast, 5, 6);

        Assert.Equal(8, result.AmountApplied);
    }

    [Fact]
    public void ProtectionFromEvilDoesNotLowerTheSpellAttackRoll()
    {
        // EffProtEvil (effhndlr.pas:809-816) takes 2 from gAttackRoll for
        // an evil caster under condition 11, which AttackRoll then
        // overwrites (fxengine.pas:568); 10 + 40 >= 50 still hits.
        var (session, cast, caster, target) = CreateCast(3, alignment: 2);
        target.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));

        var result = Dispatch(session, cast, 5, 10);

        Assert.True(caster.Character.Identity.Alignment == 2);
        Assert.Equal(8, result.AmountApplied);
    }

    [Fact]
    public void FlankedTargetIsAttackedAgainstItsFrontArmorClass()
    {
        // ResolveSpell passes acCur[0] (magic.pas:860-861); unlike a melee
        // attack (cbtacts.pas:818-828) it never picks the rear armor class.
        // 5 + 40 < 50 misses, though the rear armor class would allow it.
        var (session, cast, caster, target) = CreateCast(3);
        target.AttacksTaken = 2;
        target.AttackAngles = 5;
        target.Facing = CombatPositionGeometry.DirectionToward(
            caster.Position,
            target.Position);
        target.RearArmorClass = 30;

        var result = Dispatch(session, cast, 5, 5);

        Assert.Equal(0, result.AmountApplied);
    }

    [Fact]
    public void AttackerConditionTenRunsBeforeTheNonNegativeTest()
    {
        // fxengine.pas:571 then 583: the caster's Blind (condition 10,
        // -4) turns a 3 into -1, which misses however easy the armor class.
        var (session, cast, caster, target) = CreateCast(3);
        caster.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        target.Character.Runtime.FrontArmorClass = 40;

        var result = Dispatch(session, cast, 5, 3);

        Assert.Equal(0, result.AmountApplied);
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatSpellCastOutcome cast,
        params int[] rolls) =>
        new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom(rolls))
            .Dispatch(session, cast);

    private static (
        CombatSession Session,
        CombatSpellCastOutcome Cast,
        CombatantState Caster,
        CombatantState Target) CreateCast(
            sbyte casterLevel,
            sbyte alignment = 0)
    {
        var caster = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            alignment);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            casterLevel);
        caster.Character.Runtime.AdjustedThac0 = Thac0Adj;
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var target = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        target.Character.Runtime.FrontArmorClass = ArmorClass;
        var session = new CombatSession(
            [caster, target],
            new SequenceRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return (
            session,
            new(
                new(SpellKind.ShockingGrasp),
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                false,
                true),
            caster,
            target);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        sbyte alignment = 0)
    {
        var character =
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Mage,
                    0,
                    alignment),
                new(),
                new())
            {
                CurrentHitPoints = 30,
                MaximumHitPoints = 30,
            };
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            index >= values.Length
                ? minimumInclusive
                : Math.Clamp(
                    values[index++],
                    minimumInclusive,
                    maximumInclusive);
    }
}
