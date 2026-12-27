using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from camp.pas (DKK): CampSpellPrepTime 54, ResetMemorize 168, ResetScribe 180, SpellSlotsRemaining 211,
// CanDoSpellActivity 249, DisplaySpellSlots 301, RestForSpellPrep 390, SortMemorizedSpells 413, CampMemorizeMenu 433, CampScribeMenu 489,
// CampDisplayMenu 572, OrderMoveUp 700, OrderMoveDown 731, CampDifficultyMenu 823, CampSpeedMenu 843, CampFixMenu 926-1245.
public sealed class CampRulesTests
{
    private static byte[][] Slots(Action<byte[][]>? set = null)
    {
        var slots = Enumerable.Range(0, 4).Select(_ => new byte[8]).ToArray();
        set?.Invoke(slots);
        return slots;
    }

    private static DeathKnightsCharacter Caster(IEnumerable<MemorizedSpell>? memorized = null, Action<byte[][]>? slots = null, sbyte clericLevel = 1)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        var levels = c.Progression.ClassLevels.ToArray();
        levels[0] = clericLevel;
        return c.With(_w => {
            _w.Progression = c.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Spells = new SpellBlock([.. memorized ?? []], new byte[114], Slots(slots));
         });
    }

    private static byte SpellOfLevel(int level, int castClass)
    {
        for (byte spell = 1; spell < 114; spell++)
        {
            if (SpellTable.Get(spell) is { } row && row.Level == level && row.CastClass == castClass)
            {
                return spell;
            }
        }

        throw new InvalidOperationException();
    }

    [Fact]
    public void PrepTimeIsFourHoursPlusFifteenMinutesALevel()
    {
        var one = SpellOfLevel(1, 0);
        var c = Caster([new MemorizedSpell(0, one, true), new MemorizedSpell(1, one, false)]);
        var minutes = CampRules.SpellPrepTime(c);
        Assert.Equal(4 * 60 + 15, minutes);
        Assert.Equal(4, c.SpellPreparation);
    }

    [Fact]
    public void PrepTimeIsSixHoursForAHighLevelSpellAndNothingForNothing()
    {
        var three = SpellOfLevel(3, 0);
        var c = Caster([new MemorizedSpell(0, three, true)]);
        var minutes = CampRules.SpellPrepTime(c);
        Assert.Equal(6 * 60 + 45, minutes);
        Assert.Equal(6, c.SpellPreparation);
        Assert.Equal(0, CampRules.SpellPrepTime(Caster()));
        var disabled = Caster([new MemorizedSpell(0, three, true)]);
        Assert.Equal(0, CampRules.SpellPrepTime(disabled.With(_w => { _w.Enabled = false; })));
    }

    [Fact]
    public void PrepTimeCountsScrollSpells()
    {
        var one = SpellOfLevel(1, 0);
        var scroll = new Item("", 39, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, [new ScrollSpell(one, true), new ScrollSpell(0, false), new ScrollSpell(0, false)]);
        var minutes = CampRules.SpellPrepTime(Caster().With(_w => { _w.Items = [scroll]; }));
        Assert.Equal(4 * 60 + 15, minutes);
    }

    [Fact]
    public void ResetsDropPendingSpellsAndScrollMarks()
    {
        var one = SpellOfLevel(1, 0);
        var c = Caster([new MemorizedSpell(0, one, true), new MemorizedSpell(1, one, false)]).With(_w => { _w.SpellPreparation = 4; });
        CampRules.ResetMemorize(c);
        Assert.Single(c.Spells!.Memorized);
        Assert.Equal(0, c.SpellPreparation);
        var scroll = new Item("", 39, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, [new ScrollSpell(one, true), new ScrollSpell(0, false), new ScrollSpell(0, false)]);
        var party = new List<DeathKnightsCharacter> { Caster().With(_w => { _w.Items = [scroll]; }) };
        CampRules.ResetPartySpellActivities(party);
        Assert.False(party[0].Items[0].ScrollSpells![0].Pending);
    }

    [Fact]
    public void SlotsRemainingCountMemorizedAndPending()
    {
        var one = SpellOfLevel(1, 0);
        var c = Caster([new MemorizedSpell(0, one, false), new MemorizedSpell(1, one, true)], s => s[0][0] = 3);
        Assert.Equal(1, CampRules.SpellSlotsRemaining(c, 1, 0, out var used));
        Assert.Equal(2, used);
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(6, 0)]
    [InlineData(1, 1)]
    public void SpecialSlotsFollowTheDeity(int deity, int expected)
    {
        var c = Caster();
        c = c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Deity = (sbyte)deity; }); });
        Assert.Equal(expected, CampRules.SpellSlotsRemaining(c, 0, 2, out _));
    }

    [Fact]
    public void SpecialSlotsLoseTheMemorizedGifts()
    {
        var c = Caster([new MemorizedSpell(0, 102, false)]);
        c = c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Deity = 4; }); });
        Assert.Equal(2, CampRules.SpellSlotsRemaining(c, 0, 2, out _));
    }

    [Fact]
    public void ActivitiesAreRefusedWithAMessage()
    {
        var c = Caster();
        Assert.Null(CampRules.CanDoSpellActivity(c, SpellActivity.Cast, false));
        // DECIDED (user, 2026-12-26): the full messages, not DKK's cut-off ones (gdconsts.pas:1097-1105).
        Assert.Equal("cannot cast spells in this area", CampRules.CanDoSpellActivity(c, SpellActivity.Cast, true));
        Assert.Null(CampRules.CanDoSpellActivity(c, SpellActivity.Memorize, true));
        Assert.Equal("is in no condition to memorize spells", CampRules.CanDoSpellActivity(c.With(_w => { _w.Enabled = false; }), SpellActivity.Memorize, false));
        Assert.Equal("is in no condition to scribe any scrolls", CampRules.CanDoSpellActivity(c.With(_w => { _w.Status = CreatureStatus.Animated; }), SpellActivity.Scribe, false));
    }

    [Fact]
    public void SlotDisplayShowsFreeSlotsBlanksTheRestAndTheMoonBonus()
    {
        var c = Caster(null, s => s[0][0] = 2);
        var shown = CampRules.DisplaySpellSlots(c, 0);
        Assert.True(shown.Any);
        Assert.True(shown.Available[0]);
        Assert.Equal("2", shown.Text[0][0]);
        Assert.Equal(" ", shown.Text[0][1]);
        Assert.Equal(0, shown.BonusSlots);
        var levels = c.Progression.ClassLevels.ToArray();
        levels[5] = 3;
        var mage = c.With(_w => { _w.Progression = c.Progression.With(_w => { _w.ClassLevels = levels; }); _w.Identity = c.Identity.With(_w => { _w.RobeOrder = 1; }); });
        Assert.Equal(2, CampRules.DisplaySpellSlots(mage, 2).BonusSlots);
        Assert.Equal(1, CampRules.DisplaySpellSlots(mage, 1).BonusSlots);
        Assert.Equal(0, CampRules.DisplaySpellSlots(mage, 3).BonusSlots);
    }

    [Fact]
    public void RestForPrepSetsTheRestTimeToTheLongest()
    {
        var one = SpellOfLevel(1, 0);
        var party = new List<DeathKnightsCharacter> { Caster([new MemorizedSpell(0, one, true)]), Caster() };
        var rest = new ushort[7];
        CampRules.SpellPrepRestTime(party, rest);
        Assert.Equal<ushort>([0, 5, 1, 4, 0, 0, 0], rest); // 255 minutes: 4 hours, 15 minutes
        Assert.Equal(4, party[0].SpellPreparation);
    }

    [Fact]
    public void MemorizedSpellsAreSortedByIdIgnoringTheirPendingBit()
    {
        var c = Caster([new MemorizedSpell(0, 9, true), new MemorizedSpell(1, 3, false), new MemorizedSpell(2, 6, false)]);
        CampRules.SortMemorizedSpells(c);
        Assert.Equal([3, 6, 9], c.Spells!.Memorized.OrderBy(m => m.Slot).Select(m => (int)m.Spell));
        Assert.True(c.Spells.Memorized.Single(m => m.Spell == 9).Pending);
    }

    [Fact]
    public void MemorizeNeedsAFreeSlotOrAMoonBonus()
    {
        var one = SpellOfLevel(1, 0);
        var c = Caster(null, s => s[0][0] = 1);
        Assert.True(CampRules.TryMemorize(c, one, 0, out _));
        Assert.Single(c.Spells!.Memorized);
        Assert.True(c.Spells.Memorized[0].Pending);
        Assert.False(CampRules.TryMemorize(c, one, 0, out _));
        var mage = SpellOfLevel(1, 3);
        var m = Caster();
        Assert.False(CampRules.TryMemorize(m, mage, 0, out _));
        Assert.True(CampRules.TryMemorize(m, mage, 1, out _));
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D9): camp.pas:536-546 marked any item whose overlaid bytes matched; only the readable scroll is marked.
    [Fact]
    public void ScribingMarksOnlyAReadableScroll()
    {
        var one = SpellOfLevel(1, 0);
        var spells = new ScrollSpell[] { new(one, false), new(0, false), new(0, false) };
        var wand = new Item("", 20, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, spells);
        var scroll = new Item("", 39, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, [new ScrollSpell(one, false), new ScrollSpell(0, false), new ScrollSpell(0, false)]);
        var c = Caster(null, s => s[0][0] = 1).With(_w => { _w.Items = [wand, scroll]; });
        Assert.Equal(ScribeResult.Marked, CampRules.TryMarkScribe(c, one));
        Assert.False(c.Items[0].ScrollSpells![0].Pending);
        Assert.True(c.Items[1].ScrollSpells![0].Pending);
    }

    [Fact]
    public void ScribingIsRefusedWhenKnownPendingOrWithoutSlots()
    {
        var one = SpellOfLevel(1, 0);
        var scroll = new Item("", 39, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, [new ScrollSpell(one, false), new ScrollSpell(0, false), new ScrollSpell(0, false)]);
        var c = Caster(null, s => s[0][0] = 1).With(_w => { _w.Items = [scroll]; });
        var noSlots = Caster().With(_w => { _w.Items = [scroll]; });
        Assert.Equal(ScribeResult.CannotScribe, CampRules.TryMarkScribe(noSlots, one));
        Assert.Equal(ScribeResult.Marked, CampRules.TryMarkScribe(c, one));
        Assert.True(c.Items[0].ScrollSpells![0].Pending);
        Assert.Equal(ScribeResult.AlreadyScribing, CampRules.TryMarkScribe(c, one));
        var known = c.Spells!.Known.ToArray();
        known[one - 1] = 1;
        c = c.With(_w => { _w.Spells = c.Spells.With(_w => { _w.Known = known; }); });
        Assert.Equal(ScribeResult.AlreadyKnown, CampRules.TryMarkScribe(c, one));
        var empty = Caster(null, s => s[0][0] = 1);
        Assert.Equal(ScribeResult.NotOnAnItem, CampRules.TryMarkScribe(empty, one));
    }

    [Fact]
    public void EffectRowsListEachMemberWithLabelsAndHiddenEffects()
    {
        var a = Caster().With(_w => { _w.Effects = [new Effect(55, 5, 0, 0), new Effect(200, 5, 0, 0)]; });
        var b = Caster();
        var rows = CampRules.SpellEffectRows([a, b]);
        Assert.Equal((" ", true), rows[0]);
        Assert.Equal((" Poisoned", false), rows[2]);
        Assert.DoesNotContain(rows, r => r.Text.Contains("200"));
        Assert.Contains((" <No Spell Effects>", false), rows);
    }

    [Fact]
    public void EveryTenthSaveAsksTheRuleBook()
    {
        byte counter = 8;
        Assert.False(CampRules.CountSave(ref counter));
        Assert.True(CampRules.CountSave(ref counter));
        Assert.Equal(0, counter);
        Assert.Equal("bids you farewell", CampRules.DropFarewell(Caster()));
        Assert.Equal("is dumped in a ditch", CampRules.DropFarewell(Caster().With(_w => { _w.Enabled = false; })));
    }

    // ---- Fix ----

    private sealed class Host : ICampFixHost
    {
        public List<string> Log { get; } = [];

        public void ShowRestTime() { }

        public void SpellPrepared(RoundCreature creature, bool scribed, byte spell) { }

        public void PartyHealed(bool anyHealed) { }

        public void Interrupted() => Log.Add("interrupted");

        public void Announce(RoundCreature creature, string text) => Log.Add(text);

        public void Redraw() => Log.Add("redraw");

        public void RemoveCurse(RoundCreature creature) => Log.Add("uncurse");
    }

    private GameTime clock = null!;

    private (CampFix Fix, RoundCreature A, RoundCreature B, GameTime Time) FixSetup(int roll = 50)
    {
        var a = ResistanceEffectTests.Creature(0, 5);
        var b = ResistanceEffectTests.Creature(0, 6);
        var engine = ResistanceEffectTests.Engine(false, roll, a, b);
        var time = clock = new GameTime(engine, [a, b]);
        return (new CampFix(engine, time, [a, b], a), a, b, time);
    }

    [Fact]
    public void MissingHitPointsAreTheSumOfBothMembers()
    {
        var (fix, _, _, _) = FixSetup();
        Assert.Equal(20, fix.PartyHitPointsMissing()); // each 10 of 20
    }

    [Fact]
    public void MemorizedCuresRollIntoThePoolAndCountTheOthers()
    {
        var (fix, a, _, _) = FixSetup(roll: 3);
        a.Character = a.Character.With(_w => {
            _w.Spells = new SpellBlock([new MemorizedSpell(0, 3, false), new MemorizedSpell(1, 53, false), new MemorizedSpell(2, 67, false), new MemorizedSpell(3, 75, false), new MemorizedSpell(4, 43, false), new MemorizedSpell(5, 66, false), new MemorizedSpell(6, 37, false), new MemorizedSpell(7, 3, true), new MemorizedSpell(8, 58, false)], new byte[114], Slots());
         });
        fix.RollMemorizedCures();
        // Each die is clamped to 3: Cure Light 1d8 = 3 (CA-D1, user 2026-12-23, copying CoK; DKK's source rolled 2d8+1), Cure Serious 2d8+1 = 7, 4d8+5 = 17.
        Assert.Equal(3 + 7 + 17, fix.HealPool);
        Assert.Equal(1, fix.HealCount);
        Assert.Equal(1, fix.NeutralizePoisonCount);
        Assert.Equal(1, fix.RaiseDeadCount);
        Assert.Equal(1, fix.RemoveCurseCount);
        Assert.Equal(1, fix.StoneToFleshCount);
        Assert.Equal(1, fix.CureBlindnessCount);
    }

    [Fact]
    public void HealPartySpendsThePoolInPartyOrder()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        a.Character = a.Character.With(_w => {
            _w.Spells = new SpellBlock([new MemorizedSpell(0, 53, false)], new byte[114], Slots());
         });
        fix.RollMemorizedCures(); // pool 17
        fix.HealParty();
        Assert.Equal(20, a.Character.HitPoints.Current);
        Assert.Equal(17, b.Character.HitPoints.Current); // 7 of its 10 missing
        Assert.Equal(0, fix.HealPool);
    }

    // camp.pas:1150-1159: a memorized Heal cures feeblemindedness (effect 61) and blindness (33).
    [Fact]
    public void CureStatusEffectsHealsAFeeblemindedMember()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 53, false)], new byte[114], Slots()); });
        b.Character = b.Character.With(_w => { _w.Effects = [new Effect(61, 10, 0, 0), new Effect(33, 10, 0, 0)]; });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Empty(b.Character.Effects);
        Assert.Equal([CampFix.HealedMessage], host.Log);
    }

    [Fact]
    public void CureStatusEffectsCureTheCountedAilments()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 53, false), new MemorizedSpell(1, 66, false), new MemorizedSpell(2, 67, false)], new byte[114], Slots()); });
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Stoned; _w.Effects = [new Effect(55, 10, 0, 0)]; });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Equal(CreatureStatus.Okay, b.Character.Status);
        Assert.Equal(1, b.Character.HitPoints.Current);
        Assert.Empty(b.Character.Effects);
        Assert.Equal([CampFix.FleshMessage, CampFix.DetoxifiedMessage], host.Log);
        Assert.Equal(0, fix.StoneToFleshCount);
        Assert.Equal(0, fix.NeutralizePoisonCount);
    }

    [Fact]
    public void RaiseDeadRaisesAHumanAtOneHitPointAndCostsConstitution()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 75, false)], new byte[114], Slots()); });
        var con = b.Character.Abilities.ToArray();
        con[4] = new AbilityScore(15, 15);
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Enabled = false; _w.Abilities = con; _w.Identity = b.Character.Identity.With(_w => { _w.Race = Race.Human; }); });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Equal(CreatureStatus.Okay, b.Character.Status);
        Assert.True(b.Character.Enabled);
        Assert.Equal(1, b.Character.HitPoints.Current);
        Assert.Equal(14, b.Character.Abilities[4].Current);
        Assert.Equal([CampFix.RaisedMessage], host.Log);
    }

    [Fact]
    public void ElvesAreNotRaised()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 75, false)], new byte[114], Slots()); });
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Identity = b.Character.Identity.With(_w => { _w.Race = Race.QualinestiElf; }); });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Equal(CreatureStatus.Dead, b.Character.Status);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D6): camp.pas:1179-1180 never raise a half-elf, though 1242 counts one as needing it; the port raises it.
    [Fact]
    public void AHalfElfIsRaised()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 75, false)], new byte[114], Slots()); });
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.Identity = b.Character.Identity.With(_w => { _w.Race = Race.HalfElf; }); });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Equal(CreatureStatus.Okay, b.Character.Status);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D3): camp.pas:1214-1219 cure the current character and spend nothing; the port cures the blind member and spends a cure.
    [Fact]
    public void CureBlindnessClearsTheBlindMembersSightAndSpendsACure()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 37, false)], new byte[114], Slots()); });
        b.Character = b.Character.With(_w => { _w.Effects = [new Effect(33, 10, 0, 0)]; });
        fix.RollMemorizedCures();
        Assert.Equal(1, fix.CureBlindnessCount);
        fix.CureStatusEffects(host);
        Assert.Empty(b.Character.Effects);
        Assert.Equal(0, fix.CureBlindnessCount);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D2): camp.pas:1261 runs Fix only with hit points missing; a stoned member at full hit points is still a cure need.
    [Fact]
    public void FixRunsForACureNeedEvenAtFullHitPoints()
    {
        var (fix, a, b, _) = FixSetup();
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.HitPoints = a.Character.HitPoints.With(_w => { _w.Current = 20; }); });
        b.Character = b.Character.With(_w => { _w.HitPoints = b.Character.HitPoints.With(_w => { _w.Current = 20; }); _w.Status = CreatureStatus.Stoned; });
        Assert.False(Run(fix, false, host));
        Assert.Contains("redraw", host.Log);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D5): camp.pas:1193 counts classes 0 to 6, so a Knight (7) lost the whole Constitution bonus.
    [Fact]
    public void RaiseDeadSharesAKnightsConstitutionBonusByLevel()
    {
        var (fix, a, b, _) = FixSetup(roll: 3);
        var host = new Host();
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 75, false)], new byte[114], Slots()); });
        var con = b.Character.Abilities.ToArray();
        con[4] = new AbilityScore(18, 18);
        var levels = new sbyte[8];
        levels[7] = 5;
        b.Character = b.Character.With(_w =>
        {
            _w.Status = CreatureStatus.Dead; _w.Enabled = false; _w.Abilities = con;
            _w.Identity = b.Character.Identity.With(_w => { _w.Race = Race.Human; });
            _w.Progression = b.Character.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.HitPoints = b.Character.HitPoints.With(_w => { _w.BaseMaximum = 20; _w.Maximum = 30; });
        });
        fix.RollMemorizedCures();
        fix.CureStatusEffects(host);
        Assert.Equal(29, b.Character.HitPoints.Maximum); // a bonus of 10 shared by Knight level 5 times 2, not all 10 lost
    }

    [Fact]
    public void CountNeedsAndCureTime()
    {
        var (fix, a, b, time) = FixSetup();
        a.Character = a.Character.With(_w => { _w.Effects = [new Effect(61, 5, 0, 0)]; });
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Stoned; _w.Effects = [new Effect(55, 5, 0, 0), new Effect(33, 5, 0, 0)]; });
        fix.CountCureNeeds();
        Assert.Equal(1, fix.FeeblemindedCount);
        Assert.Equal(1, fix.PetrifiedCount);
        Assert.Equal(1, fix.PoisonedCount);
        Assert.Equal(1, fix.BlindCount);
        a.Character = a.Character.With(_w => {
            _w.Spells = new SpellBlock([], new byte[114], Slots(s => { s[0][5] = 1; s[3][5] = 1; s[0][3] = 1; }));
         });
        fix.ComputeCureTime();
        // heal 1 (90) + stone to flesh 1 (90) + poison 1 (60) = 240 minutes: 4 hours.
        Assert.Equal<ushort>(4, time.RestTime[3]);
        Assert.Equal<ushort>(0, time.RestTime[2]);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D8): camp.pas:1038-1066 let a member who cannot cast repeat the previous caster's minutes and score (a score of
    // 2 x 61, so 435 minutes would be cut by 122 div 61 = 2); the port counts only the caster: 61 is not under 61, so the rest is not cut.
    [Fact]
    public void AMemberWhoCannotCastAddsNothingToTheFixTime()
    {
        var (fix, a, b, time) = FixSetup();
        a.Character = a.Character.With(_w => {
            _w.Spells = new SpellBlock([], new byte[114], Slots(slots => slots[0][4] = 1));
            _w.HitPoints = a.Character.HitPoints.With(_w => { _w.Current = 0; _w.Maximum = 61; });
        });
        b.Character = b.Character.With(_w => { _w.Status = CreatureStatus.Dead; _w.HitPoints = b.Character.HitPoints.With(_w => { _w.Current = 20; _w.Maximum = 20; }); });
        fix.ComputeFixTime();
        Assert.Equal<ushort>(7, time.RestTime[3]); // 435 minutes: the caster's alone, not cut
    }

    [Fact]
    public void FixDoesNothingWithAntiMagicOrNothingMissing()
    {
        var (fix, a, b, _) = FixSetup();
        var host = new Host();
        Assert.False(Run(fix, true, host));
        a.Character = a.Character.With(_w => { _w.HitPoints = a.Character.HitPoints.With(_w => { _w.Current = 20; }); });
        b.Character = b.Character.With(_w => { _w.HitPoints = b.Character.HitPoints.With(_w => { _w.Current = 20; }); });
        Assert.False(Run(fix, false, host));
        Assert.Empty(host.Log);
    }

    [Fact]
    public void FixHealsThePartyWithItsMemorizedCuresAndRestoresTheRestTime()
    {
        var (fix, a, b, time) = FixSetup(roll: 8);
        var host = new Host();
        time.RestTime[1] = 7;
        a.Character = a.Character.With(_w => { _w.Spells = new SpellBlock([new MemorizedSpell(0, 53, false)], new byte[114], Slots()); });
        Assert.False(Run(fix, false, host));
        Assert.Equal(20, a.Character.HitPoints.Current);
        Assert.Equal(20, b.Character.HitPoints.Current);
        Assert.Equal<ushort>(7, time.RestTime[1]);
        Assert.Contains("redraw", host.Log);
        Assert.False(time.CampRestActive);
    }

    // The whole Fix as CampMenu runs it: a rest, the healing stage, a rest, the cure stage.
    private bool Run(CampFix fix, bool antiMagic, ICampFixHost host)
    {
        if (!fix.Begin(antiMagic))
        {
            return false;
        }

        if (Rest(host))
        {
            return true;
        }

        fix.FinishHealingRest(host);
        if (Rest(host))
        {
            return true;
        }

        fix.FinishCureRest(host);
        return false;
    }

    private bool Rest(ICampRestHost host)
    {
        clock.CampRestActive = true;
        clock.BeginRest();
        var interrupted = false;
        while (!interrupted && clock.RestRemaining)
        {
            interrupted = clock.RestStep(false, host);
        }

        clock.CampRestActive = false;
        return interrupted;
    }
}
