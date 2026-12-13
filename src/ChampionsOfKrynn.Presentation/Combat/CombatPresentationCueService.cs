using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatPresentationCueService
{
    /// <summary>magic.pas:964 CombatAnimateMovingIcon(..., 4, 30).</summary>
    public const byte SpellMissileFrameCount = 4;

    /// <summary>magic.pas:964.</summary>
    public const byte SpellMissilePace = 30;

    /// <summary>magic.pas:950 BuildIconFacings(18).</summary>
    public const byte SpellMissilePicture = 18;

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
        // as cbtacts.pas RollAttacks starts them; a ranged weapon's sound
        // starts with its missile flight step, after MakeAttack's
        // Delay(100) (cbtacts.pas:914-916, 1362-1407).
        ushort? sound = action.Attack is not null || action.Ranged is not null
            ? null
            : action.Movement is not null
                ? KrynnSoundCommands.Step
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
                    ? (byte?)SpellMissilePicture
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
            // magic.pas:964: a spell flies picture 18 in 4 frames at
            // pace 30.
            missile?.FrameCount ??
                (byte)(projectile ? SpellMissileFrameCount : 0),
            missile?.PaceMilliseconds ??
                (byte)(projectile ? SpellMissilePace : 0),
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
