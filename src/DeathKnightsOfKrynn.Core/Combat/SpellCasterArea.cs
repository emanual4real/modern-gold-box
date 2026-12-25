using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the area and summoning spells: the clouds, Snake Charm, Sticks to Snakes, Spiritual Hammer, Dimension Door, Knock, and the
// stoning spells.
// Unimplemented: the message "no longer stone", the view scroll (CbtMap.ScrollView), the redraw of the
// cell a teleporting caster leaves (CbtMap.UpdateCombatMapTile) and the Camping branch of Stone to Flesh, which is empty in the source.
public sealed partial class SpellCaster
{
    private const byte Snakes = 3;
    private const byte SpiritualHammer = 23;
    private const byte StinkingCloudSpell = 34;
    private const byte CloudkillTerrain = 28;
    private const byte StinkingCloudTerrain = 29;
    private const byte Stoned = 7;

    // gdconsts.pas:1624: patchDir, the order a cloud covers its cells in (a direction by index 1..9).
    private static readonly int[] PatchDir = [8, 2, 3, 4, 5, 6, 7, 0, 1];
    private static readonly int[] StepX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly int[] StepY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>The map rules (cell terrain under a cloud or a body, the placement of a creature); set with the fight.</summary>
    public CombatMap? Map { get; set; }

    /// <summary>FxEngine.ConsiderTerrainEffects(creature, 1): what a cloud does to a creature standing in it; set with the fight.</summary>
    public Action<RoundCreature>? ConsiderTerrainEffects { get; set; }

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

    /// <summary>magic.pas:SpellSnakeCharm: does nothing.</summary>
    public static void SpellSnakeCharm()
    {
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

        if (target.Character.Progression.HighestLevel >= 6)
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.SmashesFlat, true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, Level, false, 0, 0x08);
        if (CharacterRules.HasEffect(target.Character, Snakes) is { } node)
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
        var arena = engine.Combat.Arena;
        var candidates = new byte[10];
        var level = Level;
        var count = State.CurrentSpellIndex == StinkingCloudSpell ? 4 : 9;
        var terrain = State.CurrentSpellIndex == StinkingCloudSpell ? StinkingCloudTerrain : CloudkillTerrain;
        var cloud = new SpellCloud(State.TargetX, State.TargetY, count, level) { Caster = Caster, Terrain = terrain };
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
                cloud.Covered[index - 1] = cell > 0 && CombatTerrainTable.Get(cell).MovementCost < 255;
                cloud.Under[index - 1] = cell;
                if (cloud.Covered[index - 1])
                {
                    arena.SetTerrain(cellX, cellY, terrain);
                }
            }
        }

        engine.Combat.Clouds.Insert(0, cloud);
        // DECIDED (user, 2026-12-24, MG-5): CoK's "Creates a noxious cloud" line and its pause (magic.pas:1504-1507, CoK)
        // are shown here too; DKK (magic.pas:SpellStinkingCloud) prints nothing.
        engine.Messages.CreatureMessage(Caster, CombatMessageText.CreatesNoxiousCloud, true);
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
        engine.Messages.CreatureMessage(Caster, CombatMessageText.Teleports, true);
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
        if (State.CurrentDamage != 0 && !engine.Services.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Stoned, CombatMessageText.TurnedToStone);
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
            target.Character.Enabled = true;
            target.Character.HitPoints.Current = 1;
            if (engine.Combat.InCombat)
            {
                var downed = engine.Combat.Downed;
                var at = downed.FindIndex(body => ReferenceEquals(body.Creature, target));
                if (at >= 0)
                {
                    engine.Combat.Arena.SetTerrain(downed[at].X, downed[at].Y, downed[at].Terrain);
                    downed.RemoveAt(at);
                }

                _ = Map?.IsValidCreatureLoc(target, target.X, target.Y, true);
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0);
    }

    /// <summary>
    /// magic.pas:CloudDispelled (the nested function of SpellDispelMagic, 1775-): whether a cloud cast at <paramref name="value"/> is
    /// dispelled by a caster of level <paramref name="roll"/>: a d100 against 50, plus 5 a level above and minus 2 a level below
    /// (the last spell's cost, GDVars.spellCost, is used for the level below).
    /// </summary>
    // SOURCE DEFECT: magic.pas:1778-1780 take the "below" case from GDVars.spellCost (what a spell last charged), not from the cloud's
    // level, so the chance depends on an earlier spell; it is kept in <see cref="EffectState.SpellCost"/>.
    public bool CloudDispelled(byte roll, byte value)
    {
        unchecked
        {
            State.SpellBudget = roll > value
                ? (byte)((roll - value) * 5 + 50)
                : roll < value
                    ? (byte)(50 - (State.SpellCost - roll) * 2)
                    : (byte)50;
        }

        return engine.Roll(1, 100) <= State.SpellBudget;
    }
}
