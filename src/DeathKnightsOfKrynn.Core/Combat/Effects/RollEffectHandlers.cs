using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Effects;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The handlers only DKK has that act on the attack roll, the armor class and the saving throw (effhndlr.pas, DKK). The ones CoK has
/// too are in <see cref="GoldBoxEffectEngine{TCreature}"/>.
/// </summary>
internal static class RollEffectHandlers
{
    private const byte Barkskin = 48;
    private const byte BlindedBySmoke = 108;
    private const byte InvisibleByFlag = 32;
    private const byte SeeInvisible = 24;
    private const byte InvisibleFlag = 0x40;

    public static void Register(EffectEngine engine)
    {
        engine.Register(Barkskin, BarkskinHandler);
        engine.Register(BlindedBySmoke, BlindedBySmokeHandler);
        engine.Register(InvisibleByFlag, InvisibleByFlagHandler);
    }

    // EffBarkskin (1125-1131): armor class 1 better front and rear, and 1 on the save unless the spell's save is type 4.
    private static void BarkskinHandler(EffectEngine engine, EffectCall call)
    {
        EffectEngine.ChangeArmorClass(call.Creature, -1, -1);
        if (engine.State.CurrentSpellIndex == 0 || engine.Services.SpellSaveType(engine.State.CurrentSpellIndex) != 4)
        {
            engine.ChangeSaveRoll(1);
        }
    }

    // EffBlindedBySmoke (1738-1742): 2 off the damage and the attack roll.
    private static void BlindedBySmokeHandler(EffectEngine engine, EffectCall call)
    {
        engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage - 2));
        engine.Combat.CurrentAttackRoll -= 2;
    }

    // EffInvisibleByFlag (966-974): a creature whose type flags hold the invisible bit ($40).
    // SOURCE DEFECT: the header comment (effhndlr.pas:172-176) says an attacker that does not see invisible cannot target it,
    // but the code asks whether the creature itself (the target) has SEE_INVISIBLE (line 970), not the current character as
    // EffInvisible does. The port keeps the code.
    private static void InvisibleByFlagHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        if (!call.Removed && (creature.Character.Identity.TypeFlags & InvisibleFlag) != 0 &&
            EffectEngine.Find(creature, SeeInvisible) is null)
        {
            engine.State.TargetRefused = true;
            engine.Combat.CurrentAttackRoll -= 4;
        }
    }
}
