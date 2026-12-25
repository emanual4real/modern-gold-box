using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the effect handlers of monster attacks that cast spells: Stored Fireball (78), Gaze Charm (81), the lightning breath
// (85) and the dragon breaths (90 acid, 100 death, 104 fire).
// Unimplemented: CharHlp.CombatPrintCreatureInfo.
public sealed partial class SpellCaster : IBreathHost<RoundCreature>
{
    private const byte StoredFireballEffect = 78;
    private const byte GazeCharmEffect = 81;
    private const byte BreathBoltEffect = 85;
    private const byte AcidBreathEffect = 90;
    private const byte DeathBreathEffect = 100;
    private const byte FireBreathEffect = 104;
    private const byte CharmPersonMageSpell = 10;
    private const byte LightningBoltSpell = 51;
    private const byte DragonBreathAimSpell = 36;

    // magic.pas:2710-2760 (DKK) EffDragonBreath's three breaths, for the shared routine (decision MG-14).
    private static readonly Dictionary<byte, BreathAttack> Breaths = new()
    {
        [AcidBreathEffect] = new(0x30, 1, 6, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "acid"),
        [DeathBreathEffect] = new(0x60, 1, 8, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "death"),
        [FireBreathEffect] = new(0x21, 3, 9, 3, DragonBreathAimSpell, CombatMessageText.Breathes + "fire"),
    };

    /// <summary>spellServices.selectTargets(spell, 1, selected): picks the monster's targets for a spell (filling the spell's targets and the aimed cell); true when it did.</summary>
    public Func<byte, bool>? SelectTargets { get; set; }

    /// <summary>CharHlp.DirTowardTarget: the direction (0..7) from a creature toward another; the creature turns that way when it attacks.</summary>
    public Func<RoundCreature, RoundCreature?, byte>? DirectionToward { get; set; }

    private void RegisterMonsterAttacks()
    {
        engine.Register(StoredFireballEffect, (_, call) => EffStoredFireball(call));
        engine.Register(GazeCharmEffect, (_, call) => EffGazeCharm(call));
        engine.Register(BreathBoltEffect, (_, call) => EffBreatheLightning(call));
        engine.Register(AcidBreathEffect, (_, call) => EffDragonBreath(call));
        engine.Register(DeathBreathEffect, (_, call) => EffDragonBreath(call));
        engine.Register(FireBreathEffect, (_, call) => EffDragonBreath(call));
    }

    private bool Select(byte spell) => SelectTargets?.Invoke(spell) ?? false;

