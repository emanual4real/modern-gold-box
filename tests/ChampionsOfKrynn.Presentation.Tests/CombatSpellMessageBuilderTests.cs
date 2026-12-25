using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// Side-panel layout of a spell's ordered events: fxengine.pas:974-1033
/// InflictNonWeaponDamage through charhlp.pas:1245-1288
/// PrintNameStringAnim and 973-994 PrintCreatureMessage.
/// </summary>
public sealed class CombatSpellMessageBuilderTests
{
    private static readonly CharacterId Draconian = new(1002);
    private static readonly CharacterId Goldmoon = new(2);
    private const byte GameDelay = 3;

    [Fact]
    public void DamageFlashesThenGoesDownBelowItAndTheSkullFollows()
    {
        // fxengine.pas:1003 PrintNameStringAnim(cr, 0, s): damageSnd
        // (gdconsts.pas:463, command 3), the name from row 10 in its side
        // colour, the text wrapped over rows 11-13, one pass of four
        // 70 ms damage frames, then PauseOnly (charhlp.pas:1257-1287).
        // Lines 1013-1019: "Goes Down, and is Dying" at curRow + 1 = 14,
        // the name LightRed (out of play); lines 1025-1026 CreatureDowned
        // shows it with soundIds[1] (command 5).
        var steps = Build(
            new CombatNonWeaponDamageEvent(Draconian, 12, 0x01),
            new CombatNonWeaponGoesDownEvent(Draconian, CreatureStatus.Dying),
            new CombatCreatureDownedEvent(Draconian),
            new CombatMessageWindowClearedEvent());

        Assert.Equal(2, steps.Count);
        var damage = steps[0];
        Assert.Equal(Draconian, damage.Creature);
        Assert.True(damage.DamageAnimation);
        Assert.False(damage.EffectAnimation);
        Assert.Equal(KrynnSoundCommands.Damage, damage.SoundCommand);
        Assert.Equal(4 * 0.056 + 0.3, damage.Seconds, 6);
        CombatPanelLine[] damageLines =
        [
            new(23, 10, CombatMessagePanel.Yellow, "Draconian"),
            new(23, 11, CombatMessagePanel.LightGreen, "takes 12 points"),
            new(23, 12, CombatMessagePanel.LightGreen, "of damage from"),
            new(23, 13, CombatMessagePanel.LightGreen, "Fire"),
        ];
        Assert.Equal(damageLines, damage.Lines);

        var downed = steps[1];
        Assert.Equal(Draconian, downed.DownedCreature);
        Assert.Equal(KrynnSoundCommands.CreatureDowned, downed.SoundCommand);
        Assert.Equal(
            CombatDownedAnimation.Seconds(GameDelay),
            downed.Seconds,
            6);
        Assert.Equal(
            [
                .. damageLines,
                new(23, 14, CombatMessagePanel.LightRed, "Draconian"),
                new(23, 15, CombatMessagePanel.LightGreen, "Goes Down, and"),
                new(23, 16, CombatMessagePanel.LightGreen, "is Dying"),
            ],
            downed.Lines);
    }

