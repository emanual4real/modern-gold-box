using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatPresentationCueServiceTests
{
    private readonly CombatPresentationCueService service = new();

    [Fact]
    public void HitUsesActionFrameAndLeavesSoundToMessageSteps()
    {
        // cbtacts.pas:844-861 plays soundIds[3] (command 7) once per
        // hitting swing, so the sound comes from the attack's message
        // steps (CombatAttackMessageBuilder), not the action cue.
        var action = new CombatEncounterAction(
            1,
            new CharacterId(7),
            new(
                CombatAiIntent.MeleeAttack,
                new CharacterId(9)),
            Attack: new(
                Hit: true,
                AttackRoll: 10,
                DamageRolled: 4,
                DamageApplied: 4,
                DefenderStatus: CreatureStatus.Okay,
                Overkill: 0));

        var cue = service.Create(action);

        Assert.Equal(new CharacterId(7), cue.AnimationActor);
        Assert.Equal(new CharacterId(9), cue.Target);
        Assert.Null(cue.SoundCommand);
    }

    [Fact]
    public void MissAndMovementUseTheirSourceCommands()
    {
        // cbtacts.pas:862-864 plays the miss command with the miss
        // message step, so the cue carries none;
        // explore.pas:264-266 uses command 10 for a movement step.
        var miss = service.Create(
            new(
                1,
                new CharacterId(7),
                new(CombatAiIntent.MeleeAttack),
                Attack: new(
                    Hit: false,
                    AttackRoll: 2,
                    DamageRolled: 0,
                    DamageApplied: 0,
                    DefenderStatus: CreatureStatus.Okay,
                    Overkill: 0)));
        var move = service.Create(
            new(
                1,
                new CharacterId(7),
                new(CombatAiIntent.Move),
                Movement: new(
                    true,
                    [])));

        Assert.Null(miss.SoundCommand);
        Assert.Equal(
            KrynnSoundCommands.Step,
            move.SoundCommand);
    }

    [Fact]
    public void OnlyAttacksAndCastsUseTheAttackFrame()
    {
        // cbtacts.pas:912 (MakeAttack) and magic.pas:956 (CastSpell) draw
        // the actor's frame 1; a move step draws frame 0 (combat.pas:466,
        // combatai.pas:447).
        var attack = service.Create(
            new(
                1,
                new CharacterId(7),
                new(CombatAiIntent.MeleeAttack, new CharacterId(9)),
                Attack: new(
                    Hit: true,
                    AttackRoll: 10,
                    DamageRolled: 4,
                    DamageApplied: 4,
                    DefenderStatus: CreatureStatus.Okay,
                    Overkill: 0)));
        var move = service.Create(
            new(
                1,
                new CharacterId(7),
                new(CombatAiIntent.Move),
                Movement: new(true, [])));

        Assert.True(attack.AttackFrame);
        Assert.False(move.AttackFrame);
        Assert.Equal(new CharacterId(7), move.AnimationActor);
        foreach (var intent in new[]
                 {
                     CombatAiIntent.CastSpell,
                     CombatAiIntent.UseItem,
                     CombatAiIntent.RangedAttack,
                 })
        {
            Assert.True(service.Create(
                    new(1, new CharacterId(7), new(intent)))
                .AttackFrame);
        }
        foreach (var intent in new[]
                 {
                     CombatAiIntent.Done,
                     CombatAiIntent.Guard,
                     CombatAiIntent.Flee,
                     CombatAiIntent.Yell,
                 })
        {
            Assert.False(service.Create(
                    new(1, new CharacterId(7), new(intent)))
                .AttackFrame);
        }
    }

    [Fact]
    public void MoveMarksNoTarget()
    {
        // combatai.pas:443-455: an AI move steps toward its target, but
        // only the mover is drawn; the target is not marked.
        var cue = service.Create(
            new(
                1,
                new CharacterId(7),
                new(CombatAiIntent.Move, new CharacterId(9)),
                Movement: new(true, [])));

        Assert.Null(cue.Target);
        Assert.Equal(new CharacterId(7), cue.AnimationActor);
        Assert.False(cue.AttackFrame);
    }

    [Fact]
    public void GuardAndDoneDoNotAnimate()
    {
        foreach (var intent in
                 new[] { CombatAiIntent.Guard, CombatAiIntent.Done })
        {
            var cue = service.Create(
                new(
                    1,
                    new CharacterId(7),
                    new(intent)));

            Assert.Null(cue.AnimationActor);
            Assert.Null(cue.SoundCommand);
        }
    }

    [Fact]
    public void DownedTargetSetsFlagAndLeavesSoundToMessageSteps()
    {
        // cbtacts.pas ProcessAttackResult calls CreatureDowned, whose
        // sound (command 5) plays with the downed message step.
        var cue = service.Create(
            new(
                1,
                new CharacterId(7),
                new(
                    CombatAiIntent.MeleeAttack,
                    new CharacterId(9)),
                Attack: new(
                    Hit: true,
                    AttackRoll: 20,
                    DamageRolled: 12,
                    DamageApplied: 12,
                    DefenderStatus: CreatureStatus.Dead,
                    Overkill: 2)));

        Assert.Equal(new CharacterId(9), cue.Target);
        Assert.True(cue.TargetDowned);
        Assert.Null(cue.SoundCommand);
    }

    [Theory]
    [InlineData(47)]
    [InlineData(51)]
    [InlineData(11)]
    public void SpellCueStartsNoSound(byte spellId)
    {
        // magic.pas:954-961 starts the spell's sound after the cast line
        // (line 944), so it goes with the caster-facing message step
        // (CombatSpellMessageBuilderTests), not with the action's start.
        var caster = new CharacterId(7);
        var target = new CharacterId(9);
        var cue = service.Create(
            new(
                1,
                caster,
                new(
                    CombatAiIntent.CastSpell,
                    target,
                    SpellId.FromChampions(spellId)),
                Spell: new(
                    new(
                        SpellId.FromChampions(spellId),
                        caster,
                        target,
                        false,
                        true),
                    null,
                    0,
                    0,
                    null)));

        Assert.Equal(target, cue.Target);
        Assert.Null(cue.SoundCommand);
    }

    [Fact]
    public void RangedAttackUsesMissileCue()
    {
        var cue = service.Create(
            new(
                1,
                new CharacterId(7),
                new(
                    CombatAiIntent.RangedAttack,
                    new CharacterId(9)),
                Ranged: new(
                    new(
                        Hit: true,
                        AttackRoll: 10,
                        DamageRolled: 4,
                        DamageApplied: 4,
                        DefenderStatus: CreatureStatus.Okay,
                        Overkill: 0),
                    DoubledDistance: 6,
                    RangePenalty: 0,
                    AmmunitionConsumed: 1)));

        Assert.True(cue.Projectile);
        // cbtacts.pas:914-916: AnimateMissile starts the missile's sound
        // after MakeAttack's Delay(100), so the flight step plays it, not
        // the cue at the start of the action.
        Assert.Null(cue.SoundCommand);
        Assert.Equal(
            (byte?)20,
            cue.ProjectilePictureId);
        Assert.Equal(new CharacterId(9), cue.Target);
    }

    [Fact]
    public void SpellProjectileEventUsesSharedMovingIconCue()
    {
        var caster = new CharacterId(7);
        var target = new CharacterId(9);
        var spell = new SpellId(SpellKind.Fireball);
        var cue = service.Create(
            new(
                1,
                caster,
                new(
                    CombatAiIntent.CastSpell,
                    target,
                    spell),
                Spell: new(
                    new(
                        spell,
                        caster,
                        target,
                        false,
                        true,
                        [
                            new(
                                SpellPresentationEventKind.ProjectileAnimation,
                                caster,
                                spell,
                                target),
                        ]),
                    null,
                    0,
                    0,
                    null,
                    PresentationEvents:
                    [
                        new(
                            SpellPresentationEventKind.ProjectileAnimation,
                            caster,
                            spell,
                            target),
                    ])));

        Assert.True(cue.Projectile);
        Assert.Equal(target, cue.Target);
        Assert.Equal(
            (byte?)18,
            cue.ProjectilePictureId);
    }
}
