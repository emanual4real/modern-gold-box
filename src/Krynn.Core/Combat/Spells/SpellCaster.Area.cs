using Krynn.Core.Combat.Effects;
using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Spells;

// magic.pas (DKK line numbers): the area and summoning spells: the clouds, Snake Charm, Sticks to Snakes, Spiritual Hammer, Dimension
// Door, Knock, and the stoning spells.
// Unimplemented: the message "no longer stone", the view scroll (CbtMap.ScrollView), the redraw of the
// cell a teleporting caster leaves (CbtMap.UpdateCombatMapTile) and the Camping branch of Stone to Flesh, which is empty in the source.
public abstract partial class SpellCaster<TCreature>
{
    /// <summary>The fight's arena, clouds and downed bodies.</summary>
    protected abstract ICombatField<TCreature> Field { get; }

    /// <summary>Stone to Flesh: in play with 1 hit point.</summary>
    protected abstract void ReturnFromStone(TCreature target);

    private const byte Snakes = 3;
    private const byte SnakeType = 0x10;
    private const byte SnakeCharmed = 51;
    private const byte SpiritualHammer = 23;
    private const byte StinkingCloudSpell = 34;
    private const byte Stoned = 7;

    // gdconsts.pas:1624: patchDir, the order a cloud covers its cells in (a direction by index 1..9).
    private static readonly int[] PatchDir = [8, 2, 3, 4, 5, 6, 7, 0, 1];
    protected static readonly int[] StepX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    protected static readonly int[] StepY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>The map rules (cell terrain under a cloud or a body, the placement of a creature); set with the fight.</summary>
    public CombatMap<TCreature>? Map { get; set; }

    /// <summary>FxEngine.ConsiderTerrainEffects(creature, 1): what a cloud does to a creature standing in it; set with the fight.</summary>
    public Action<TCreature>? ConsiderTerrainEffects { get; set; }

    private void RegisterArea()
    {
        Register(27, SpellSnakeCharm);
        Register(28, SpellSpiritualHammer);
        Register(31, SpellKnock);
        foreach (var spell in new byte[] { 34, 91 })
        {
            Register(spell, SpellStinkingCloud);
        }

        Register(66, SpellStoneToFlesh);
        Register(70, SpellSticksToSnakes);
        Register(72, SpellFleshToStone);
        Register(83, SpellDimensionDoor);
    }

    /// <summary>
    /// magic.pas:SpellSnakeCharm (1390-1407, CoK): snakes, on either side and at any distance, are charmed in the creature order while
    /// their hit points fit in the caster's; one that does not fit is passed over.
    /// </summary>
    // DECIDED (user, 2026-12-21): both games use CoK's spell; DKK's handler (magic.pas:1596-1598, DKK) is empty.
    public void SpellSnakeCharm()
    {
        int budget = Caster.Character.CurrentHitPoints;
        State.SpellTargets.Clear();
        foreach (var creature in AllCreatures)
        {
            var points = creature.Character.CurrentHitPoints;
            if ((creature.TypeFlags & SnakeType) != 0 && creature.Character.InPlay
                && EffectEngine<TCreature>.Find(creature, SnakeCharmed) is null && budget >= points)
            {
                budget -= points;
                State.SpellTargets.Add(creature);
            }
        }

        ResolveCurrent(0, SpellTexts.CharmedText);
    }

    /// <summary>magic.pas:SpellKnock.</summary>
    public void SpellKnock() => ResolveCurrent();

    /// <summary>magic.pas:SpellSpiritualHammer: gives the targets the effect, then runs the Spiritual Hammer handler for the first.</summary>
    public void SpellSpiritualHammer()
    {
        ResolveSpell(State.CurrentSpellIndex, 0, true, 0, 0);
        if (First is { } target)
        {
            engine.CallHandler(SpiritualHammer, target, null, false);
        }
    }

