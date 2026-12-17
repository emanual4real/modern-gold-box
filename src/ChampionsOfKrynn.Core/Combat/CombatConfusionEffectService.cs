using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatConfusionEffectService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;

    public CombatConfusionEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
    }

    public bool Trigger(
        CombatSession session,
        CombatantState target)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(target);
        var roll = random.Next(1, 100);
        var berserkApplied = false;
        if (roll <= 10)
        {
            target.Character.RemoveEffect(KnownEffectIds.Confusion);
            target.Turned = true;
            target.Target = null;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7f)
            {
                target.Character.Identity.SetNpc(0xb3);
            }

            target.Character.AddEffect(new(
                KnownEffectIds.Fear,
                10,
                0,
                1));
        }
        else if (roll <= 60)
        {
            target.EndActions();
        }
        else if (roll <= 80)
        {
            target.Character.AddEffect(new(
                KnownEffectIds.Berserk,
                1,
                unchecked((byte)target.Character.Runtime.Hostile),
                1));
            BerserkEffectService.Apply(session, target);
            berserkApplied = true;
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
