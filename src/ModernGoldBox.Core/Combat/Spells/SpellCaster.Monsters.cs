using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Spells;

// magic.pas (DKK line numbers): the breaths of the monsters, the same code in both games: EffBreatheLightning (2680) and the cone
// breaths (decision MG-14), from each game's table.
// magic.pas:2696 and 2760 draw the breather's panel before the breath. A breath comes on the breather's own turn, so the screen's panel
// for that turn is already up.
public abstract partial class SpellCaster<TCreature> : IBreathHost<TCreature>
{
    private const byte BreathBoltEffect = 85;
    private const byte LightningBoltSpell = 51;

    /// <summary>spellServices.selectTargets(spell, 1, selected): picks the monster's targets for a spell (filling the spell's targets and the aimed cell); true when it did.</summary>
    public Func<byte, bool>? SelectTargets { get; set; }

    /// <summary>The game's cone breaths, by effect.</summary>
    protected abstract IReadOnlyDictionary<byte, BreathAttack> Breaths { get; }

    /// <summary>Whether a cone breath's count is filled up again in a later round; only round 0 does it unless a game says more.</summary>
    protected virtual bool RefillsBreaths(Effect node) => false;

    /// <summary>The breaths a cone breath's count is filled with.</summary>
    protected virtual byte BreathUses(Effect node, BreathAttack breath) => breath.Uses;

    /// <summary>A breath going out from the breather toward a cell, for the screen: a bolt of lightning, or a cone.</summary>
    protected virtual void ShowBreath(TCreature breather, int x, int y, bool bolt)
    {
    }

    /// <summary>Registers the lightning breath and the cone breaths of <see cref="Breaths"/>.</summary>
    protected void RegisterBreaths()
    {
        engine.Register(BreathBoltEffect, (_, call) => EffBreatheLightning(call));
        foreach (var effect in Breaths.Keys)
        {
            engine.Register(effect, (_, call) => EffDragonBreath(call));
        }
    }

    /// <summary>spellServices.selectTargets for a monster's attack; false when the fight gives no way to choose.</summary>
    protected bool Select(byte spell) => SelectTargets?.Invoke(spell) ?? false;

    /// <summary>
    /// DirTowardTarget (CoK) or DirectionToward (DKK) and SetCreatureFacing: a monster turns to the first of its targets (magic.pas:2425-2427
    /// CoK; 2668-2670, 2696-2697 and 2760-2761 DKK). Without a target the source reads cell (0, 0).
    /// </summary>
    protected void FaceTarget(TCreature creature)
    {
        // cbtmap.pas:SetCreatureFacing (450-452): a creature turning outside the view is scrolled to.
        engine.Messages.Focus(creature.X, creature.Y);
        creature.Facing = CombatGeometry.DirectionToward(creature.X, creature.Y, First?.X ?? 0, First?.Y ?? 0);
    }

    /// <summary>
    /// magic.pas:CastSpell (950-956 CoK, 1028-1036 DKK): in a fight the caster turns to the first direction, from north, that holds the
    /// cell aimed at.
    /// </summary>
    private void FaceAim()
    {
        var from = new GridPoint(Caster.X, Caster.Y);
        var aim = new GridPoint(State.TargetX, State.TargetY);
        engine.Messages.Focus(from.X, from.Y);
        for (var direction = GridDirection.North; direction <= GridDirection.NorthWest; direction++)
        {
            // SOURCE DEFECT (C# requirement): the source counts on past the eight directions; off the arena none holds, and the
            // facing is left as it was.
            if (GridDirectionPolicy.IsToward(from, aim, direction))
            {
                Caster.Facing = direction;
                return;
            }
        }
    }

