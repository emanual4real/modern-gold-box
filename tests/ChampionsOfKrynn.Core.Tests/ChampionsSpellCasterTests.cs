using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsSpellCasterTests
{
    private const byte Floor = 23;

    // magic.pas:1212 and 907-990 (CoK): 1d8, with the cast announced and the spell spent.
    [Fact]
    public void CauseLightWoundsHurtsTheTargetAndSpendsTheSpell()
    {
        var (fight, caster, _, target) = Setup(new Highest());
        var spent = false;

        Assert.True(Cast(fight, caster, SpellKind.CauseLightWounds, target, () => spent = true));

        Assert.Equal(12, target.Character.CurrentHitPoints);
        Assert.True(spent);
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "casts a spell");
    }

    // magic.pas:1194 (CoK): the other side only; an adjacent enemy stays a target (MG-8).
    [Fact]
    public void CurseAffectsOnlyTheOtherSide()
    {
        var (fight, caster, friend, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.Curse, target, () => { }, friend);

        Assert.True(Has(target, EffectKind.Curse));
        Assert.False(Has(friend, EffectKind.Curse));
    }

    // magic.pas:1243-1244 (CoK): type flags above 1 are unaffected; DKK's own rule differs (MG-2).
    [Fact]
    public void CharmPersonLeavesATypedCreatureUnaffected()
    {
        var (fight, caster, _, target) = Setup(new Ones(), targetType: 2);

        Cast(fight, caster, SpellKind.CharmPersonMage, target, () => { });

        Assert.Equal(CombatSide.Enemy, target.Side);
        Assert.Contains(fight.Cues.Cues, cue => cue.Text == "is unaffected");
    }

    // magic.pas:935-941 (CoK): with effect 74 a d2 of 1 ends the cast and keeps the spell.
    [Fact]
    public void AMiscastKeepsTheSpell()
    {
        var (fight, caster, _, target) = Setup(new Ones());
        caster.Character.AddEffect(new(KnownEffectIds.RandomDispelMagic, 0, 0, 0));
        var spent = false;

        Assert.False(Cast(fight, caster, SpellKind.CauseLightWounds, target, () => spent = true));

        Assert.False(spent);
        Assert.Equal(20, target.Character.CurrentHitPoints);
    }

    // magic.pas:950-956 (CoK): the caster turns to the first direction from north whose arc holds the cell aimed at.
    [Fact]
    public void TheCasterTurnsTowardTheAimedCell()
    {
        var (fight, caster, _, target) = Setup(new Ones());

        Cast(fight, caster, SpellKind.ItemSpell60, target, () => { });

        Assert.Equal(GridDirection.East, caster.Facing);
    }

    // magic.pas:942-943 (CoK): 'casts' is printed only when no item is used.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void OnlyASpellIsAnnouncedNotAnItem(bool usingItem, bool said)
    {
        var (fight, caster, _, target) = Setup(new Ones());
        fight.Effects.State.UsingItem = usingItem;

        Cast(fight, caster, SpellKind.ItemSpell60, target, () => { });

        Assert.Equal(said, fight.Cues.Cues.Any(cue => cue.Text == "casts a spell"));
    }

    // magic.pas:1964-1971 (CoK): 1d6 + 20 on the aimed cell, electrical.
    [Fact]
    public void TheJavelinStrikesTheAimedCreature()
    {
        var (fight, caster, _, target) = Setup(new Ones());
        target.Character.CurrentHitPoints = 60;
        target.Character.MaximumHitPoints = 60;

        Cast(fight, caster, SpellKind.ItemSpell60, target, () => { });

        Assert.True(target.Character.CurrentHitPoints <= 39);
    }

    private static bool Has(CombatantState creature, EffectKind effect) =>
        creature.Character.HasEffect(new EffectId(effect));

    private static bool Cast(
        ChampionsFight fight, CombatantState caster, SpellKind spell, CombatantState target, Action spend,
        CombatantState? alsoPicked = null)
    {
        var casting = new ChampionsSpellCaster(fight);
        var state = fight.Effects.State;
        state.CurrentCreature = caster;
        return casting.CastSpell(
            (byte)spell, inCombat: true, noPrompt: true,
            () =>
            {
                state.SpellTargets.Clear();
                state.SpellTargets.Add(target);
                if (alsoPicked is not null)
                {
                    state.SpellTargets.Add(alsoPicked);
                }

                (state.TargetX, state.TargetY) = ((byte)target.X, (byte)target.Y);
                return true;
            },
            () => true, spend, () => false);
    }

    private static (ChampionsFight Fight, CombatantState Caster, CombatantState Friend, CombatantState Target) Setup(
        IRandom dice, byte targetType = 0)
    {
        var caster = Creature(1, CombatSide.Player, 5);
        var friend = Creature(2, CombatSide.Player, 6);
        var target = Creature(3, CombatSide.Enemy, 12, targetType);
        var fight = new ChampionsFight(
            [caster, friend, target], new CombatArenaGrid(new ChampionsCombatPolicy(), Floor),
            new ReadiedItemQuery(new BaseItemCatalog([])), dice, new AttackSounds(1, 2, 3));
        return (fight, caster, friend, target);
    }

    private static CombatantState Creature(int id, CombatSide side, int x, byte type = 0)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Cleric, 0, 0) { CharacterType = type }, new(), new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
        };
        return new CombatantState(character, side, new(x, 5), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private sealed class Ones : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
