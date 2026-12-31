using ModernGoldBox.Core.Combat.Spells;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

// magic.pas and effhndlr.pas (CoK): the monsters' special attacks (condition 14): CoK's table of cone breaths, the thrown fireball,
// the blinding breath or energy bolts, and the dispelling gaze. The lightning and cone breathing is shared.
public sealed partial class ChampionsSpellCaster
{
    private const byte AimSpell = 61;
    private const byte PoisonAimSpell = 36;

    // magic.pas:EffDragonBreath (effects 6, 83, 104), EffBreathePoison (84, an area 3 cells on, allies not looked for) and
    // EffBreatheAcid (90), for the shared routine (decision MG-14).
    // DECIDED (user, 2026-12-26): both games say "breathes fire" (DKK); CoK's magic.pas:EffDragonBreath writes "breathes Fire".
    private static readonly Dictionary<byte, BreathAttack> ChampionsBreaths = new()
    {
        [(byte)EffectKind.ColdBreath] = new(0x22, 3, 8, 1, AimSpell, "breathes cold"),
        [(byte)EffectKind.ShortColdBreath] = new(0x22, 3, 7, 3, AimSpell, "breathes cold"),
        [(byte)EffectKind.Effect104] = new(0x21, 3, 9, 3, AimSpell, "breathes fire"),
        [(byte)EffectKind.PoisonBreath] = new(0x20, 255, 3, 3, PoisonAimSpell, "breathes poison", SparesAllies: false),
        [(byte)EffectKind.Effect90] = new(0x30, 1, 6, 3, AimSpell, "breathes acid"),
    };

    protected override IReadOnlyDictionary<byte, BreathAttack> Breaths => ChampionsBreaths;

    // EffDragonBreath also fills up a count above 3, as a monster's record may hold.
    protected override bool RefillsBreaths(Effect node) => node.Strength > 3 && node.Id is
        (byte)EffectKind.ColdBreath or (byte)EffectKind.ShortColdBreath or (byte)EffectKind.Effect104;

    // Unimplemented: the breather turns toward the target before the breath flies (SetCreatureFacing, magic.pas:2427,
    // 2460, 2498 and 2565), which also sets the facing that rear attacks read.
    protected override void ShowBreath(CombatantState breather, int x, int y, bool bolt) =>
        Flew?.Invoke(new(bolt ? (byte)SpellKind.LightningBolt : AimSpell, breather.X, breather.Y, x, y, Burst: false));

    private void RegisterMonsterAttacks()
    {
        RegisterBreaths();
        fight.Effects.Register(EffectKind.StoredFireball, (_, call) => EffThrowFireball(call));
        fight.Effects.Register(EffectKind.BlindBreathOrBolt, (_, call) => EffBlindBreathEnergyBolt(call));
        fight.Effects.Register(EffectKind.RandomDispelMagic, (_, call) => EffRandomDispelMagic(call));
    }

    /// <summary>
    /// magic.pas:EffThrowFireball (CoK): aims a Fireball without casting it (no spell is spent): 15d6 on the targets, then the effect is
    /// gone. The creature's actions do not end.
    /// </summary>
    public void EffThrowFireball(EffectCall<CombatantState> call)
    {
        State.AreaSpellActive = 1;
        var fireball = (byte)SpellKind.Fireball;
        if (!Select(fireball) || First is not { } target)
        {
            return;
        }

        State.CurrentSpellIndex = fireball;
        fight.Effects.Messages.CreatureMessage(call.Creature, "throws a fireball", true);
        Flew?.Invoke(new(fireball, call.Creature.X, call.Creature.Y, target.X, target.Y, Burst: false));
        ResolveSpell(fireball, 0, false, fight.Effects.RollDamageDice(15, 6), 9);
        State.CurrentSpellIndex = 0;
        fight.Effects.Remove(call.Creature, EffectKind.StoredFireball);
    }

    /// <summary>
    /// magic.pas:EffBlindBreathEnergyBolt (2312, CoK): three times in four, a creature with an adjacent enemy may breathe on it (10 damage
    /// on a save, else 20 and blindness, which ends its actions); otherwise it fires two energy bolts of 1d8 + 2.
    /// </summary>
    public void EffBlindBreathEnergyBolt(EffectCall<CombatantState> call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        var breather = call.Creature;
        var effects = fight.Effects;
        if (effects.RoundNumber == 0)
        {
            var filled = node.With(edit => edit.Strength = 3);
            EffectEngine<CombatantState>.ReplaceNode(breather, node, filled);
            node = filled;
        }

        if (effects.Roll(1, 100) > 75)
        {
            return;
        }

        if (node.Strength != 0 && effects.Roll(1, 100) <= 25)
        {
            // The last enemy next to it, past the list's first entry (itself).
            var adjacent = fight.Targets.BuildTargetList(breather.X, breather.Y, 1, 1)
                .Skip(1)
                .Select(entry => entry.Target)
                .LastOrDefault(other => other.Side != breather.Side);
            if (adjacent is not null)
            {
                effects.Messages.CreatureMessage(breather, SpellTexts.Breathes, true);
                if (effects.Host.RollSavingThrow(adjacent, 3, 0))
                {
                    effects.InflictNonWeaponDamage(adjacent, 10, 0, true);
                }
                else
                {
                    effects.InflictNonWeaponDamage(adjacent, 20, 0, false);
                    effects.AddEffectWithMessage(
                        adjacent, (byte)EffectKind.Blind, 0, 0, false, false, false, "is blinded");
                    CombatAi<CombatantState>.EndActions(breather);
                }

                EffectEngine<CombatantState>.ReplaceNode(breather, node, node.With(edit => edit.Strength--));
                return;
            }
        }

        var fired = false;
        for (var bolts = 0; bolts < 2;)
        {
            if (!Select(AimSpell) || First is not { } target)
            {
                break;
            }

            bolts++;
            effects.Messages.CreatureMessage(breather, "Fires An Energy Bolt!", true);
            Flew?.Invoke(new(AimSpell, breather.X, breather.Y, target.X, target.Y, Burst: false));
            effects.InflictNonWeaponDamage(target, unchecked((byte)(effects.RollDamageDice(1, 8) + 2)), 0, false);
            if (target.Character.InPlay && bolts == 1)
            {
                effects.InflictNonWeaponDamage(target, unchecked((byte)(effects.RollDamageDice(1, 8) + 2)), 0, false);
                bolts++;
            }

            fired = true;
        }

        if (fired)
        {
            CombatAi<CombatantState>.EndActions(breather);
        }
    }

    /// <summary>effhndlr.pas:EffRandomDispelMagic (1632, CoK): one time in twenty, the whole of Dispel Magic.</summary>
    // PORT DEFECT: effhndlr.pas:1634 runs spellDispatch[41] on whatever targets and aimed cell the last spell left; the port aims it at
    // the creature's own combat target, and does nothing when it has none.
    public void EffRandomDispelMagic(EffectCall<CombatantState> call)
    {
        if (fight.Effects.Roll(1, 20) != 1 || call.Creature.Target is not CombatantState target)
        {
            return;
        }

        State.SpellTargets.Clear();
        State.SpellTargets.Add(target);
        State.TargetX = unchecked((byte)target.X);
        State.TargetY = unchecked((byte)target.Y);
        State.CurrentSpellIndex = (byte)SpellKind.DispelMagic;
        RunHandler((byte)SpellKind.DispelMagic);
        State.CurrentSpellIndex = 0;
    }
}