    /// <summary>
    /// magic.pas:SpellSticksToSnakes: the first target below level 6 is given the snakes (strength the caster level) and the effect's handler
    /// runs; a higher one smashes them flat.
    /// </summary>
    public void SpellSticksToSnakes()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.HighestLevel >= 6)
        {
            engine.Messages.CreatureMessage(target, SpellTexts.SmashesFlat, true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, Level, false, 0, 0x08);
        if (EffectEngine<TCreature>.Find(target, Snakes) is { } node)
        {
            engine.CallHandler(Snakes, target, node, false);
        }
    }

    /// <summary>
    /// magic.pas:SpellStinkingCloud (spells 34 and 91): lays a cloud of 4 cells (Stinking Cloud) or 9 (Cloudkill) around the aimed cell,
    /// lasting a round per caster level, covering the cells that can be entered, and catches the creatures in it (each once).
    /// </summary>
    public void SpellStinkingCloud()
    {
        var shapes = Shapes ?? throw new InvalidOperationException("A cloud needs the arena's shapes.");
        var map = Map ?? throw new InvalidOperationException("A cloud needs the combat map.");
        var arena = Field.Arena;
        var candidates = new byte[10];
        var level = Level;
        var count = State.CurrentSpellIndex == StinkingCloudSpell ? 4 : 9;
        var terrain = State.CurrentSpellIndex == StinkingCloudSpell
            ? arena.Policy.SpecialTerrains.StinkingCloud
            : arena.Policy.SpecialTerrains.Cloudkill!.Value;
        var cloud = new SpellCloud<TCreature>(State.TargetX, State.TargetY, count, level) { Caster = Caster, Terrain = terrain };
        for (var index = 1; index <= count; index++)
        {
            var (cellX, cellY) = (cloud.Cell(index - 1).X, cloud.Cell(index - 1).Y);
            if (cellX is >= 0 and <= 49 && cellY is >= 0 and <= 24)
            {
                var (neighbor, _) = shapes.Contents(cellX, cellY);
                for (var scan = 1; scan < index; scan++)
                {
                    if (candidates[scan] == neighbor)
                    {
                        neighbor = 0;
                    }
                }

                candidates[index] = neighbor;
                var cell = map.ResolveTerrain(cellX, cellY);
                cloud.Covered[index - 1] = cell > 0 && arena.Policy.GetTerrain(cell).MovementCost < CombatTerrain.Impassable;
                cloud.Under[index - 1] = cell;
                if (cloud.Covered[index - 1])
                {
                    arena.SetTerrain(cellX, cellY, terrain);
                }
            }
        }

        Field.Clouds.Insert(0, cloud);
        // DECIDED (user, 2026-12-24, MG-5): CoK's "Creates a noxious cloud" line and its pause (magic.pas:1504-1507, CoK)
        // are shown here too; DKK (magic.pas:SpellStinkingCloud) prints nothing.
        engine.Messages.CreatureMessage(Caster, SpellTexts.CreatesNoxiousCloud, true);
        for (var index = 1; index <= count; index++)
        {
            if (candidates[index] > 0 && CreatureOfSlot(candidates[index]) is { } creature)
            {
                ConsiderTerrainEffects?.Invoke(creature);
            }
        }
    }

    /// <summary>
    /// magic.pas:SpellDimensionDoor: the caster is put on the aimed cell (a cell that cannot hold it leaves its icon size 0, as the source
    /// ignores the answer).
    /// </summary>
    public void SpellDimensionDoor()
    {
        var map = Map ?? throw new InvalidOperationException("Dimension Door needs the combat map.");
        _ = map.IsValidCreatureLoc(Caster, State.TargetX, State.TargetY, false);
        engine.Messages.CreatureMessage(Caster, SpellTexts.Teleports, true);
    }

    /// <summary>
    /// magic.pas:SpellFleshToStone: the first target is turned to stone unless it saves (type 4) or an effect cancels the spell.
    /// </summary>
    public void SpellFleshToStone()
    {
        if (First is not { } target)
        {
            return;
        }

        State.ElementMask = 0x40;
        State.CurrentDamage = 255;
        engine.Trigger(EffectAdded, target);
        if (State.CurrentDamage != 0 && !engine.Host.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Stoned, SpellTexts.TurnedToStone);
        }
    }

    /// <summary>
    /// magic.pas:SpellStoneToFlesh: a stoned first target comes back okay at 1 hit point, and in a fight its record leaves the downed and
    /// its cell gets back the terrain it covered; the spell's effect (if it has one) is then resolved on the targets whatever happened.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas searches the downed for the target in a loop that never ends when it is not there; with
    // no record the cell is left as it is here.
    // DECIDED (user, 2026-12-23, Keep; CM-D4): the saved terrain is written back even when a cloud has since covered the cell, which may clear the
    // cloud there (magic.pas SpellStoneToFlesh). Not reproduced; the port matches the source.
    public void SpellStoneToFlesh()
    {
        if (First is { } target && target.Character.Status == CreatureStatus.Stoned)
        {
            target.Character.Status = CreatureStatus.Okay;
            ReturnFromStone(target);
            if (Field.InCombat)
            {
                var downed = Field.Downed;
                var at = downed.FindIndex(body => ReferenceEquals(body.Creature, target));
                if (at >= 0)
                {
                    Field.Arena.SetTerrain(downed[at].X, downed[at].Y, downed[at].Terrain);
                    downed.RemoveAt(at);
                }

                _ = Map?.IsValidCreatureLoc(target, target.X, target.Y, true);
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0);
    }

    /// <summary>
    /// magic.pas:CloudDispelled (the nested function of SpellDispelMagic, 1775-): whether a cloud cast at <paramref name="value"/> is
    /// dispelled by a caster of level <paramref name="roll"/>: a d100 against <see cref="DispelMagicRules.Chance"/>, which fixes the
    /// source's odds for a caster below the cloud's level.
    /// </summary>
    public bool CloudDispelled(byte roll, byte value)
    {
        State.SpellBudget = DispelMagicRules.Chance(roll, value);
        return engine.Roll(1, 100) <= State.SpellBudget;
    }
}
