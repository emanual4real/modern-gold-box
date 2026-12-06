using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatPresentationCueService
{
    private readonly CombatMissilePresentationResolver missiles =
        new();

    public CombatPresentationCue Create(
        CombatEncounterAction action,
        CombatWeaponProfile? weapon = null,
        byte direction = 0)
    {
        ArgumentNullException.ThrowIfNull(action);
        CharacterId? actor = action.Decision.Intent is
            CombatAiIntent.Done or CombatAiIntent.Guard
            ? null
            : action.Actor;
        var attackResult =
            action.Attack ?? action.Ranged?.Attack;
        var downed = attackResult is not null &&
            attackResult.Hit &&
            attackResult.DefenderStatus is
                CreatureStatus.Unconscious or
                CreatureStatus.Dying or
                CreatureStatus.Dead or
                CreatureStatus.Stoned or
                CreatureStatus.Gone or
                CreatureStatus.Removed or
                CreatureStatus.Exploded;
        var missile = action.Ranged is not null
            ? missiles.Resolve(weapon, direction)
            : null;
        ushort? sound = action.Attack is { } attack
            ? downed
                ? KrynnSoundCommands.CreatureDowned
                : attack.Hit
                    ? KrynnSoundCommands.Hit
                    : KrynnSoundCommands.Miss
            : action.Movement is not null
                ? KrynnSoundCommands.Step
                : action.Ranged is not null
                    ? missile!.SoundCommand
                : action.Spell is { } spell
                    ? spell.Cast.Spell.Value switch
                    {
                        47 => KrynnSoundCommands.AlternateStep,
                        51 => KrynnSoundCommands.SpellFiftyOne,
                        _ => KrynnSoundCommands.DefaultSpell,
                    }
                : null;
        var projectile =
            action.Ranged is not null ||
            action.Spell?.PresentationEvents?.Any(
                presentation =>
                    presentation.Kind ==
                    SpellPresentationEventKind.ProjectileAnimation)
                == true;
        var projectilePictureId =
            action.Ranged is not null
                ? missile!.PictureId
                : projectile
                    ? (byte?)18
                    : null;
        return new(
            actor,
            action.Spell?.Cast.Target ??
                action.Decision.Target,
            sound,
            downed,
            projectile,
            projectilePictureId,
            missile?.FrameCount ??
                (byte)(projectile ? 2 : 0),
            missile?.PaceSeconds ?? 0,
            missile?.MirrorHorizontally ?? false);
    }
}