    /// <summary>
    /// magic.pas:EffBreatheLightning (2680): a monster with the effect breathes a bolt of lightning (3 breaths, set at round 0) for its own
    /// maximum hit points in damage, a save (type 3) halving it; the breath ends the creature's actions.
    /// </summary>
    public void EffBreatheLightning(EffectCall<TCreature> call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        var shapes = Shapes ?? throw new InvalidOperationException("A lightning breath needs the arena's shapes.");
        var breather = call.Creature;
        if (engine.RoundNumber == 0)
        {
            node = SetBreaths(breather, node, 3);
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

        engine.Messages.CreatureMessage(breather, SpellTexts.Breathes, true);
        FaceTarget(breather);
        ShowBreath(breather, State.TargetX, State.TargetY, true);
        var damage = breather.MaximumHitPoints;
        void Strike(byte slot)
        {
            if (CreatureOfSlot(slot) is { } creature)
            {
                engine.InflictNonWeaponDamage(creature, damage, 2, engine.Host.RollSavingThrow(creature, 3, 0));
            }
        }

        byte bounced = 0;
        shapes.LightningAttackAt(State.TargetX, State.TargetY, 0, InDungeon, ref bounced, Strike);
        var targetX = unchecked((byte)State.TargetX);
        var targetY = unchecked((byte)State.TargetY);
        var origin = State.CurrentCreature ?? breather;
        shapes.LightningPath(
            ref targetX, ref targetY, unchecked((sbyte)origin.X), unchecked((sbyte)origin.Y), 10, 0, InDungeon, Strike,
            area => State.AreaSpellActive = area);
        State.TargetX = targetX;
        State.TargetY = targetY;
        SetBreaths(breather, node, (byte)(node.Strength - 1));
        CombatAi<TCreature>.EndActions(breather);
    }

    /// <summary>magic.pas:EffDragonBreath (2710): a cone breath of the game's table (<see cref="BreathAttacks"/>).</summary>
    // SOURCE DEFECT: magic.pas:2733-2738 read the cone's targets as characters and compare their side without a nil check; a nil target
    // (C# requires a skip) is left out.
    public void EffDragonBreath(EffectCall<TCreature> call)
    {
        if (call.Node is not { } node || !Breaths.TryGetValue(node.Id, out var breath))
        {
            return;
        }

        var breather = call.Creature;
        if (engine.RoundNumber == 0 || RefillsBreaths(node))
        {
            node = SetBreaths(breather, node, BreathUses(node, breath));
        }

        if (node.Strength == 0)
        {
            return;
        }

        State.ElementMask = breath.ElementMask;
        if (BreathAttacks.Breathe(this, breather, breath))
        {
            SetBreaths(breather, node, (byte)(node.Strength - 1));
        }
    }

    bool IBreathHost<TCreature>.Aim(TCreature breather, byte aimSpell) => Select(aimSpell);

    IReadOnlyList<TCreature> IBreathHost<TCreature>.Cone(TCreature breather, byte width, byte reach)
    {
        var shapes = Shapes ?? throw new InvalidOperationException("A dragon's breath needs the arena's shapes.");
        var slot = (byte)(AllCreatures.TakeWhile(creature => !ReferenceEquals(creature, breather)).Count() + 1);
        var slots = shapes.CollectConeTargets(
            slot, unchecked((byte)breather.X), unchecked((byte)breather.Y), unchecked((byte)State.TargetX),
            unchecked((byte)State.TargetY), width, reach);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        return State.SpellTargets.OfType<TCreature>().ToList();
    }

    bool IBreathHost<TCreature>.IsOwnSide(TCreature breather, TCreature target) => target.Side == breather.Side;

    void IBreathHost<TCreature>.Announce(TCreature breather, string text, TCreature first)
    {
        engine.Messages.CreatureMessage(breather, text, true);
        FaceTarget(breather);
        ShowBreath(breather, first.X, first.Y, false);
    }

    void IBreathHost<TCreature>.Strike(TCreature breather, TCreature target, byte elementMask) =>
        engine.InflictNonWeaponDamage(target, breather.MaximumHitPoints, 2, engine.Host.RollSavingThrow(target, 3, 0));

    void IBreathHost<TCreature>.EndActions(TCreature breather) => CombatAi<TCreature>.EndActions(breather);

    private static Effect SetBreaths(TCreature creature, Effect node, byte strength)
    {
        var replacement = node.With(edit => edit.Strength = strength);
        EffectEngine<TCreature>.ReplaceNode(creature, node, replacement);
        return replacement;
    }
}
