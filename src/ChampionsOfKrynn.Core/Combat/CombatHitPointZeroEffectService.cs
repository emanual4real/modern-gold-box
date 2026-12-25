using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The acid pool of a dying creature, and the mad revival as a spell that adds it runs it. The effect engine
/// (<see cref="Effects.ChampionsEffectEngine"/>) has the handlers of condition 13.
/// </summary>
public sealed class CombatHitPointZeroEffectService
{
    private readonly IRandom random;

    public CombatHitPointZeroEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    /// <param name="removeEffect">
    /// False when the effect's own node is already gone, as when an item
    /// that grants it comes off (effhndlr.pas:872 removes handlerData, the
    /// node being removed, so no other effect 13 may go).
    /// </param>
    public static void ApplyReviveAsMad(
        CombatSession session,
        CombatantState target,
        bool removeEffect = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Character.Status == CreatureStatus.Okay)
        {
            return;
        }

        // effhndlr.pas:860-873
        target.Character.Status = CreatureStatus.Okay;
        target.Character.InPlay = true;
        // fxengine.pas:1088 ReviveDeadCreature: IsValidCreatureLoc with
        // moving True.
        if (!session.TryRestoreToArena(target, moving: true))
        {
            return;
        }
        target.Character.CurrentHitPoints = 20;
        target.Character.AddEffect(new(
            KnownEffectIds.Animated,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.Immolate,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.CombatBonus,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.EndTransformation,
            6,
            255,
            1));
        if (removeEffect)
        {
            target.Character.RemoveEffect(KnownEffectIds.ReviveAsMad);
        }
        target.Character.Spells.ClearMemorized();
    }

    public (CombatPosition? Position, byte? Duration) ApplyCreateAcidPool(
        CombatSession session,
        CombatantState creature)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Character.CurrentHitPoints > 0 &&
            creature.IsInPlay)
        {
            return (null, null);
        }

        var ownedCount = (byte)creature.Character.Effects.Count(effect =>
            effect.Id == KnownEffectIds.RemoveAcidPool);
        var duration = (byte)random.Next(1, 6);
        creature.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            duration,
            ownedCount,
            1));
        var node = session.CreateAcidPool(creature, ownedCount);
        // effhndlr.pas:1575
        session.AddEvent(new CombatCreatureMessageEvent(
            creature.Character.Identity.Id,
            "dissolves into acid!"));
        return (node?.Position, duration);
    }
}
