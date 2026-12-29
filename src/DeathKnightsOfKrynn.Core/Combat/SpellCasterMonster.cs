using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Effects;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the monster attacks only DKK has: Stored Fireball (78), which casts the spell, Gaze Charm (81), and the table of its
// breaths (90 acid, 100 death, 104 fire). The breathing itself is shared (Krynn.Core's SpellCaster).
public sealed partial class SpellCaster
{
    private const byte StoredFireballEffect = 78;
    private const byte GazeCharmEffect = 81;
    private const byte AcidBreathEffect = 90;
    private const byte DeathBreathEffect = 100;
    private const byte FireBreathEffect = 104;
    private const byte CharmPersonMageSpell = 10;
    private const byte DragonBreathAimSpell = 36;

    // magic.pas:2710-2760 (DKK) EffDragonBreath's three breaths, for the shared routine (decision MG-14).
    private static readonly Dictionary<byte, BreathAttack> DeathKnightsBreaths = new()
    {
        [AcidBreathEffect] = new(0x30, 1, 6, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "acid"),
        [DeathBreathEffect] = new(0x60, 1, 8, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "death"),
        [FireBreathEffect] = new(0x21, 3, 9, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "fire"),
    };

    protected override IReadOnlyDictionary<byte, BreathAttack> Breaths => DeathKnightsBreaths;

    private void RegisterMonsterAttacks()
    {
        engine.Register(StoredFireballEffect, (_, call) => EffStoredFireball(call));
        engine.Register(GazeCharmEffect, (_, call) => EffGazeCharm(call));
        RegisterBreaths();
    }

    // magic.pas:2705-2708 (lightning: cell 19, 4 pictures, pace 50) and 2763-2768 (dragon breath: cell 18, 1, 30).
    protected override void ShowBreath(RoundCreature breather, int x, int y, bool bolt) =>
        Show(bolt
            ? MissileFlight.PlanAimed(19, 4, 50, breather.X, breather.Y, x, y)
            : MissileFlight.PlanAimed(18, 1, 30, breather.X, breather.Y, x, y));

    /// <summary>magic.pas:EffStoredFireball (2651): casts Fireball without a prompt; once it is cast the effect is spent.</summary>
    // PORT DEFECT: magic.pas:2651-2660 use the monster's own Fireball memory through CastSpell, which also spends a memorized copy; ported
    // the same, through CharacterRules.RemoveSpell.
    public void EffStoredFireball(EffectCall call)
    {
        var cast = CastSpell(
            FireballSpell, true, true, () => Select(FireballSpell), () => false,
            () => CharacterRules.RemoveSpell(Caster.Character, FireballSpell), () => false);
        if (cast)
        {
            engine.RemoveEffect(call.Creature, StoredFireballEffect);
        }
    }

    private void Show(MissileFlight? flight)
    {
        if (flight is not null)
        {
            Flew?.Invoke(flight);
        }
    }

    /// <summary>magic.pas:EffGazeCharm (2662): picks a target for Charm Person and, if there is one, the creature turns and charms it.</summary>
    public void EffGazeCharm(EffectCall call)
    {
        if (!Select(CharmPersonMageSpell))
        {
            return;
        }

        engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Gazes, true);
        FaceTarget(call.Creature);
        Show(MissileFlight.PlanAimed(18, 4, 50, call.Creature.X, call.Creature.Y, State.TargetX, State.TargetY));
        State.CurrentSpellIndex = CharmPersonMageSpell;
        RunHandler(CharmPersonMageSpell);
    }
}
