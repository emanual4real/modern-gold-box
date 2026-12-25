using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// The messages effect handlers print outside combat when effects time out
/// during GameTime.AdvanceTime (gametime.pas:195-210), the step exploration
/// moves, Look and the ECL CLOCK opcode use.
/// </summary>
public sealed class TimedEffectMessageTests
{
    private const string Damage = "takes 1 point of damage from Magic";

    [Fact]
    public void SlowPoisonEndingOnAPoisonedMemberSaysCollapsesFromPoison()
    {
        // EH-11 (user, 2026-12-25), DKK effhndlr.pas:864-872: KillCreature(...,
        // Unconscious, 'collapses from poison'), still poisoned.
        // fxengine.pas:247 prints it before the status changes, so the
        // name is drawn as in play. fxengine.pas:256-257 then runs
        // CreatureDowned, which outside combat plays soundIds[1] (5) and
        // pauses (cbtmap.pas:529-531, gdconsts.pas:465-466).
        var character = CreateCharacter(1);
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(
            [
                new CreatureMessage(character.Identity.Id, "collapses from poison", true),
                CreatureMessage.SoundCommand(character.Identity.Id, 5),
            ],
            advance.Messages);
        Assert.Equal(CreatureStatus.Unconscious, character.Status);
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void SlowPoisonEndingWithoutPoisonSaysNothing()
    {
        // effhndlr.pas:928: no Poisoned effect, no KillCreature.
        var character = CreateCharacter(1);
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Empty(advance.Messages);
    }

    [Fact]
    public void KillCreaturePrintsEvenForAnAlreadyDeadMember()
    {
        // fxengine.pas:247 prints before the status guard of lines 248-249.
        var character = CreateCharacter(1);
        character.Status = CreatureStatus.Dead;
        character.InPlay = false;
        character.CurrentHitPoints = 0;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(
            [new CreatureMessage(character.Identity.Id, "collapses from poison", false)],
            advance.Messages);
    }

    [Fact]
    public void PoisonDamageTickSaysTakesOnePointFromMagic()
    {
        // effhndlr.pas:879-888 with element mask 0; fxengine.pas:994-1003.
        var character = CreateCharacter(1);
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(
            [new CreatureMessage(character.Identity.Id, Damage, true)],
            advance.Messages);
        Assert.Equal(4, character.CurrentHitPoints);
    }

    [Fact]
    public void PoisonDamageTickAtOneHitPointSaysNothing()
    {
        // effhndlr.pas:881: no damage at 1 hit point or less.
        var character = CreateCharacter(1);
        character.CurrentHitPoints = 1;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Empty(advance.Messages);
    }

    [Theory]
    [InlineData(CreatureStatus.Unconscious, "Goes Down")]
    [InlineData(CreatureStatus.Dying, "Goes Down, and is Dying")]
    [InlineData(CreatureStatus.Dead, "is killed")]
    public void DamageTakingAMemberOutOfPlayAddsTheGoingDownLine(
        CreatureStatus status,
        string downLine)
    {
        // fxengine.pas:1013-1019: a creature in play whose status is not
        // okay or animated leaves play on damage (charhlp InflictDamage).
        var character = CreateCharacter(1);
        character.Status = status;
        character.InPlay = true;
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(
            [
                new CreatureMessage(character.Identity.Id, Damage, true),
                new CreatureMessage(character.Identity.Id, downLine, false),
            ],
            advance.Messages);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void DiseaseStrengthSaysIsWeakenedAboveThree(
        byte strength,
        bool weakened)
    {
        // effhndlr.pas:1249-1252.
        var character = CreateCharacter(1);
        character.Abilities[Ability.Strength] = new(strength, strength);
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.Hour);

        if (weakened)
        {
            Assert.Equal(
                [new CreatureMessage(character.Identity.Id, "is weakened", true)],
                advance.Messages);
        }
        else
        {
            Assert.Empty(advance.Messages);
        }
    }

    [Fact]
    public void DiseasedRunsTheStrengthThenTheHitPointHandler()
    {
        // effhndlr.pas:1064-1068: effect 43, then effect 44.
        var character = CreateCharacter(1);
        character.Abilities[Ability.Strength] = new(10, 10);
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.Diseased, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(
            [
                new CreatureMessage(character.Identity.Id, "is weakened", true),
                new CreatureMessage(character.Identity.Id, Damage, true),
            ],
            advance.Messages);
    }

    [Theory]
    [InlineData(5, "is partially healed")]
    [InlineData(9, "is fully healed")]
    public void RegenerationAnnouncesTheHeal(byte hitPoints, string text)
    {
        // effhndlr.pas:1395-1400; charhlp.pas:1341-1352.
        var character = CreateCharacter(1);
        character.Abilities[Ability.Constitution] = new(20, 20);
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = hitPoints;
        character.AddEffect(new(KnownEffectIds.Regeneration, 60, 255, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.Hour);

        Assert.Equal(
            [new CreatureMessage(character.Identity.Id, text, true)],
            advance.Messages);
    }

    [Fact]
    public void RegenerationAtFullHitPointsSaysNothing()
    {
        // fxengine.pas:1058 RestoreHitPoints with the flag set leaves a
        // creature at its maximum alone, so nothing is announced.
        var character = CreateCharacter(1);
        character.Abilities[Ability.Constitution] = new(20, 20);
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.Regeneration, 60, 255, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.Hour);

        Assert.Empty(advance.Messages);
    }

    [Fact]
    public void MessagesFollowPartyOrderAndARenewedTickWaitsForTheNextCall()
    {
        // gametime.pas:116-158 visits the members in party order. When the
        // poison tick is a member's only effect, gametime.pas:136 reads nxt
        // (nil) before RemoveEffect appends the renewed tick, so e ends nil,
        // the scan of lines 151-154 never sees the new node and effFlags
        // stays 0: the member is not aged again in this call.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        foreach (var member in new[] { first, second })
        {
            member.CurrentHitPoints = 9;
            member.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        }
        var session = new CampSession(new Party([first, second]));

        var advance = session.AdvanceTime(2, GameClockUnit.TenMinutes);

        Assert.Equal(
            [
                new CreatureMessage(first.Identity.Id, Damage, true),
                new CreatureMessage(second.Identity.Id, Damage, true),
            ],
            advance.Messages);
        Assert.Equal(
            [new CreatureMessage(first.Identity.Id, Damage, true),
             new CreatureMessage(second.Identity.Id, Damage, true)],
            session.AdvanceTime(1, GameClockUnit.TenMinutes).Messages);
    }

    [Fact]
    public void ExplodeOnRemovalSaysExplodesAndKillsTheMember()
    {
        // effhndlr.pas:1365 KillCreature(..., GONE, 'explodes!');
        // fxengine.pas:247-254: the message, then status, out of play,
        // zero hit points. The neighbour damage reads the freed combat arena
        // (SOURCE DEFECT), so nothing else is reported.
        var character = CreateCharacter(1);
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(3, GameClockUnit.Minute);

        // fxengine.pas:256-257: Gone and out of play, so CreatureDowned's
        // sound follows (cbtmap.pas:529-531).
        Assert.Equal(
            [
                new CreatureMessage(character.Identity.Id, "explodes!", true),
                CreatureMessage.SoundCommand(character.Identity.Id, 5),
            ],
            advance.Messages);
        Assert.Equal(CreatureStatus.Gone, character.Status);
        Assert.Equal(0, character.CurrentHitPoints);
        Assert.False(character.InPlay);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    [Fact]
    public void ExplodeOnRemovalForADeadMemberOnlyPrints()
    {
        // fxengine.pas:248-249 leaves a dead creature as it is.
        var character = CreateCharacter(1);
        character.Status = CreatureStatus.Dead;
        character.InPlay = false;
        character.CurrentHitPoints = 0;
        character.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(3, GameClockUnit.Minute);

        Assert.Equal(
            [new CreatureMessage(character.Identity.Id, "explodes!", false)],
            advance.Messages);
        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.False(Assert.Single(advance.ExpiredEffects).HandlerIncomplete);
    }

    [Fact]
    public void CloudAndPoolEndingsOutsideCombatSayNothing()
    {
        // combat.pas:71-80 empties both lists when a battle ends, so
        // effhndlr.pas:1157 and 1784 exit before 'The air clears a
        // little...' and 'The acid drains away..'.
        var character = CreateCharacter(1);
        character.AddEffect(new(KnownEffectIds.ClearStinkingCloud, 10, 0x10, 1));
        character.AddEffect(new(KnownEffectIds.RemoveAcidPool, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1, GameClockUnit.TenMinutes);

        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.Empty(advance.Messages);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(new(id), $"Member {id}", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
