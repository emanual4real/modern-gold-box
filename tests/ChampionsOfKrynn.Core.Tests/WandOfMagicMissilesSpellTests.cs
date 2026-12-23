using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1989-1992 SpellWandOfMagicMissiles (spellDispatch 65,
/// magic.pas:2693): ResolveSpell(currentSpell, 0, False,
/// RollDamageDice(2, 4) + 2, 8, ''). spellTbl[65] (gdconsts.pas:798-800):
/// castClass 4, level 6, range base 12, area 4, saveEffect 0, no effect,
/// cast time 0. ResolveSpell (magic.pas:841-874) rolls no save and no
/// attack (range base 12), then InflictNonWeaponDamage
/// (fxengine.pas:974-1033) runs condition 6.
/// </summary>
public sealed class WandOfMagicMissilesSpellTests
{
    private static readonly SpellId Wand = new(SpellKind.Spell65);

    [Fact]
    public void WandProfileUsesTheSpellTableAndHandlerValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Wand);

        var profile = SourceCombatSpellCatalog.Create().Get(Wand);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(0, profile.CastTime);
        Assert.Equal(12, profile.Range);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal(CombatSpellDamageMode.Fixed, profile.DamageMode);
        Assert.Equal(2, profile.DiceCount);
        Assert.Equal(4, profile.DiceSides);
        Assert.Equal(2, profile.Modifier);
        Assert.Equal(8, profile.ElementMask);
        Assert.Null(profile.EffectMessage);
        Assert.Equal(4, definition.CastClass);
        Assert.Equal(6, definition.Level);
        Assert.Equal(12, definition.RangeBase);
        Assert.Equal(4, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Fact]
    public void TwoD4PlusTwoStrikesWithNoSaveFromMagic()
    {
        var (session, caster, target) = CreateEncounter();
        // Only the two d4: saveEffect 0 skips RollSavingThrow
        // (magic.pas:855-856).
        var random = new SequenceRandom(3, 4);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(9, result.AmountRolled);
        Assert.Equal(9, result.AmountApplied);
        Assert.Equal(40 - 9, target.Character.CurrentHitPoints);
        // fxengine.pas:995-1002: mask 8 and $F7 = 0 names no element, and
        // (8 and $08) = 8 adds "from Magic".
        Assert.Contains(
            new CombatNonWeaponDamageEvent(target.Character.Identity.Id, 9, 8),
            result.Events!);
        Assert.Equal(
            "takes 9 points of damage from Magic",
            CombatNonWeaponDamageService.DamageText(9, 8));
        random.AssertExhausted();
    }

    [Theory]
    // charhlp.pas:1463-1467: no cleric or mage levels (and knight < 9,
    // ranger < 8) gives 6 whatever the spell. Otherwise castClass 4 gives
    // 12 (line 1515), and the item override (lines 1517-1518) skips
    // castClass 4. fxengine.pas:359: chance := resist + (11 - lvl) * 5.
    [InlineData(9, 25, true)]
    [InlineData(9, 26, false)]
    [InlineData(0, 55, true)]
    [InlineData(0, 56, false)]
    public void MagicResistanceUsesTheWandsCasterLevel(
        sbyte mageLevel,
        int d100,
        bool resisted)
    {
        var (session, caster, target) = CreateEncounter(mageLevel);
        target.Character.Runtime.MagicResistance = 30;
        var random = new SequenceRandom(1, 1, d100);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(resisted ? 0 : 4, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void ALowResistanceWrapsToAlmostCertainResistance()
    {
        // fxengine.pas:359: chance is a Byte, so 3 + (11 - 12) * 5 = -2
        // becomes 254, and any d100 resists.
        var (session, caster, target) = CreateEncounter(mageLevel: 9);
        target.Character.Runtime.MagicResistance = 3;
        var random = new SequenceRandom(4, 4, 100);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(40, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void MirrorImageCanAbsorbTheMissiles()
    {
        // Area 4 leaves multiTarget 0 (cbtacts.pas:1128), so
        // EffMirrorImage (effhndlr.pas:1004-1013) absorbs on a die above 1.
        var (session, caster, target) = CreateEncounter();
        target.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 0x20, 0));
        var random = new SequenceRandom(2, 2, 2);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(40, target.Character.CurrentHitPoints);
        Assert.Equal(
            0x1F,
            target.Character.Effects.Single(effect =>
                effect.Id == KnownEffectIds.MirrorImage).Strength);
        random.AssertExhausted();
    }

    [Fact]
    public void AReflectionTurnsTheMissilesOnTheCaster()
    {
        // Area 4 is below 8: a d10 of 1 reflects (effhndlr.pas:1582-1583)
        // and InflictNonWeaponDamage's creature becomes curChar (line 1595).
        var (session, caster, target) = CreateEncounter();
        target.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var random = new SequenceRandom(4, 4, 1);

        Dispatch(session, caster, target, random);

        Assert.Equal(40, target.Character.CurrentHitPoints);
        Assert.Equal(40 - 10, caster.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Wand,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            Source: new(SpellCastSourceKind.Item));
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster, CombatantState Target)
        CreateEncounter(sbyte mageLevel = 5)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        if (mageLevel > 0)
        {
            caster.Character.Progression.SetClassLevel(
                (int)CharacterClass.Mage,
                mageLevel);
        }
        var target = Combatant(2, "Orc", new(5, 5), CombatSide.Enemy);
        var session = new CombatSession(
            [caster, target],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(23));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster, target);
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
            CurrentHitPoints = 40,
            MaximumHitPoints = 40,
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
