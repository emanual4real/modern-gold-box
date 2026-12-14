using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatActionMessageBuilderTests
{
    private static readonly CharacterId Drinker = new(1);

    [Fact]
    public void PotionPrintsUsesAnItemThenTheAnimatedHealMessage()
    {
        // viewchar.pas:783-787: "uses an item" with "Item:" and the name
        // on row 23, then PauseOnly (gameDelay * 100 ms, textrend.pas:516);
        // SpellPotionOfHealing then calls PrintNameStringAnim
        // (magic.pas:1980-1981), which flashes four 70 ms frames
        // gameDelay + 1 times (charhlp.pas:1270-1287).
        var potion = Potion();
        // PrintItemString (charhlp.pas:457-516) builds the identified name.
        var itemLine = ItemDisplayNameService.Format(potion);
        Assert.NotEmpty(itemLine.Trim());
        var action = ItemAction(
            potion,
            new SpellPresentationEvent(
                SpellPresentationEventKind.TargetMessage,
                Drinker,
                new(62),
                Drinker,
                Text: "Tanis is Healed",
                EffectAnimation: true));

        var steps = CombatActionMessageBuilder.Build(
            action,
            _ => "Tanis",
            gameDelay: 3);

        Assert.Collection(
            steps,
            step =>
            {
                Assert.Equal(Drinker, step.Creature);
                Assert.Equal("uses an item", step.Message);
                Assert.Equal(0.3, step.Seconds, 6);
                Assert.Equal(itemLine, step.ItemLine);
                Assert.False(step.EffectAnimation);
            },
            step =>
            {
                Assert.Equal(Drinker, step.Creature);
                Assert.Equal(
                    ["Tanis", "is Healed"],
                    step.Lines!.Select(line => line.Text));
                Assert.Equal(4 * 4 * 0.07, step.Seconds, 6);
                Assert.Equal(itemLine, step.ItemLine);
                Assert.True(step.EffectAnimation);
            });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void PausesFollowTheGameDelay(byte gameDelay)
    {
        // textrend.pas:516 Delay(gameDelay * 100); charhlp.pas:1275-1287
        // repeats the 4 x 70 ms flash gameDelay + 1 times.
        Assert.Equal(
            gameDelay * 0.1,
            CombatActionMessageBuilder.PauseSeconds(gameDelay),
            6);
        Assert.Equal(
            (gameDelay + 1) * 0.28,
            CombatActionMessageBuilder.EffectSeconds(gameDelay),
            6);
    }

    [Fact]
    public void CureMessagePausesWithoutTheFlash()
    {
        // "is Cured" (fxengine.pas:712) is a plain PrintCreatureMessage
        // with a pause, carried in the spell's ordered events.
        var cast = new CombatSpellCastOutcome(
            new(57),
            Drinker,
            Drinker,
            false,
            true);
        var action = new CombatEncounterAction(
            1,
            Drinker,
            new(CombatAiIntent.CastSpell, Drinker, new(57)),
            Spell: new(
                cast,
                null,
                0,
                1,
                null)
            {
                Events =
                [
                    new CombatCreatureMessageEvent(
                        Drinker,
                        "is Cured",
                        Pause: true),
                ],
            });

        var step = Assert.Single(
            CombatActionMessageBuilder.Build(
                action,
                _ => "Tanis",
                gameDelay: 2));

        Assert.Equal(
            ["Tanis", "is Cured"],
            step.Lines!.Select(line => line.Text));
        Assert.Equal(0.2, step.Seconds, 6);
        Assert.False(step.EffectAnimation);
        Assert.Null(step.ItemLine);
    }

    [Fact]
    public void ScrollsAndOtherActionsPrintNoItemLine()
    {
        // viewchar.pas:768-775 sets usingItemFlag only for a non-scroll
        // item, so a scroll prints no "uses an item".
        var scroll = new Item(
            new(5),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(15), false),
                new(new(0), false),
                new(new(0), false)));
        Assert.Empty(CombatActionMessageBuilder.Build(
            ItemAction(scroll),
            _ => "Tanis",
            1));
        Assert.Empty(CombatActionMessageBuilder.Build(
            new CombatEncounterAction(
                1,
                Drinker,
                new(CombatAiIntent.MeleeAttack, new CharacterId(2))),
            _ => "Tanis",
            1));
    }

    [Fact]
    public void DelayedCastPrintsBeginsCasting()
    {
        // cbtacts.pas:1288-1291 CastSpellCombat: 'Begins Casting', then
        // a pause.
        var action = new CombatEncounterAction(
            1,
            Drinker,
            new(CombatAiIntent.CastSpell, new(2), new(3)),
            CastDelayed: true);

        var step = Assert.Single(CombatActionMessageBuilder.Build(
            action,
            _ => "Tanis",
            gameDelay: 2));

        Assert.Equal(Drinker, step.Creature);
        Assert.Equal("Begins Casting", step.Message);
        Assert.Equal(0.2, step.Seconds, 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DamagingACasterPrintsLostASpell(bool interrupted)
    {
        // cbtacts.pas:337-344: a damaged creature with a spell being cast
        // gets PauseOnly after the attack text, then
        // PrintCreatureMessage(defender, 'lost a spell', 12, True), which
        // clears rows 12-21, pauses and clears (charhlp.pas:973-994).
        var attacker = new CharacterId(1002);
        var caster = new CharacterId(2);
        List<CombatEvent> events =
        [
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatAttackEvent(
                attacker,
                caster,
                CombatAttackManner.Normal,
                Hit: true,
                ShownDamage: 4),
        ];
        if (interrupted)
        {
            events.Add(new CombatSpellLostEvent(caster));
        }
        var action = new CombatEncounterAction(
            1,
            attacker,
            new(CombatAiIntent.MeleeAttack, caster),
            Attack: new CombatAttackResult(
                true,
                20,
                4,
                4,
                CreatureStatus.Okay,
                0,
                SpellInterrupted: interrupted ? new SpellId(3) : null)
            {
                Events = events,
            });

        var steps = CombatActionMessageBuilder.Build(
            action,
            id => id == caster ? "Goldmoon" : "Draconian",
            gameDelay: 1,
            isEnemy: id => id == attacker);

        Assert.Equal(interrupted ? 2 : 1, steps.Count);
        Assert.Equal(0.1, steps[0].Seconds, 6);
        if (interrupted)
        {
            var lost = steps[1];
            Assert.Equal(caster, lost.Creature);
            Assert.Equal(0.1, lost.Seconds, 6);
            Assert.Null(lost.SoundCommand);
            Assert.Equal(
                [
                    new CombatPanelLine(23, 10, CombatMessagePanel.Yellow, "Draconian"),
                    new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Attacks"),
                    new CombatPanelLine(23, 12, CombatMessagePanel.LightCyan, "Goldmoon"),
                    new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "lost a spell"),
                ],
                lost.Lines);
        }
    }

    [Fact]
    public void IconSlotsMapToTheirComsprPictures()
    {
        // gameinit.pas:213-215: COMSPR 0..11 fill slots 13..24, and
        // COMSPR 25 fills slot 25.
        for (byte slot = 13; slot <= 24; slot++)
        {
            Assert.Equal(
                slot - 13,
                CombatIconSlot.ComsprPicture(slot));
        }
        Assert.Equal(25, CombatIconSlot.ComsprPicture(25));
        Assert.Equal(9, CombatIconSlot.ComsprPicture(
            CombatIconSlot.EffectFlash));
        // cbtmap.pas:145 DOWNED_ANIMATION = 24 (COMSPR 11); slot 25 is the
        // cursor (cbtmap.pas:204).
        Assert.Equal(11, CombatIconSlot.ComsprPicture(
            CombatIconSlot.Downed));
        Assert.Equal(25, CombatIconSlot.ComsprPicture(
            CombatIconSlot.Cursor));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CombatIconSlot.ComsprPicture(12));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CombatIconSlot.ComsprPicture(26));
    }

    private static Item Potion() =>
        new(
            new(4),
            "Potion",
            new(47),
            new StandardItemData(1, new(62), 0),
            firstNameId: 95,
            secondNameId: 90,
            thirdNameId: 53)
        {
            Equipped = true,
        };

    private static CombatEncounterAction ItemAction(
        Item item,
        params SpellPresentationEvent[] events) =>
        new(
            1,
            Drinker,
            new(CombatAiIntent.UseItem, Drinker, new(62), item),
            Spell: new(
                new(new(62), Drinker, Drinker, false, true),
                null,
                10,
                10,
                null,
                PresentationEvents: events)
            {
                Events =
                [
                    .. events.Select(presentation =>
                        new CombatSpellPresentationEvent(presentation)),
                ],
            });
}
