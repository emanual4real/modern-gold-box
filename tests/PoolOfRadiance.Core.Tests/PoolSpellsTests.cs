using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL15.PAS:106-500, OVL20.PAS:447-574 and OVL22.PAS:2030-2058.
public sealed class PoolSpellsTests
{
    private const byte Bless = 1;
    private const byte CureLightWounds = 3;
    private const byte Sleep = 21;

    private static PoolCharacter Cleric(byte slots)
    {
        var member = new PoolCharacter();
        member.SpellSlots[0][0] = slots;
        return member;
    }

    private static Item Scroll(params ScrollSpell[] spells) => new(
        "", 0x3D, [0, (byte)(0xD1 + spells.Count(entry => entry.Spell != 0)), 0], Plus: 0, SaveBonus: 0, Equipped: false,
        UnidentifiedMask: 0, Cursed: false, Weight: 1, Quantity: 1, Value: 0, Charges: 0, Effect: 0, Special: 0, spells);

    [Fact]
    public void SpellsAreMemorizedUpToTheSlotsOfTheirClassAndLevel()
    {
        var member = Cleric(2);

        Assert.True(PoolSpells.TryMemorize(member, CureLightWounds));
        Assert.True(PoolSpells.TryMemorize(member, Bless));
        Assert.False(PoolSpells.TryMemorize(member, Bless));
        Assert.False(PoolSpells.TryMemorize(member, Sleep));
        Assert.Equal(0, PoolSpells.SlotsLeft(member, 0, 1));
        // The slots are sorted by spell, the empty ones first.
        Assert.Equal(
            [new StoredSpell(Bless, true), new StoredSpell(CureLightWounds, true)],
            member.MemorizedSpells[^2..]);
    }

    [Fact]
    public void ARestFinishesTheSpellsAfterTheStudyTime()
    {
        var member = Cleric(2);
        PoolSpells.TryMemorize(member, Bless);
        PoolSpells.TryMemorize(member, CureLightWounds);
        // Four hours, then 15 minutes a level for each spell.
        Assert.Equal(270, SpellStorageRules.PreparationMinutes(member, spell => PoolSpells.Level(spell)));
        Assert.Equal(4, member.RestHours);
        var time = new RestTime();
        time.SetHoursAndMinutes(270);
        var resting = new PoolRestingParty([member], time, () => new GameClock());
        var progress = new RestProgress();
        progress.Begin();

        while (!time.IsZero)
        {
            progress.Step(resting, interactive: true);
        }

        Assert.DoesNotContain(member.MemorizedSpells, held => held.Pending);
        Assert.Equal(2, resting.Notices.Count(notice => notice is RestNotice.SpellPrepared { Scribed: false }));
    }

    // DECIDED (user, 2026-12-30): a member who is down memorizes nothing, as in DKK (gametime.pas:344).
    [Fact]
    public void ADownedMemberMemorizesNothingWhileTheOthersRest()
    {
        var member = Cleric(1);
        PoolSpells.TryMemorize(member, Bless);
        member.Status = CreatureStatus.Unconscious;
        var time = new RestTime();
        time.SetHoursAndMinutes(480);
        var resting = new PoolRestingParty([member], time, () => new GameClock());
        var progress = new RestProgress();
        progress.Begin();

        while (!time.IsZero)
        {
            progress.Step(resting, interactive: false);
        }

        Assert.Contains(member.MemorizedSpells, held => held.Spell == Bless && held.Pending);
    }

    [Fact]
    public void ScribingLearnsTheSpellAndTakesItOffTheScroll()
    {
        var member = new PoolCharacter();
        member.SpellSlots[1][0] = 1;
        var scroll = Scroll(new ScrollSpell(Sleep, false), new ScrollSpell(0, false), new ScrollSpell(0, false));
        member.Items.Add(scroll);

        Assert.Equal(ScribeResult.Marked, PoolSpells.TryScribe(member, Sleep));
        Assert.Equal(ScribeResult.AlreadyScribing, PoolSpells.TryScribe(member, Sleep));
        var minutes = SpellStorageRules.PreparationMinutes(member, spell => PoolSpells.Level(spell));
        var time = new RestTime();
        time.SetHoursAndMinutes(minutes);
        var resting = new PoolRestingParty([member], time, () => new GameClock());
        var progress = new RestProgress();
        progress.Begin();
        while (!time.IsZero)
        {
            progress.Step(resting, interactive: true);
        }

        Assert.True(member.KnownSpells[Sleep]);
        // Its last spell: the scroll is gone.
        Assert.Empty(member.Items);
        Assert.Equal(ScribeResult.AlreadyKnown, PoolSpells.TryScribe(member, Sleep));
    }

    // DECIDED (user, 2026-12-29, D1): OVL15.PAS:172 drops the waiting spells too; they are kept for the next rest.
    [Fact]
    public void LeavingCampKeepsTheSpellsWaitingToBeMemorized()
    {
        var member = Cleric(1);
        PoolSpells.TryMemorize(member, Bless);
        member.RestHours = 4;

        PoolSpells.CancelStudy([member]);

        Assert.Contains(member.MemorizedSpells, held => held.Spell == Bless && held.Pending);
        Assert.Equal(0, member.RestHours);
    }
}
