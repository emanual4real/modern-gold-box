using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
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
                new(SpellKind.Spell62),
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
                Assert.Equal(
                    ["Tanis", "uses an item"],
                    step.Lines!.Select(line => line.Text));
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
                Assert.Equal(4 * 4 * 0.056, step.Seconds, 6);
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
            (gameDelay + 1) * 0.224,
            CombatActionMessageBuilder.EffectSeconds(gameDelay),
            6);
    }

    [Fact]
    public void CureMessagePausesWithoutTheFlash()
    {
        // "is Cured" (fxengine.pas:712) is a plain PrintCreatureMessage
        // with a pause, carried in the spell's ordered events.
        var cast = new CombatSpellCastOutcome(
            new(SpellKind.Spell57),
            Drinker,
            Drinker,
            false,
            true);
        var action = new CombatEncounterAction(
            1,
            Drinker,
            new(CombatAiIntent.CastSpell, Drinker, new(SpellKind.Spell57)),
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
    public void ItemLineEndsWhenCastSpellClearsRowTwentyThree()
    {
        // magic.pas:984: CastSpell's ClearBox(0, 23, 39, 23) ends the
        // "Item:" line, so a trailing step after the spell has none.
        var potion = Potion();
        var action = ItemAction(potion) with
        {
            TrailingEvents =
            [
                new CombatCreatureMessageEvent(
                    Drinker,
                    "flees in panic",
                    Pause: true),
            ],
        };

        var steps = CombatActionMessageBuilder.Build(
            action,
            _ => "Tanis",
            gameDelay: 1);

        Assert.Equal(2, steps.Count);
        Assert.Equal(ItemDisplayNameService.Format(potion), steps[0].ItemLine);
        Assert.Null(steps[1].ItemLine);
    }

    [Fact]
    public void ActionsWithoutEventsPrintNothing()
    {
        // Whether a used item prints "uses an item" is decided in Core
        // (CombatEncounterCoordinatorTests
        // .PlayerItemUsePrintsUsesAnItemOnlyForANonScroll).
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
        // cbtacts.pas:1291 PrintCreatureMessage(caster, 'Begins Casting',
        // 10, True): rows 10-11, PauseOnly, then ClearMessageWindow
        // (charhlp.pas:973-994).
        var action = new CombatEncounterAction(
            1,
            Drinker,
            new(CombatAiIntent.CastSpell, new(2), new(SpellKind.CureLightWounds)),
            CastDelayed: true)
        {
            TrailingEvents =
            [
                new CombatCreatureMessageEvent(
                    Drinker,
                    "Begins Casting",
                    Pause: true),
            ],
        };

        var step = Assert.Single(CombatActionMessageBuilder.Build(
            action,
            _ => "Tanis",
            gameDelay: 2));

        Assert.Equal(Drinker, step.Creature);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Tanis"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Begins Casting"),
            ],
            step.Lines);
        Assert.Equal(0.2, step.Seconds, 6);
    }

    [Fact]
    public void YellTauntsFlashEachTauntedCreature()
    {
        // fxengine.pas:240 AddEffectWithMessage: PrintNameStringAnim with
        // the effect flash for (gameDelay + 1) x 4 x 70 ms
        // (charhlp.pas:1270-1287), then ClearMessageWindow (1051-1053).
        var yeller = new CharacterId(1);
        var draconian = new CharacterId(1002);
        var hobgoblin = new CharacterId(1003);
        var action = new CombatEncounterAction(
            1,
            yeller,
            new(CombatAiIntent.Yell),
            Taunted: [draconian, hobgoblin])
        {
            TrailingEvents =
            [
                new CombatEffectMessageEvent(draconian, "wants to kill Tas"),
                new CombatEffectMessageEvent(hobgoblin, "wants to kill Tas"),
            ],
        };

        var steps = CombatActionMessageBuilder.Build(
            action,
            id => id == draconian ? "Draconian" : "Hobgoblin",
            gameDelay: 2,
            isEnemy: _ => true);

        Assert.Collection(
            steps,
            step =>
            {
                Assert.Equal(draconian, step.Creature);
                Assert.True(step.EffectAnimation);
                Assert.Equal(3 * 4 * 0.056, step.Seconds, 6);
                // The 17-character message wraps in the 16-column window
                // (columns 23-38).
                Assert.Equal(
                    [
                        new CombatPanelLine(23, 10, CombatMessagePanel.Yellow, "Draconian"),
                        new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "wants to kill"),
                        new CombatPanelLine(23, 12, CombatMessagePanel.LightGreen, "Tas"),
                    ],
                    step.Lines);
            },
            step =>
            {
                Assert.Equal(hobgoblin, step.Creature);
                Assert.True(step.EffectAnimation);
                Assert.Equal(
                    "Hobgoblin",
                    step.Lines![0].Text);
            });
    }

    [Theory]
    [InlineData("Escape is blocked")]
    [InlineData("Nothing Happens...")]
    public void FailedEscapeAndTurnPrintOnTheBottomLine(string text)
    {
        // cbtacts.pas:552 and 729-730 PrintBottomLine: row 24 for
        // PauseOnly (charhlp.pas:965-971).
        var action = new CombatEncounterAction(
            1,
            Drinker,
            new(CombatAiIntent.Flee))
        {
            TrailingEvents = [new CombatBottomLineEvent(text)],
        };

        var step = Assert.Single(CombatActionMessageBuilder.Build(
            action,
            _ => "Tanis",
            gameDelay: 4));

        Assert.Equal(text, step.BottomLine);
        Assert.Equal(0.4, step.Seconds, 6);
        Assert.Empty(step.Lines!);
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
                SpellInterrupted: interrupted ? new SpellId(SpellKind.CureLightWounds) : null)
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
            new StandardItemData(1, 62, 0),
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
            new(CombatAiIntent.UseItem, Drinker, new(SpellKind.Spell62), item),
            Spell: new(
                new(new(SpellKind.Spell62), Drinker, Drinker, false, true),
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
            })
        {
            // Set by CombatEncounterCoordinator for a non-scroll item.
            ItemUse = new(Drinker, item),
        };
}
