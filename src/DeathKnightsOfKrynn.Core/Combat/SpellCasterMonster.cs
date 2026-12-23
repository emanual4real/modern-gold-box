using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the effect handlers of monster attacks that cast spells: Stored Fireball (78), Gaze Charm (81), the lightning breath
// (85) and the dragon breaths (90 acid, 100 death, 104 fire).
// Unimplemented: CharHlp.CombatPrintCreatureInfo.
public sealed partial class SpellCaster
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
    /// magic.pas:EffDragonBreath (2710): the acid (90, a 1-ray cone 6 long), death (100, 1 ray 8 long) and fire (104, 3 rays 9 long)
    /// breaths of a monster. It breathes only when every creature in the cone is of the other side; each takes the monster's maximum hit
    /// points in damage, a save (type 3) halving it; 3 breaths, set at round 0.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2733-2738 read the cone's targets as characters and compare their side without a nil check; a nil target
    // (C# requires a skip) is left out of the comparison.
    public void EffDragonBreath(EffectCall call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        var shapes = Shapes ?? throw new InvalidOperationException("A dragon's breath needs the arena's shapes.");
        var character = call.Creature;
        if (engine.Combat.RoundNumber == 0)
        {
            node = SetStrength(character, node, 3);
        }

        if (node.Strength == 0)
        {
            return;
        }

        byte kind;
        byte range;
        string breathName;
        switch (node.Id)
        {
            case AcidBreathEffect: State.ElementMask = 0x30; kind = 1; range = 6; breathName = "acid"; break;
            case DeathBreathEffect: State.ElementMask = 0x60; kind = 1; range = 8; breathName = "death"; break;
            case FireBreathEffect: State.ElementMask = 0x21; kind = 3; range = 9; breathName = "fire"; break;
            default: return;
        }

        if (!Select(DragonBreathAimSpell))
        {
            return;
        }

        var slot = (byte)(Array.IndexOf(engine.Services.Creatures.ToArray(), character) + 1);
        var slots = shapes.CollectConeTargets(
            slot, unchecked((byte)character.X), unchecked((byte)character.Y), unchecked((byte)State.TargetX),
            unchecked((byte)State.TargetY), kind, range);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        var aimed = true;
        foreach (var target in State.SpellTargets)
        {
            if (target is not null && target.Character.Combat.Side != CharacterRules.EnemyTeam(character.Character))
            {
                aimed = false;
            }
        }

        if (State.SpellTargets.Count == 0 || !aimed)
        {
            return;
        }

        engine.Messages.CreatureMessage(character, CombatMessageText.Breathes + breathName, true);
        FaceTarget(character);
        if (State.SpellTargets[0] is { } first)
        {
            Show(MissileFlight.PlanAimed(18, 1, 30, character.X, character.Y, first.X, first.Y));
        }
        var damage = character.Character.HitPoints.Maximum;
        foreach (var target in State.SpellTargets.ToList())
        {
            if (target is not null)
            {
                engine.InflictNonWeaponDamage(target, damage, 2, engine.Services.RollSavingThrow(target, 3, 0));
            }
        }

        SetStrength(character, node, (byte)(node.Strength - 1));
        CombatAi.EndActions(character);
    }

    private static Effect SetStrength(RoundCreature creature, Effect node, byte strength)
    {
        var replacement = node.With(_w => { _w.Strength = strength; });
        EffectEngine.ReplaceNode(creature, node, replacement);
        return replacement;
    }
}
