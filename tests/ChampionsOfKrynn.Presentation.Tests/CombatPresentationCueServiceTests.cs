using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatPresentationCueServiceTests
{
    private readonly CombatPresentationCueService service = new();

    [Fact]
    public void HitUsesActionFrameAndSourceHitSound()
    {
        // cbtacts.pas:844-861 plays soundIds[3] (command 7) on a hit.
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
        Assert.Equal(KrynnSoundCommands.Hit, cue.SoundCommand);
    }

    [Fact]
    public void MissAndMovementUseTheirSourceCommands()
    {
        // cbtacts.pas:844-864 plays command 7 on hit and 9 on miss;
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

        Assert.Equal(
            KrynnSoundCommands.Miss,
            miss.SoundCommand);
        Assert.Equal(
            KrynnSoundCommands.Step,
            move.SoundCommand);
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
}