    [Fact]
    public void LostSpellMovesTheGoesDownRowAndAPauseShowsIt()
    {
        // Line 1008: 'lost a spell' at row 12 (name LightRed: the caster
        // is already out of play) with its pause and clear, leaving
        // curRow at 13; line 1019 prints "Goes Down" at row 14 of the
        // cleared window; line 1028's PauseOnly shows it.
        var steps = Build(
            new CombatNonWeaponDamageEvent(Goldmoon, 1, 0),
            new CombatSpellLostEvent(Goldmoon),
            new CombatNonWeaponGoesDownEvent(Goldmoon, CreatureStatus.Unconscious),
            new CombatPauseEvent(),
            new CombatMessageWindowClearedEvent());

        Assert.Equal(3, steps.Count);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "takes 1 point of"),
                new CombatPanelLine(23, 12, CombatMessagePanel.LightGreen, "damage from"),
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "Magic"),
            ],
            steps[0].Lines);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "takes 1 point of"),
                new CombatPanelLine(23, 12, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "lost a spell"),
            ],
            steps[1].Lines);
        Assert.Equal(0.3, steps[1].Seconds, 6);
        Assert.Equal(Goldmoon, steps[2].Creature);
        Assert.Null(steps[2].DownedCreature);
        Assert.Equal(0.3, steps[2].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 14, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 15, CombatMessagePanel.LightGreen, "Goes Down"),
            ],
            steps[2].Lines);
    }

    [Fact]
    public void SpellFlightThenTakenEffectFlashesThenUnaffectedPauses()
    {
        // magic.pas:964: the spell flight; fxengine.pas:1050-1053: a taken
        // effect's message through PrintNameStringAnim(cr, 1, msg), four
        // 70 ms frames gameDelay + 1 times, then ClearMessageWindow;
        // line 1045: 'is Unaffected' through PrintCreatureMessage with
        // its pause and clear.
        var steps = Build(
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.ProjectileAnimation,
                Goldmoon,
                new(SpellKind.CauseBlindness),
                Draconian,
                Origin: new(1, 1),
                Destination: new(5, 1))),
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.TargetMessage,
                Goldmoon,
                new(SpellKind.CauseBlindness),
                Draconian,
                Text: "Draconian is blind",
                EffectAnimation: true)),
            new CombatCreatureMessageEvent(Goldmoon, "is Unaffected", Pause: true));

        Assert.Equal(3, steps.Count);
        var flight = steps[0].Missile!;
        Assert.Equal(new(1, 1), flight.From);
        Assert.Equal(new(5, 1), flight.To);
        Assert.Equal(CombatPresentationCueService.SpellMissilePicture, flight.PictureId);
        Assert.Empty(steps[0].Lines!);

        Assert.Equal(Draconian, steps[1].Creature);
        Assert.True(steps[1].EffectAnimation);
        Assert.Equal(4 * 4 * 0.056, steps[1].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.Yellow, "Draconian"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "is blind"),
            ],
            steps[1].Lines);

        Assert.False(steps[2].EffectAnimation);
        Assert.Equal(0.3, steps[2].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "is Unaffected"),
            ],
            steps[2].Lines);
    }

    [Fact]
    public void ItemLineStaysOnEverySpellStep()
    {
        // viewchar.pas:783-789 prints "Item:" and the name on row 23;
        // magic.pas:984: the line stays until CastSpell clears it.
        var wand = new Item(
            new(10),
            "Wand",
            new(1),
            new StandardItemData(1, 3, 0));
        var itemLine = ItemDisplayNameService.Format(wand);
        var steps = CombatAttackMessageBuilder.Build(
            [
                new CombatItemUsedEvent(Goldmoon, wand),
                new CombatNonWeaponDamageEvent(Draconian, 3, 0x02),
                new CombatMessageWindowClearedEvent(),
                new CombatItemLineClearedEvent(),
                new CombatBottomLineEvent("Spell Aborted"),
            ],
            Name,
            id => id == Draconian,
            GameDelay);

        Assert.Equal(3, steps.Count);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "uses an item"),
            ],
            steps[0].Lines);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Equal(itemLine, steps[0].ItemLine);
        Assert.Equal(itemLine, steps[1].ItemLine);
        Assert.True(steps[1].DamageAnimation);
        Assert.Null(steps[2].ItemLine);
    }

    [Fact]
    public void CastLinePausesThenShowsTheSpellOnRowTwentyThreeUntilCleared()
    {
        // magic.pas:2608-2610 PrintCastSpellMsg in combat:
        // PrintCreatureMessage(cr, 'Casts a Spell', 10, True) pauses and
        // clears (charhlp.pas:990-993) before row 23 gets "Spell:" and
        // spellNames[15] = 'Magic Missile' (gdconsts.pas:587-590); the
        // row stays through the flight until magic.pas:984 clears it.
        var steps = Build(
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.CastMessage,
                Goldmoon,
                new(SpellKind.MagicMissile),
                Text: "Goldmoon Casts a Spell: Magic Missile")),
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.ProjectileAnimation,
                Goldmoon,
                new(SpellKind.MagicMissile),
                Draconian,
                Origin: new(1, 1),
                Destination: new(5, 1))),
            new CombatItemLineClearedEvent(),
            new CombatBottomLineEvent("Spell Aborted"));

        Assert.Equal(3, steps.Count);
        Assert.Equal(Goldmoon, steps[0].Creature);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Casts a Spell"),
            ],
            steps[0].Lines);
        Assert.Null(steps[0].SpellLine);
        Assert.Equal("Magic Missile", steps[1].SpellLine);
        Assert.Empty(steps[1].Lines!);
        Assert.NotNull(steps[1].Missile);
        Assert.Null(steps[2].SpellLine);
    }

    [Theory]
    [InlineData(47, KrynnSoundCommands.AlternateStep)]
    [InlineData(51, KrynnSoundCommands.SpellFiftyOne)]
    [InlineData(15, KrynnSoundCommands.DefaultSpell)]
    public void CastSoundStartsWithTheFirstBoltAfterTheCastLine(
        byte spellId,
        ushort command)
    {
        // magic.pas:944 prints the cast line; lines 954-961 then face the
        // target and start soundIds[7] (command 11) for spell 47,
        // soundIds[4] (command 8) for spell 51 and defaultSpellSound
        // (command 2) otherwise; line 964 flies the bolt.
        var steps = Build(
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.CastMessage,
                Goldmoon,
                SpellId.FromChampions(spellId),
                Text: "Goldmoon Casts a Spell")),
            Facing(spellId),
            Bolt(spellId, Draconian));

        Assert.Equal(2, steps.Count);
        Assert.Null(steps[0].SoundCommand);
        Assert.NotNull(steps[1].Missile);
        Assert.Equal(command, steps[1].SoundCommand);
    }

    [Fact]
    public void EachFurtherTargetBoltStartsTheDefaultSpellSound()
    {
        // magic.pas:1147-1153 ApplyEffectToTargets: every target but the
        // last listed gets defaultSpellSound and its own bolt, after the
        // cast's own sound and bolt (lines 954-964).
        var other = new CharacterId(1003);
        var steps = Build(
            Facing(47),
            Bolt(47, Draconian),
            Bolt(47, other));

        Assert.Equal(2, steps.Count);
        Assert.Equal(KrynnSoundCommands.AlternateStep, steps[0].SoundCommand);
        Assert.Equal(KrynnSoundCommands.DefaultSpell, steps[1].SoundCommand);
    }

    [Fact]
    public void SelfCastSoundStartsBeforeTheDamageSound()
    {
        // A spell on the caster's own cell flies nothing
        // (CombatAnimateMovingIcon needs two path steps), but lines
        // 957-961 still start its sound; the damage that follows starts
        // damageSnd through PrintNameStringAnim (charhlp.pas:1268-1271).
        var steps = Build(
            Facing(15),
            new CombatNonWeaponDamageEvent(Goldmoon, 4, 0));

        Assert.Equal(2, steps.Count);
        Assert.Equal(KrynnSoundCommands.DefaultSpell, steps[0].SoundCommand);
        Assert.Equal(0, steps[0].Seconds);
        Assert.Equal(KrynnSoundCommands.Damage, steps[1].SoundCommand);
        Assert.True(steps[1].DamageAnimation);
    }

    [Fact]
    public void SelfCastSoundGoesWithTheEffectMessage()
    {
        var steps = Build(
            Facing(51),
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.TargetMessage,
                Goldmoon,
                new(SpellKind.LightningBolt),
                Goldmoon,
                Text: "Goldmoon is affected",
                EffectAnimation: true)));

        var step = Assert.Single(steps);
        Assert.True(step.EffectAnimation);
        Assert.Equal(KrynnSoundCommands.SpellFiftyOne, step.SoundCommand);
    }

    private static CombatSpellPresentationEvent Facing(byte spellId) =>
        new(new(
            SpellPresentationEventKind.CasterFacesTarget,
            Goldmoon,
            SpellId.FromChampions(spellId),
            Draconian,
            Origin: new(1, 1),
            Destination: new(5, 1),
            IconFacing: 2));

    private static CombatSpellPresentationEvent Bolt(
        byte spellId,
        CharacterId target) =>
        new(new(
            SpellPresentationEventKind.ProjectileAnimation,
            Goldmoon,
            SpellId.FromChampions(spellId),
            target,
            Origin: new(1, 1),
            Destination: new(5, 1)));

    [Fact]
    public void MiscastShowsTheSameCastLine()
    {
        // magic.pas:938: PrintCastSpellMsg(p, 'miscasts', spell); the
        // combat branch (lines 2608-2610) never prints the text argument.
        var steps = Build(
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.CastMessage,
                Draconian,
                new(SpellKind.MagicMissile),
                Text: "Draconian miscasts Magic Missile")),
            new CombatPauseEvent());

        Assert.Equal(2, steps.Count);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.Yellow, "Draconian"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Casts a Spell"),
            ],
            steps[0].Lines);
        Assert.Equal("Magic Missile", steps[1].SpellLine);
    }

    [Fact]
    public void CastLineReplacesTheItemLine()
    {
        // viewchar.pas:783-789 leaves "Item:" on row 23; an item's miscast
        // (magic.pas:938 ignores usingItemFlag) pauses with it still
        // shown, then Border.ClearBox(0, 23, 39, 23) (line 2609) replaces
        // it with the spell line.
        var wand = new Item(
            new(10),
            "Wand",
            new(1),
            new StandardItemData(1, 3, 0));
        var steps = Build(
            new CombatItemUsedEvent(Goldmoon, wand),
            new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.CastMessage,
                Goldmoon,
                new(SpellKind.MagicMissile))),
            new CombatPauseEvent());

        Assert.Equal(3, steps.Count);
        Assert.Equal(ItemDisplayNameService.Format(wand), steps[1].ItemLine);
        Assert.Null(steps[1].SpellLine);
        Assert.Null(steps[2].ItemLine);
        Assert.Equal("Magic Missile", steps[2].SpellLine);
    }

    private static string Name(CharacterId id) =>
        id == Draconian ? "Draconian" : "Goldmoon";

    private static IReadOnlyList<CombatMessageStep> Build(params CombatEvent[] events) =>
        CombatAttackMessageBuilder.Build(
            events,
            Name,
            id => id == Draconian,
            GameDelay);
}
