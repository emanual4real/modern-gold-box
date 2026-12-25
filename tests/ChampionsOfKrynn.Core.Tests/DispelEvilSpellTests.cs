using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Dispel Evil, which CoK's source leaves empty (magic.pas:2061). DECIDED (user, 2026-12-24, MG-1): DKK's magic.pas:2253-2258 with
/// effects 4 and 34 (effhndlr.pas:726-730 and 984-998, DKK).
/// </summary>
public sealed class DispelEvilSpellTests
{
    private const byte Evil = 0x01;

    [Fact]
    public void TheCasterGetsBothDispelEffectsForARoundALevel()
    {
        var (session, caster, _) = Encounter();
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.DispelEvil),
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: false,
            Completed: true);

        new CombatSpellEffectDispatcher(SourceCombatSpellCatalog.Create(), new ConstantRandom(1)).Dispatch(session, cast);

        foreach (var effect in new[] { EffectKind.DispellingEvil, EffectKind.DispelEvil })
        {
            Assert.Equal(7, Assert.Single(caster.Character.Effects, node => node.Id == new EffectId(effect)).Duration);
        }
    }

    // Condition 4 runs on a weapon hit, so the touch is tried through an attack: a d20 of 20, the weapon's die, then the save.
    // The -7 on an evil attacker's roll is the shared handler, tested with DKK's (SpellEffectTests).
    [Theory]
    [InlineData(1, CreatureStatus.Gone, false)]
    [InlineData(20, CreatureStatus.Okay, true)]
    public void AHitSendsAwayAnEvilTargetThatFailsItsSave(int save, CreatureStatus status, bool kept)
    {
        var (session, caster, target) = Encounter();
        target.Character.Identity.CharacterType = Evil;
        target.Character.SavingThrows.Set(4, 10);
        caster.Character.AddEffect(new(new(EffectKind.DispellingEvil), 7, 0, 0));
        caster.Character.AddEffect(new(new(EffectKind.DispelEvil), 7, 0, 0));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        new CombatAttackCommand(new SequenceRandom(20, 4, save)).Execute(session, caster, target, new CombatAttackProfile(1, 1, 8));

        Assert.Equal(status, target.Character.Status);
        Assert.Equal(kept, caster.Character.HasEffect(new(EffectKind.DispellingEvil)));
        Assert.Equal(kept, caster.Character.HasEffect(new(EffectKind.DispelEvil)));
    }

    [Fact]
    public void TheConditionTablesRunBothEffects()
    {
        Assert.Contains(new EffectId(EffectKind.DispelEvil), CombatEffectConditionService.GetEffectIds(4));
        Assert.Contains(new EffectId(EffectKind.DispellingEvil), CombatEffectConditionService.GetEffectIds(11));
        Assert.Contains(new EffectId(EffectKind.BlindBreathOrBolt), CombatEffectConditionService.GetEffectIds(14));
        Assert.DoesNotContain(new EffectId(EffectKind.DispellingEvil), CombatEffectConditionService.GetEffectIds(14));
    }

    private static (CombatSession Session, CombatantState Caster, CombatantState Target) Encounter()
    {
        var caster = Combatant(1, new(2, 5), CombatSide.Player);
        caster.Character.Progression.SetClassLevel(0, 7);
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        var target = Combatant(2, new(3, 5), CombatSide.Enemy);
        var session = new CombatSession([caster, target], new ConstantRandom(1), arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        return (session, caster, target);
    }

    private static CombatantState Combatant(int id, CombatPosition position, CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"Combatant {id}", Race.Human, CharacterClass.Cleric, 0, 0), new(), new())
        {
            CurrentHitPoints = 30,
            MaximumHitPoints = 30,
            Appearance = new() { IconDimensions = 1 },
        };
        character.Runtime.Hostile = side == CombatSide.Player ? (sbyte)0 : (sbyte)1;
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) => index < values.Length
            ? Math.Clamp(values[index++], minimumInclusive, maximumInclusive)
            : minimumInclusive;
    }

    private sealed class ConstantRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
