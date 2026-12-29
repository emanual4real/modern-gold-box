using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat.Spells;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Magic;

/// <summary>OVL22.PAS: the spells along a line, Lightning Bolt and the monsters' beam.</summary>
public sealed partial class PoolSpellCaster
{
    private const byte Electricity = 0x0C;
    private const byte SaveAgainstSpell = 4;
    private const byte HalfOnSave = 2;

    private void CastLightningBolt()
    {
        var damage = effects.Roll(Level, 6);
        Strike(State.TargetX, State.TargetY, damage);
        Beam(8, damage, true);
    }

    private void CastMonsterBeam()
    {
        Strike(State.TargetX, State.TargetY, (byte)(effects.Roll(1, 6) + 20));
        Beam(3, 20, false);
    }

    // DamageTargetInCell: true when a wall stands on the cell.
    private bool Strike(int x, int y, byte damage)
    {
        var (slot, terrain) = LineShapes.Contents(x, y);
        var blocked = terrain > 0 && Cost(terrain) == CombatTerrain.Impassable;
        if (CreatureOfSlot(slot) is { } target && slot > 0)
        {
            State.ElementMask = Electricity;
            effects.InflictNonWeaponDamage(
                target, damage, HalfOnSave, effects.Host.RollSavingThrow(target, SaveAgainstSpell, 0));
            State.ElementMask = 0;
        }

        return blocked;
    }

    // CastLineBeam: from the aimed cell on, away from the caster, turning at each wall; range in squares, walked in
    // halves. A first wall within four squares of the caster lengthens the walk when <paramref name="rebounds"/>.
    // SOURCE DEFECT: OVL22.PAS, CastLineBeam: what is left loses the whole distance walked on the line at every stop,
    // not only the part since the last one.
    private void Beam(int range, byte damage, bool rebounds)
    {
        var (casterX, casterY) = (Caster.X, Caster.Y);
        int aimX = State.TargetX, aimY = State.TargetY;
        if (casterX == aimX && casterY == aimY)
        {
            return;
        }

        State.AreaSpellActive = 1;
        var (previous, _) = LineShapes.Contents(aimX, aimY);
        var (occupant, terrain) = LineShapes.Contents(aimX, aimY);
        var sign = 1;
        var length = range * 2;
        while (length > 0)
        {
            var line = new GridPathStepper(
                new GridPoint(aimX, aimY),
                new GridPoint(aimX + (aimX - casterX) * sign * length, aimY + (aimY - casterY) * sign * length));
            bool blocked;
            do
            {
                var from = line.Current;
                if (line.Current != line.End)
                {
                    bool stepped;
                    do
                    {
                        stepped = line.Next();
                        (occupant, terrain) = LineShapes.Contents(line.Current.X, line.Current.Y);
                    }
                    while (stepped && (occupant == 0 || occupant == previous) && terrain != 0 && Cost(terrain) <= 1 &&
                        line.Distance < length);
                }

                previous = occupant;
                if (terrain == 0)
                {
                    length = 0;
                }

                // OVL22.PAS:1693: each stretch of the beam flies before it strikes.
                Flew?.Invoke(PoolMissile.Ray(19, 4, 50, from.X, from.Y, line.Current.X, line.Current.Y));
                blocked = Strike(line.Current.X, line.Current.Y, damage);
                if (blocked)
                {
                    (aimX, aimY) = (line.Current.X, line.Current.Y);
                    var back = new GridPathStepper(new GridPoint(aimX, aimY), new GridPoint(casterX, casterY));
                    while (back.Next())
                    {
                    }

                    if (rebounds && back.Distance <= 8)
                    {
                        line.Distance = unchecked((byte)(line.Distance + 8));
                    }

                    sign = -sign;
                    rebounds = false;
                    previous = 0;
                }

                length = line.Distance < length ? length - line.Distance : 0;
            }
            while (!blocked && length > 0);
        }

        State.AreaSpellActive = 0;
    }

    private ISpellShapes LineShapes => Shapes ?? throw new InvalidOperationException("A line spell needs the arena.");

    private byte Cost(byte terrain) => host.Field.Arena.Policy.GetTerrain(terrain).MovementCost;
}
