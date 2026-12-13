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
        // A weapon attack's hit, miss and CreatureDowned sounds play with
        // its message steps (CombatAttackMessageBuilder), one per swing
        // as cbtacts.pas RollAttacks starts them.
        ushort? sound = action.Attack is not null
            ? null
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
            // combatai.pas:443-455 and cbtacts.pas:391-430: a move turns
            // and steps the mover with the view following it; nothing marks
            // the creature it heads for.
            action.Decision.Intent == CombatAiIntent.Move
                ? null
                : action.Spell?.Cast.Target ??
                    action.Decision.Target,
            sound,
            downed,
            projectile,
            projectilePictureId,
            missile?.FrameCount ??
                (byte)(projectile ? 2 : 0),
            missile?.PaceSeconds ?? 0,
            missile?.MirrorHorizontally ?? false,
            AttackFrame: actor is not null &&
                UsesAttackFrame(action));
    }

    /// <summary>
    /// The actor's frame-1 (attack) sprite is drawn by MakeAttack
    /// (cbtacts.pas:912) and by CastSpell for a spell or item
    /// (magic.pas:956). A move step redraws the normal frame 0
    /// (combat.pas:466, combatai.pas:447), as do the other actions.
    /// </summary>
    private static bool UsesAttackFrame(CombatEncounterAction action) =>
        action.Attack is not null ||
        action.Ranged is not null ||
        action.Sweep is not null ||
        action.Decision.Intent is
            CombatAiIntent.MeleeAttack or
            CombatAiIntent.RangedAttack or
            CombatAiIntent.CastSpell or
            CombatAiIntent.UseItem;
}