    private void FaceTarget(RoundCreature creature)
    {
        if (DirectionToward is { } toward)
        {
            var direction = toward(creature, First);
            if (direction <= 7)
            {
                creature.Facing = (GridDirection)direction;
            }
        }
    }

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
        if (handlers.TryGetValue(CharmPersonMageSpell, out var handler))
        {
            handler();
        }
    }

    /// <summary>
    /// magic.pas:EffBreatheLightning (2680): a monster with the effect breathes a bolt of lightning (3 breaths, set at round 0) for its own
    /// maximum hit points in damage, a save (type 3) halving it; the breath ends the creature's actions.
    /// </summary>
    public void EffBreatheLightning(EffectCall call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        var shapes = Shapes ?? throw new InvalidOperationException("A lightning breath needs the arena's shapes.");
        var character = call.Creature;
        if (engine.Combat.RoundNumber == 0)
        {
            node = SetStrength(character, node, 3);
        }

        if (node.Strength == 0)
        {
            return;
        }

        State.ElementMask = 0x24;
        if (!Select(LightningBoltSpell))
        {
            return;
        }

        engine.Messages.CreatureMessage(character, CombatMessageText.Breathes, true);
        FaceTarget(character);
        Show(MissileFlight.PlanAimed(19, 4, 50, character.X, character.Y, State.TargetX, State.TargetY));
        var damage = character.Character.HitPoints.Maximum;
        void Strike(byte slot)
        {
            if (CreatureOfSlot(slot) is { } creature)
            {
                engine.InflictNonWeaponDamage(creature, damage, 2, engine.Services.RollSavingThrow(creature, 3, 0));
            }
        }

        byte bounced = 0;
        shapes.LightningAttackAt(State.TargetX, State.TargetY, 0, InDungeon, ref bounced, Strike);
        var targetX = unchecked((byte)State.TargetX);
        var targetY = unchecked((byte)State.TargetY);
        var origin = State.CurrentCreature ?? character;
        shapes.LightningPath(
            ref targetX, ref targetY, unchecked((sbyte)origin.X), unchecked((sbyte)origin.Y), 10, 0, InDungeon, Strike,
            area => State.AreaSpellActive = area);
        State.TargetX = targetX;
        State.TargetY = targetY;
        SetStrength(character, node, (byte)(node.Strength - 1));
        CombatAi.EndActions(character);
    }

    /// <summary>
    /// magic.pas:EffDragonBreath (2710): the acid (90), death (100) and fire (104) breaths of a monster
    /// (<see cref="BreathAttacks"/>); 3 breaths, set at round 0.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2733-2738 read the cone's targets as characters and compare their side without a nil check; a nil target
    // (C# requires a skip) is left out.
    public void EffDragonBreath(EffectCall call)
    {
        if (call.Node is not { } node || !Breaths.TryGetValue(node.Id, out var breath))
        {
            return;
        }

        var character = call.Creature;
        if (engine.Combat.RoundNumber == 0)
        {
            node = SetStrength(character, node, breath.Uses);
        }

        if (node.Strength == 0)
        {
            return;
        }

        State.ElementMask = breath.ElementMask;
        if (BreathAttacks.Breathe(this, character, breath))
        {
            SetStrength(character, node, (byte)(node.Strength - 1));
        }
    }

    bool IBreathHost<RoundCreature>.Aim(RoundCreature breather, byte aimSpell) => Select(aimSpell);

    IReadOnlyList<RoundCreature> IBreathHost<RoundCreature>.Cone(RoundCreature breather, byte width, byte reach)
    {
        var shapes = Shapes ?? throw new InvalidOperationException("A dragon's breath needs the arena's shapes.");
        var slot = (byte)(Array.IndexOf(engine.Services.Creatures.ToArray(), breather) + 1);
        var slots = shapes.CollectConeTargets(
            slot, unchecked((byte)breather.X), unchecked((byte)breather.Y), unchecked((byte)State.TargetX),
            unchecked((byte)State.TargetY), width, reach);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        return State.SpellTargets.OfType<RoundCreature>().ToList();
    }

    bool IBreathHost<RoundCreature>.IsOwnSide(RoundCreature breather, RoundCreature target) =>
        target.Character.Combat.Side != CharacterRules.EnemyTeam(breather.Character);

    void IBreathHost<RoundCreature>.Announce(RoundCreature breather, string text, RoundCreature first)
    {
        engine.Messages.CreatureMessage(breather, text, true);
        FaceTarget(breather);
        Show(MissileFlight.PlanAimed(18, 1, 30, breather.X, breather.Y, first.X, first.Y));
    }

    void IBreathHost<RoundCreature>.Strike(RoundCreature breather, RoundCreature target, byte elementMask) =>
        engine.InflictNonWeaponDamage(target, breather.Character.HitPoints.Maximum, 2, engine.Services.RollSavingThrow(target, 3, 0));

    void IBreathHost<RoundCreature>.EndActions(RoundCreature breather) => CombatAi.EndActions(breather);

    private static Effect SetStrength(RoundCreature creature, Effect node, byte strength)
    {
        var replacement = node.With(_w => { _w.Strength = strength; });
        EffectEngine.ReplaceNode(creature, node, replacement);
        return replacement;
    }
}
