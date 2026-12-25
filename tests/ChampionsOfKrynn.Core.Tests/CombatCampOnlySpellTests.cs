using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Camp-only spells (spellTbl combatOk 0) cast in combat from a scroll:
/// viewchar.pas:760-824 UseItem never reads combatOk, calls Magic.CastSpell
/// at once, and calls EndActions only when combatOk is set (lines
/// 807-809). The handlers are the camp ones (spellDispatch,
/// magic.pas:2629-2735), aimed by SelectCombatTargets (cbtacts.pas:
/// 1114-1248).
/// </summary>
public sealed class CombatCampOnlySpellTests
{
    [Fact]
    public void ScrollCastIsImmediateAndLeavesInitiativeAndMovement()
    {
        // Read Magic (18): castTime 10 (gdconsts.pas:657-659) would delay
        // a CastSpellCombat cast (cbtacts.pas:1284), but UseItem casts at
        // once. Area 0 makes the reader the target whatever was aimed at.
        var (session, caster, target) = CreateEncounter();
        var scroll = AddScroll(caster, 18);
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));
        var initiative = caster.Initiative;
        var movement = caster.Movement;
        Assert.True(initiative > 0);
        Assert.False(command.IsDelayed(new(SpellKind.ReadMagic)));

        var outcome = command.Begin(
            session,
            caster,
            target,
            new(SpellKind.ReadMagic),
            SpellCastSource.FromItem(scroll));

        Assert.True(outcome.Completed);
        Assert.False(outcome.Delayed);
        Assert.Equal(caster.Character.Identity.Id, outcome.Target);
        Assert.Null(caster.QueuedSpell);
        Assert.Equal(initiative, caster.Initiative);
        Assert.Equal(movement, caster.Movement);
        Assert.Equal(new SpellId(0), FirstScrollSpell(scroll));
    }

    [Fact]
    public void CombatLegalScrollCastStillEndsActions()
    {
        // Lines 807-809: combatOk 1 or 2 runs EndActions.
        var (session, caster, target) = CreateEncounter();
        var scroll = AddScroll(caster, 29);
        new CombatSpellCommand(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Begin(
                session,
                caster,
                target,
                new(SpellKind.DetectInvisibility),
                SpellCastSource.FromItem(scroll));

        Assert.Equal(0, caster.Initiative);
        Assert.Equal(0, caster.Movement);
    }

    [Fact]
    public void MemorizedCampOnlySpellIsStillRefused()
    {
        // cbtacts.pas:1271-1275 CastSpellCombat: 'Camp Only Spell'.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.ReadMagic));
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));

        Assert.Throws<InvalidOperationException>(
            () => command.Begin(session, caster, target, new(SpellKind.ReadMagic)));
        Assert.Contains(
            caster.Character.Spells.Memorized,
            slot => slot?.Spell == new SpellId(SpellKind.ReadMagic));
    }

    [Fact]
    public void ReadMagicAndFindTrapsAffectTheReader()
    {
        // magic.pas:1217-1220 SpellDetection: ResolveSpell(spell, 0, False,
        // 0, 0, 'is affected'): effects 16 and 19.
        foreach (var (spell, effect) in new[] { (18, 16), (22, 19) })
        {
            var (session, caster, target) = CreateEncounter();
            var result = Cast(session, caster, target, spell);

            Assert.True(caster.Character.HasEffect(EffectId.FromChampions((byte)effect)));
            Assert.Contains(
                result.Events.OfType<CombatSpellPresentationEvent>(),
                presentation =>
                    presentation.Presentation.Text ==
                        "Combatant 1 is affected");
        }
    }

    [Fact]
    public void KnockAndRaiseDeadAreSpentToNoEffect()
    {
        // magic.pas:1421-1424 SpellKnock: spellTbl[31] has effect 0, so
        // ResolveSpell adds and prints nothing. A combat scroll of Raise
        // Dead targets its living reader (area 0), so nobody is raised.
        foreach (var spell in new[] { 31, 75 })
        {
            var (session, caster, target) = CreateEncounter();
            var effects = caster.Character.Effects.Count;
            var scroll = AddScroll(caster, spell);

            var result = Cast(session, caster, target, spell, scroll);

            Assert.Equal(effects, caster.Character.Effects.Count);
            Assert.DoesNotContain(
                result.Events,
                combatEvent => combatEvent is CombatCreatureMessageEvent);
            Assert.Equal(new SpellId(0), FirstScrollSpell(scroll));
        }
    }

    [Fact]
    public void SlowPoisonRestoresAPoisonedTargetAndAddsItsEffects()
    {
        // magic.pas:1374-1388: a poisoned target at 0 hit points gets 1,
        // status okay and inPlay 1; ResolveSpell adds effect 22 for 3780
        // (CalcSpellDuration, magic.pas:2306) at strength 255 with
        // 'is affected', then AddEffect(POISON_DAMAGE, 10, 255, True).
        var (session, caster, target) = CreateEncounter();
        caster.Character.AddEffect(new(KnownEffectIds.Poisoned, 0, 255, 0));
        caster.Character.CurrentHitPoints = 0;
        caster.Character.Status = CreatureStatus.Dying;

        var result = Cast(session, caster, caster, 26);

        Assert.Equal(1, caster.Character.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, caster.Character.Status);
        Assert.True(caster.Character.InPlay);
        var slowed = Assert.Single(
            caster.Character.Effects,
            effect => effect.Id == KnownEffectIds.SlowPoison);
        Assert.Equal((ushort)3780, slowed.Duration);
        Assert.Equal((byte)255, slowed.Strength);
        Assert.Equal((byte)1, slowed.OnRemove);
        var damage = Assert.Single(
            caster.Character.Effects,
            effect => effect.Id == KnownEffectIds.PoisonDamage);
        Assert.Equal((ushort)10, damage.Duration);
        Assert.Equal((byte)255, damage.Strength);
        Assert.Equal(KnownEffectIds.SlowPoison, result.EffectApplied);
        Assert.Contains(
            result.Events.OfType<CombatSpellPresentationEvent>(),
            presentation =>
                presentation.Presentation.Text ==
                    "Combatant 1 is affected");
    }

    [Fact]
    public void SlowPoisonLeavesATargetThatIsNotPoisonedAlone()
    {
        // magic.pas:1381: no POISONED effect, no change and no message.
        var (session, caster, target) = CreateEncounter();

        var result = Cast(session, caster, caster, 26);

        Assert.False(caster.Character.HasEffect(KnownEffectIds.SlowPoison));
        Assert.False(caster.Character.HasEffect(KnownEffectIds.PoisonDamage));
        Assert.Null(result.EffectApplied);
    }

    [Fact]
    public void StrengthAddsTheHitDieEffectToTheReader()
    {
        // magic.pas:1515-1554: the last class that applies picks the die
        // (cleric 1d6 over mage 1d4); 10 + 2 = 12 beats the base 10, so
        // effect 38 at 2 + 100 and RecalcAbility. No message.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Abilities[Ability.Strength] = new(10, 10);

        var result = Cast(session, caster, target, 35, random: 2);

        var effect = Assert.Single(
            caster.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.StrengthBonus);
        Assert.Equal((byte)102, effect.Strength);
        Assert.Equal(12, caster.Character.Abilities[Ability.Strength].Current);
        Assert.DoesNotContain(
            result.Events,
            combatEvent => combatEvent is CombatCreatureMessageEvent);
    }

    [Fact]
    public void StrengthReadsTheCurrentStrength()
    {
        // magic.pas:1536 adds the die to stats.cur; AdjustForNewStrength
        // (fxengine.pas:757-758) compares with the base. Current 16 + 2 =
        // 18 beats base 10.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Abilities[Ability.Strength] = new(10, 16);

        Cast(session, caster, target, 35, random: 2);

        var effect = Assert.Single(
            caster.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.StrengthBonus);
        Assert.Equal((byte)102, effect.Strength);
    }

    [Fact]
    public void CureDiseasePrintsIsCuredForEachDiseaseEffectRemoved()
    {
        // magic.pas:1574-1587 RemoveDiseaseEffects: RemoveEffectWithMessage
        // of 34, then of 43 with 44 and 31 removed; each finding prints
        // 'is Cured' (fxengine.pas:706-716). (A helpless reader, effect
        // 31, cannot take the Use action, so 31 is not set up here.)
        var (session, caster, target) = CreateEncounter();
        var character = caster.Character;
        character.AddEffect(new(KnownEffectIds.Diseased, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 0, 1, 0));

        var result = Cast(session, caster, target, 39);

        Assert.False(character.HasEffect(KnownEffectIds.Diseased));
        Assert.False(character.HasEffect(KnownEffectIds.DiseaseStrength));
        Assert.False(character.HasEffect(KnownEffectIds.DiseaseHitPoints));
        Assert.Equal(
            ["is Cured", "is Cured"],
            result.Events
                .OfType<CombatCreatureMessageEvent>()
                .Select(message => message.Text));
    }

    [Fact]
    public void NeutralizePoisonCuresAPoisonedReader()
    {
        // magic.pas:2013-2022.
        var (session, caster, target) = CreateEncounter();
        var character = caster.Character;
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 255, 0));
        character.AddEffect(new(KnownEffectIds.SlowPoison, 3780, 255, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 255, 1));

        var result = Cast(session, caster, target, 67);

        Assert.False(character.HasEffect(KnownEffectIds.Poisoned));
        Assert.False(character.HasEffect(KnownEffectIds.SlowPoison));
        Assert.False(character.HasEffect(KnownEffectIds.PoisonDamage));
        var message = Assert.Single(
            result.Events.OfType<CombatCreatureMessageEvent>());
        Assert.Equal("is unpoisoned", message.Text);
        Assert.True(message.Pause);
    }

    [Fact]
    public void NeutralizePoisonOnAnUnpoisonedReaderIsUnaffected()
    {
        // magic.pas:2024.
        var (session, caster, target) = CreateEncounter();

        var result = Cast(session, caster, target, 67);

        Assert.Equal(
            "is unaffected",
            Assert.Single(
                result.Events.OfType<CombatCreatureMessageEvent>()).Text);
    }

    private static CombatSpellEffectResult Cast(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        int spell,
        Item? scroll = null,
        int random = 1)
    {
        scroll ??= AddScroll(caster, spell);
        var catalog = SourceCombatSpellCatalog.Create();
        var outcome = new CombatSpellCommand(
                catalog,
                new FixedRandom(random))
            .Begin(
                session,
                caster,
                target,
                SpellId.FromChampions((byte)spell),
                SpellCastSource.FromItem(scroll));
        return new CombatSpellEffectDispatcher(
                catalog,
                new FixedRandom(random))
            .Dispatch(session, outcome);
    }

    private static Item AddScroll(CombatantState caster, int spell)
    {
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(SpellId.FromChampions((byte)spell), false),
                new(new(0), false),
                new(new(0), false)));
        caster.Character.AddItem(scroll);
        return scroll;
    }

    private static SpellId FirstScrollSpell(Item scroll) =>
        Assert.IsType<ScrollData>(scroll.Variant).First.Spell;

    private static (CombatSession, CombatantState, CombatantState) CreateEncounter()
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var target = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return (session, caster, target);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var character =
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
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
                Progression = new() { MovementBase = 12 },
            };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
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

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
