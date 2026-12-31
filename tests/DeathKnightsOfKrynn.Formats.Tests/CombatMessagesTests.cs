using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from charhlp.pas (DKK) AnnounceHealStatus 1353, magic.pas PrintCastSpellMsg 2810 and fxengine.pas AddEffectWithMessage.
public sealed class CombatMessagesTests
{
    private sealed class Log : ICombatMessages
    {
        public List<string> Lines { get; } = [];

        public void CreatureMessage(RoundCreature creature, string text, bool pause) => Lines.Add($"msg:{text}:{pause}");

        public void NameAnimation(RoundCreature creature, bool effect, string text) => Lines.Add($"anim:{text}:{effect}");

        public void SpellLine(string text) => Lines.Add($"line:{text}");
    }

    private static RoundCreature Hurt(int current, int maximum)
    {
        var c = ResistanceEffectTests.Creature(0, 5);
        c.Character = c.Character.With(_w => { _w.HitPoints = c.Character.HitPoints.With(_w => { _w.Current = (byte)current; _w.Maximum = (byte)maximum; }); });
        return c;
    }

    [Fact]
    public void FullHitPointsAreFullyHealed()
    {
        var log = new Log();
        CombatMessageRules.AnnounceHealStatus(log, Hurt(20, 20));
        Assert.Equal(["msg:is fully healed:True"], log.Lines);
    }

    [Fact]
    public void LowerHitPointsArePartiallyHealed()
    {
        var log = new Log();
        CombatMessageRules.AnnounceHealStatus(log, Hurt(10, 20));
        Assert.Equal(["msg:is partially healed:True"], log.Lines);
    }

    [Fact]
    public void CastInCombatPrintsTheSpellLine()
    {
        var log = new Log();
        CombatMessageRules.PrintCastSpellMessage(log, Hurt(1, 1), "Sleep");
        Assert.Equal(["msg:casts a spell:True", "line:Spell: Sleep"], log.Lines);
    }

    // magic.pas:SpellPrayer (DKK 1833-1839): the caster is shown "is praying".
    [Fact]
    public void PrayerAnnouncesTheCasterPraying()
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(true, 1, self);
        engine.State.CurrentCreature = self;
        var log = new Log();
        engine.Messages = log;
        var caster = new SpellCaster(engine, (_, _) => true, _ => false);
        caster.InitSpellFns();

        caster.CastSpell(42, true, true, () => { engine.State.SpellTargets.Add(self); return true; }, () => false, () => { }, () => false);

        Assert.Equal(["msg:casts a spell:True", "line:Spell: Prayer", "anim:is praying:True"], log.Lines);
    }

    // magic.pas:2668-2670 (DKK) EffGazeCharm: the gazer turns toward the creature it picked (DirectionToward).
    [Fact]
    public void AGazingCreatureTurnsTowardItsTarget()
    {
        var gazer = ResistanceEffectTests.Creature(1, 5);
        var target = ResistanceEffectTests.Creature(0, 12);
        var engine = ResistanceEffectTests.Engine(true, 1, gazer, target);
        engine.State.CurrentCreature = gazer;
        engine.Messages = new Log();
        var caster = new SpellCaster(engine, (_, _) => true, _ => false)
        {
            SelectTargets = _ =>
            {
                engine.State.SpellTargets.Clear();
                engine.State.SpellTargets.Add(target);
                return true;
            },
        };

        caster.EffGazeCharm(new(gazer, null, false));

        Assert.Equal(GridDirection.East, gazer.Facing);
    }

    [Fact]
    public void ASaveThatNegatesPrintsUnaffected()
    {
        var target = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(true, 1, target);
        var log = new Log();
        engine.Messages = log;
        Assert.False(engine.AddEffectWithMessage(target, 1, 5, 0, false, true, true, "is slowed"));
        Assert.Equal(["msg:is unaffected:True"], log.Lines);
    }

    [Fact]
    public void AnAddedEffectPrintsItsMessageOnlyWhenGiven()
    {
        var target = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(true, 1, target);
        var log = new Log();
        engine.Messages = log;
        Assert.True(engine.AddEffectWithMessage(target, 1, 5, 0, false, false, false, "is slowed"));
        Assert.True(engine.AddEffectWithMessage(target, 2, 5, 0, false, false, false));
        Assert.Equal(["anim:is slowed:True"], log.Lines);
    }

    [Fact]
    public void CastSpellInCombatAnnouncesItAndOutsideDoesNot()
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(true, 1, self);
        engine.State.CurrentCreature = self;
        var log = new Log();
        engine.Messages = log;
        var caster = new SpellCaster(engine, (_, _) => true, _ => false);
        caster.CastSpell(1, true, true, () => true, () => false, () => { }, () => false);
        Assert.Contains("msg:casts a spell:True", log.Lines);
        log.Lines.Clear();
        caster.CastSpell(1, false, true, () => true, () => false, () => { }, () => false);
        Assert.DoesNotContain("msg:casts a spell:True", log.Lines);
    }
}
