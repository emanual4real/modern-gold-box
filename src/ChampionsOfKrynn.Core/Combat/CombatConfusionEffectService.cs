using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatConfusionEffectService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;
    private readonly CombatAddEffectWithMessageService effectAdder;

    public CombatConfusionEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
        effectAdder = new(random);
    }

    public bool Trigger(
        CombatSession session,
        CombatantState target)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        var roll = random.Next(1, 100);
        var berserkApplied = false;
        // PORT DEFECT (effhndlr.pas:1075-1099): curChar, the caster
        // condition 9 reads inside AddEffectWithMessage, is not tracked;
        // condition 21 runs on the confused creature's own turn, so it
        // stands in (as it does for the save below).
        if (roll <= 10)
        {
            // effhndlr.pas:1072-1080.
            target.Character.RemoveEffect(KnownEffectIds.Confusion);
            target.Panicked = true;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7f)
            {
                target.Character.Identity.SetNpc(0xb3);
            }

            target.Target = null;
            effectAdder.Add(
                session,
                target,
                target,
                KnownEffectIds.Fear,
                10,
                "runs away",
                null,
                usingItem: false,
                strength: 0,
                onRemove: 1);
        }
        else if (roll <= 60)
        {
            // effhndlr.pas:1084-1087: PrintNameStringAnim, then
            // ClearMessageWindow, then EffHelpless.
            session.RecordEvent(new CombatEffectMessageEvent(
                target.Character.Identity.Id,
                "is confused"));
            target.EndActions();
        }
        else if (roll <= 80)
        {
            // effhndlr.pas:1090-1092.
            effectAdder.Add(
                session,
                target,
                target,
                KnownEffectIds.Berserk,
                1,
                "goes berserk",
                null,
                usingItem: false,
                strength: unchecked((byte)target.Character.Runtime.Hostile),
                onRemove: 1);
            BerserkEffectService.Apply(session, target);
            berserkApplied = true;
        }
        else
        {
            // effhndlr.pas:1094-1097.
            session.RecordEvent(new CombatEffectMessageEvent(
                target.Character.Identity.Id,
                "is enraged"));
        }

        // effhndlr.pas:1105: condition 21 runs on the creature's own turn,
        // so curChar is the confused creature (combat.pas:204, 213) and
        // effects 8/9/45/46 compare its own alignment.
        if (savingThrows.Roll(
                target.Character,
                4,
                -2,
                target.Character).Saved)
        {
            target.Character.RemoveEffect(KnownEffectIds.Confusion);
        }

        return berserkApplied;
    }
}
