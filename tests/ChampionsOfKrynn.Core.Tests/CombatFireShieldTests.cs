using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2171-2202 SpellFireShield in combat, and the area-0 aim of
/// SelectCombatTargets (cbtacts.pas:1131-1135) that sends it to the caster.
/// </summary>
public sealed class CombatFireShieldTests
{
    private static readonly SpellId FireShield = new(SpellKind.FireShield);

    /// <summary>
    /// spellTbl[85] (gdconsts.pas:858-860): cast time 4, range 0.
    /// </summary>
    [Fact]
    public void CatalogHasFireShieldProfile()
    {
        var profile = SourceCombatSpellCatalog.Create().Get(FireShield);

        Assert.Equal(CombatSpellTargetMode.FireShield, profile.TargetMode);
        Assert.Equal(4, profile.CastTime);
        Assert.Equal(0, profile.Range);
    }

    /// <summary>
    /// Lines 2184-2190: Hot adds effect 50 with 'is protected', then 112
    /// with no message, both at strength 0, onRemove 0, for
    /// CalcSpellDuration(85) = 2 + 1 a level (magic.pas:826; mage 7 is 9).
    /// </summary>
    [Fact]
    public void HotAddsFireVulnerableThenZapAttackerWithOneMessage()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, caster, FireShieldChoice.Hot);

        Assert.Equal(["Mage is protected"], Describe(result.Events));
        Assert.Equal(
            [(50, 9, 0, 0), (112, 9, 0, 0)],
            Effects(caster));
        Assert.Equal(2, result.AmountApplied);
        Assert.Equal(KnownEffectIds.FireVulnerable, result.EffectApplied);
    }

    /// <summary>
    /// Lines 2191-2196: Cold adds effect 54 then 112, neither with a
    /// message.
    /// </summary>
    [Fact]
    public void ColdAddsColdVulnerableThenZapAttackerSilently()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, caster, FireShieldChoice.Cold);

        Assert.Empty(Describe(result.Events));
        Assert.Equal(
            [(54, 9, 0, 0), (112, 9, 0, 0)],
            Effects(caster));
        Assert.Equal(2, result.AmountApplied);
    }

    /// <summary>
    /// Lines 2197-2199: Y to 'Abort spell? ' ends the handler with nothing
    /// added.
    /// </summary>
    [Fact]
    public void AbortAddsNothing()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, caster, FireShieldChoice.Abort);

        Assert.Empty(caster.Character.Effects);
        Assert.Empty(Describe(result.Events));
        Assert.Equal(0, result.AmountApplied);
    }

    /// <summary>
    /// Lines 2179-2180: a quick-fight caster rolls RollDice(1, 10); above
    /// 5 is 'H', otherwise 'C'.
    /// </summary>
    [Theory]
    [InlineData(6, 50)]
    [InlineData(5, 54)]
    public void QuickFightCasterFlipsTheCoin(int roll, byte flameEffect)
    {
        var (session, caster, _) = Arena();
        caster.Character.Runtime.QuickFight = 1;

        Dispatch(session, caster, choice: null, new FixedRandom(roll));

        Assert.Equal(
            [flameEffect, (byte)112],
            caster.Character.Effects.Select(effect => effect.Id.ChampionsNumber));
    }

    /// <summary>
    /// fxengine.pas:1046-1049: a timed first copy of the effect is removed
    /// before the new one is added.
    /// </summary>
    [Fact]
    public void RecastReplacesTimedCopies()
    {
        var (session, caster, _) = Arena();
        caster.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 3, 0, 0));
        caster.Character.AddEffect(new(KnownEffectIds.ColdVulnerable, 3, 0, 0));

        Dispatch(session, caster, FireShieldChoice.Cold);

        Assert.Equal(
            [(54, 9, 0, 0), (112, 9, 0, 0)],
            Effects(caster).Order());
    }

    /// <summary>
    /// cbtacts.pas:1131-1135: area 0 makes curChar the only target, so a
    /// computer caster aiming its locked enemy (range 0, out of reach)
    /// still casts on itself. Line 1291 keeps only spellCast, so the
    /// delayed cast leaves the enemy lock alone; Complete then resolves on
    /// the caster with the player's answer.
    /// </summary>
    [Fact]
    public void AreaZeroCastAimedAtAnEnemyTargetsTheCaster()
    {
        var (session, caster, enemy) = Arena();
        caster.Character.Spells.SetMemorized(0, FireShield);
        caster.Target = enemy;
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));

        var begun = command.Begin(
            session,
            caster,
            enemy,
            FireShield,
            computerCaster: true);

        Assert.True(begun.Delayed);
        Assert.Equal(caster.Character.Identity.Id, begun.Target);
        Assert.Equal(FireShield, caster.QueuedSpell);
        Assert.Equal(enemy.Character.Identity.Id, caster.TargetId);

        // cbtacts.pas:1293-1300 moved the caster later in the order.
        for (var step = 0; !ReferenceEquals(session.Current, caster); step++)
        {
            Assert.True(step < 4, "The caster's turn did not come back.");
            session.AdvanceTurn();
        }
        var completed = command.Complete(
            session,
            caster,
            caster,
            fireShieldChoice: FireShieldChoice.Cold);

        Assert.Equal(caster.Character.Identity.Id, completed.Target);
        Assert.Equal(FireShieldChoice.Cold, completed.FireShieldChoice);
        Assert.Null(caster.QueuedSpell);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == FireShield);
    }

    private static IReadOnlyList<(int Id, int Duration, int Strength, int OnRemove)> Effects(
        CombatantState combatant) =>
        combatant.Character.Effects
            .Select(effect => (
                (int)effect.Id.ChampionsNumber,
                (int)effect.Duration,
                (int)effect.Strength,
                (int)effect.OnRemove))
            .ToArray();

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
        CombatantState caster,
        FireShieldChoice? choice,
        IRandom? random = null)
    {
        var cast = new CombatSpellCastOutcome(
            FireShield,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: true,
            Completed: true,
            FireShieldChoice: choice);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random ?? new FixedRandom(1))
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster, CombatantState Enemy) Arena()
    {
        var caster = new CombatantState(
            Character(1, "Mage"),
            CombatSide.Player,
            new(1, 1),
            true);
        var enemy = new CombatantState(
            Character(2, "Enemy"),
            CombatSide.Enemy,
            new(9, 1),
            false);
        enemy.Character.Runtime.Hostile = 1;
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        session.TakeEvents();
        while (!ReferenceEquals(session.Current, caster))
        {
            session.AdvanceTurn();
        }
        return (session, caster, enemy);
    }

    /// <summary>A mage 7: caster level 7 for spell 85.</summary>
    private static Character Character(int id, string name)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Mage,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 7);
        return character;
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
