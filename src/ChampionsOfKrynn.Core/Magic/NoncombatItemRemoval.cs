using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The parts of a removal handler that run when an item's effect comes off
/// outside combat (viewchar.pas:598-602, fxengine.pas:286-287) and that
/// <see cref="EffectHandlerDispatcher"/> leaves to the host: effects 3, 13,
/// 15, 18, 28, 71 and 95. The source calls the handler with the removed
/// flag set, and these ignore it, so they run as they do in combat
/// (CombatSession.ApplyItemRemovalOuterLayer is the combat version).
/// </summary>
public static class NoncombatItemRemoval
{
    public static bool Handles(EffectId id) =>
        id == KnownEffectIds.SticksToSnakes ||
        id == KnownEffectIds.ReviveAsMad ||
        id == KnownEffectIds.PoisonDamage ||
        id == KnownEffectIds.HalfElfResistance ||
        id == KnownEffectIds.MirrorImage ||
        id == KnownEffectIds.ReflectSpell ||
        id == KnownEffectIds.ElfResistance;

    /// <summary>
    /// Runs the handler's lasting part for <paramref name="removal"/> on
    /// <paramref name="wielder"/> and returns what it printed, in order.
    /// </summary>
    /// <param name="random">
    /// The host's dice. Unimplemented without one: the die of 18, 28, 71
    /// and 95 is not spent, so the random sequence the source would
    /// advance is not.
    /// </param>
    /// <remarks>
    /// - 3 EffSticksToSnakes (effhndlr.pas:767-781): penalty is
    ///   curAtt[1] + curAtt[2] (a Byte). A strength above it comes off the
    ///   node being freed, which is gone; otherwise RemoveEffect(3, nil)
    ///   removes the first effect 3, then 'is fighting with snakes' is
    ///   printed. SOURCE DEFECT (effhndlr.pas:777, fxengine.pas:274-296):
    ///   when the item's node is also the first effect 3, the inner
    ///   RemoveEffect frees it and the outer one unlinks a freed node.
    ///   C# has no freed node: only another effect 3 is removed.
    ///   SOURCE DEFECT (effhndlr.pas:780, charhlp.pas:1439-1446): EndActions
    ///   writes through combatAddr^, nil or stale outside combat; C#
    ///   cannot write through it, so it is not run.
    /// - 13 EffReviveAsMad (effhndlr.pas:860-873): the revival the death
    ///   path runs (NoncombatHitPointZeroEffects). SOURCE DEFECT
    ///   (effhndlr.pas:872, fxengine.pas:274-296): RemoveEffect(13,
    ///   handlerData) frees the node being removed, which the outer
    ///   RemoveEffect then unlinks; the node is already gone, so no other
    ///   effect 13 is removed.
    /// - 15 EffSlowPoisonHit (effhndlr.pas:879-888): a fresh effect 15 (10
    ///   minutes, the node's strength) and, when it was added and the
    ///   wielder has more than 1 hit point, 1 damage. Unimplemented:
    ///   DisplayParty (line 886), which the host's redraw covers.
    /// - 18 and 95 EffHalfElfResistance and EffElfResistance (effhndlr.pas:
    ///   900-906, 1922-1928): RollDice(1, 100) is spent; the nullified
    ///   attack is scratch that each attack resets.
    /// - 28 EffMirrorImage (effhndlr.pas:1004-1013): RollDice(1, strength
    ///   div 16 + 1), and above 1 'lost an image'; the strength drop is on
    ///   the node being freed. PORT DEFECT (effhndlr.pas:1006): the source
    ///   also tests the stale currentSpell and multiTarget; the port treats
    ///   no spell as in progress.
    /// - 71 EffReflectSpell (effhndlr.pas:1579-1597): RollDice(1, 10), and
    ///   a 1 prints 'reflects the spell'. PORT DEFECT (effhndlr.pas:
    ///   1581-1582): the source tests spellTbl[currentSpell].area, stale
    ///   outside a spell (an area above 14 reflects on any roll); the port
    ///   treats no spell as in progress. Unimplemented: the target and icon
    ///   animation (effhndlr.pas:1587-1594), which read the arena.
    /// A flagged id that is not listed has no lasting part to run.
    /// </remarks>
    public static IReadOnlyList<CreatureMessage> Apply(
        Character wielder,
        EffectRemovalResult removal,
        IRandom? random)
    {
        ArgumentNullException.ThrowIfNull(wielder);
        ArgumentNullException.ThrowIfNull(removal);
        var messages = new List<CreatureMessage>();
        if (removal.Effect is not { } node || !Handles(node.Id))
        {
            return messages;
        }

        if (node.Id == KnownEffectIds.SticksToSnakes)
        {
            var penalty = unchecked((byte)(
                wielder.Runtime.CurrentAttacks[0] +
                wielder.Runtime.CurrentAttacks[1]));
            if (node.Strength <= penalty)
            {
                wielder.RemoveEffect(KnownEffectIds.SticksToSnakes);
            }
            messages.Add(Say(wielder, "is fighting with snakes"));
        }
        else if (node.Id == KnownEffectIds.ReviveAsMad)
        {
            NoncombatHitPointZeroEffects.ReviveAsMad(
                wielder,
                messages,
                removeEffect: false);
        }
        else if (node.Id == KnownEffectIds.PoisonDamage)
        {
            if (wielder.AddEffectIfNoLock(new(
                    KnownEffectIds.PoisonDamage,
                    10,
                    node.Strength,
                    1)) &&
                wielder.CurrentHitPoints > 1)
            {
                var damage = RecurringNoncombatDamage.Apply(wielder);
                NoncombatDamageMessages.Add(messages, wielder, damage);
            }
        }
        else if (node.Id == KnownEffectIds.MirrorImage)
        {
            if (random?.Next(1, (node.Strength >> 4) + 1) > 1)
            {
                messages.Add(Say(wielder, "lost an image"));
            }
        }
        else if (node.Id == KnownEffectIds.ReflectSpell)
        {
            if (random?.Next(1, 10) == 1)
            {
                messages.Add(Say(wielder, "reflects the spell"));
            }
        }
        else
        {
            random?.Next(1, 100);
        }
        return messages;
    }

    private static CreatureMessage Say(Character wielder, string text) =>
        new(wielder.Identity.Id, text, wielder.InPlay);
}
