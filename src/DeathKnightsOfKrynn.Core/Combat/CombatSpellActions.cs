using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>Where an aim landed (cbtacts.pas:TAimResult): the creature, if any, and the cell.</summary>
public readonly record struct AimResult(RoundCreature? Target, int X, int Y);

/// <summary>
/// cbtacts.pas (DKK): casting a spell in combat. SelectSpellTarget (995), SelectCombatTargets (1053), CastSpellCombat (1187),
/// CheckAttackAlly (1382) and AimAreaSpell (2063).
/// </summary>
/// <param name="engine">The effect engine (the spell targets, the aimed cell, the caster).</param>
/// <param name="caster">The spell handlers and CastSpell.</param>
/// <param name="rating">How the computer judges targets.</param>
/// <param name="finder">Finds targets and runs the aim.</param>
/// <param name="shapes">The creatures around a cell.</param>
/// <param name="random">The random numbers.</param>
// Unimplemented: the messages ("Camp Only Spell", "Begins Casting", "Already been targeted", "Cannot target yourself"), the arena redraws and
// the combat interface of a manual cast, and the table of effect-on-cell-redraw (CbtMap.RedrawArenaCell).
public sealed class CombatSpellActions(
    EffectEngine engine, SpellCaster caster, SpellRating rating, TargetFinder finder, SpellShapes shapes, IRandom random)
{
    private const byte FaerieFire = 79;
    private const byte HoldCleric = 23;
    private const byte HoldMage = 49;
    private const byte DimensionDoor = 83;
    private const byte Fireball = 47;
    private const byte DelayBlastFireball = 108;

    // gdconsts.pas:250 areaHalfWidths [-3..3, 0..2] and the 2 bytes after it (areaHalfWidthsTail), read as one run.
    private static readonly sbyte[] AreaHalfWidths =
        [0, -3, -3, 1, -3, 1, 2, 1, 2, 3, 1, 2, 3, 1, 2, 3, -3, 1, 2, -3, -3, 1, 0];

    private readonly DiceRoller dice = new(random);

    /// <summary>The player's aim: ViewChar's aim menu (CbtActs.CombatAimMenu); null when it is abandoned. Ground is whether an empty cell may be chosen.</summary>
    public Func<byte, bool, AimResult?>? ManualAim { get; set; }

    /// <summary>cbtacts.pas:FindCureTarget (1001-1047, CoK): who the computer's Cure Light Wounds goes to; null for no one.</summary>
    public Func<RoundCreature, RoundCreature?>? CureTarget { get; set; }

    /// <summary>ViewChar.SpellMenu: the spell the player picks, 0 for none.</summary>
    public Func<byte>? ChooseSpell { get; set; }

    /// <summary>The "abort the spell" question of a failed aim (see <see cref="SpellCaster.CastSpell"/>).</summary>
    public Func<bool>? ConfirmAbort { get; set; }

    /// <summary>MenuCore.YesNoMenu(attackAllyPrompt): whether the player wants to attack an ally.</summary>
    public Func<bool>? ConfirmAttackAlly { get; set; }

    /// <summary>The combat loop's DelayTurn: moves the caster later in the round.</summary>
    public Action<RoundCreature>? DelayTurn { get; set; }

    /// <summary>How the computer judges targets (cbtacts.pas:RateSpell).</summary>
    public SpellRating Rating => rating;

    private RoundCreature Current => engine.State.CurrentCreature ?? throw new InvalidOperationException("No creature is acting.");

    private RoundCreature? CreatureOfSlot(byte slot) => engine.Services.Creatures.ElementAtOrDefault(slot - 1);

    private byte SpellRange(byte spell) =>
        SpellRules.CalcSpellRange(spell, engine.Services.CasterLevel(spell), engine.State.UsingItem);

    /// <summary>
    /// cbtacts.pas:SelectSpellTarget: a player aims through the aim menu (a spell other than Dimension Door may pick a creature); the
    /// computer picks the nearest suitable creature, or for an area spell the best cell. Sets the aimed cell; null when none is chosen.
    /// </summary>
    public AimResult? SelectSpellTarget(byte spellId, bool aiControlled, bool groundOk)
    {
        var current = Current;
        AimResult? found;
        if (!aiControlled)
        {
            found = ManualAim?.Invoke(spellId, groundOk);
            current.Target = found?.Target;
        }
        // DECIDED (user, 2026-12-24, CB-8f): the computer's Cure Light Wounds goes where CoK's FindCureTarget says, in both games.
        else if (spellId == ComputerSpells.CureLight && CureTarget is not null)
        {
            found = CureTarget(current) is { } hurt ? new AimResult(hurt, hurt.X, hurt.Y) : null;
            current.Target = found?.Target;
        }
        else if (!groundOk || (SpellTable.Get(spellId) ?? default).Targeting == 8)
        {
            found = rating.PickSpellTarget(current, spellId) is { } target ? new AimResult(target, target.X, target.Y) : null;
        }
        else
        {
            found = AimAreaSpell(spellId);
        }

        if (found is { } result)
        {
            engine.State.TargetX = unchecked((byte)result.X);
            engine.State.TargetY = unchecked((byte)result.Y);
        }

        return found;
    }

    /// <summary>
    /// cbtacts.pas:SelectCombatTargets: chooses the targets of a spell by its targeting kind (its low four bits): 0 the caster, 5 up to
    /// a pool of creatures (Faerie Fire by the caster level and the icon sizes, the others 2d4 against the levels), 8 to 14 an area
    /// round the aimed cell, 15 the one creature aimed at or else an area, and the rest 1 to 4 creatures picked one at a time. Fills the
    /// spell's targets and the aimed cell; false when none was chosen.
    /// </summary>
    public bool SelectCombatTargets(byte spellId, bool aiMode)
    {
        var state = engine.State;
        var current = Current;
        var targeting = (SpellTable.Get(spellId) ?? default).Targeting;
        var outcome = true;
        state.SpellTargets.Clear();
        state.OverBudgetPick = null;
        state.AreaSpellActive = 0;
        state.TargetX = unchecked((byte)current.X);
        state.TargetY = unchecked((byte)current.Y);
        switch (targeting & 0x0F)
        {
            case 0:
                state.SpellTargets.Add(current);
                break;
            case 5:
                SelectPool(spellId, aiMode);
                break;
            case >= 8 and <= 14:
                if (SelectSpellTarget(spellId, aiMode, true) is not null)
                {
                    AddCreaturesNear(targeting & 0x07);
                    state.AreaSpellActive = 1;
                }
                else
                {
                    outcome = false;
                }

                break;
            case 15:
                if (SelectSpellTarget(spellId, aiMode, false) is not null)
                {
                    if (current.Target is { } aimed)
                    {
                        state.SpellTargets.Add(aimed);
                    }
                    else
                    {
                        AddCreaturesNear(targeting >> 4);
                        state.AreaSpellActive = 1;
                    }
                }
                else
                {
                    outcome = false;
                }

                break;
            default:
                outcome = SelectOneByOne(spellId, aiMode, (targeting & 0x03) + 1);
                break;
        }

        return outcome;
    }

    private void AddCreaturesNear(int range)
    {
        foreach (var slot in shapes.CreaturesNear(engine.State.TargetX, engine.State.TargetY, range))
        {
            engine.State.SpellTargets.Add(CreatureOfSlot(slot));
        }
    }

    // SOURCE DEFECT (C# requirement): cbtacts.pas:1086-1103 read the picked creature without a nil check; a manual aim of an empty cell
    // (nil) ends the loop here.
    private void SelectPool(byte spellId, bool aiMode)
    {
        var state = engine.State;
        byte cost = 0;
        var threshold = spellId == FaerieFire ? engine.Services.CasterLevel(FaerieFire) : engine.Roll(2, 4);
        var done = false;
        do
        {
            if (SelectSpellTarget(spellId, aiMode, false) is { Target: { } target })
            {
                if (!state.SpellTargets.Contains(target))
                {
                    state.SpellTargets.Add(target);
                    state.TargetX = unchecked((byte)target.X);
                    state.TargetY = unchecked((byte)target.Y);
                    unchecked
                    {
                        cost += spellId != FaerieFire
                            ? target.Character.Progression.HighestLevel switch { 0 or 1 => (byte)1, 2 => (byte)2, 3 => (byte)4, _ => (byte)8 }
                            : target.IconSize switch { 1 => (byte)1, 2 or 3 => (byte)2, 4 => (byte)4, _ => (byte)0 };
                    }

                    if (state.SpellTargets.Count > 1 && cost > threshold)
                    {
                        state.OverBudgetPick = target;
                        done = true;
                    }
                }
                else if (aiMode)
                {
                    threshold = unchecked((byte)(threshold - 1));
                }
            }
            else
            {
                done = true;
            }
        }
        while (!done && threshold != 0);
    }

    private bool SelectOneByOne(byte spellId, bool aiMode, int total)
    {
        var state = engine.State;
        var current = Current;
        while (total > 0)
        {
            if (SelectSpellTarget(spellId, aiMode, false) is { Target: { } target })
            {
                var duplicate = state.SpellTargets.Contains(target)
                    || (spellId is HoldCleric or HoldMage && ReferenceEquals(target, current));
                if (!duplicate)
                {
                    state.SpellTargets.Add(target);
                    total--;
                    state.TargetX = unchecked((byte)target.X);
                    state.TargetY = unchecked((byte)target.Y);
                }
                else if (aiMode)
                {
                    total--;
                }
            }
            else
            {
                total = 0;
            }
        }

        if (state.SpellTargets.Count == 0)
        {
            return false;
        }

        var last = state.SpellTargets[^1]!;
        state.TargetX = unchecked((byte)last.X);
        state.TargetY = unchecked((byte)last.Y);
        return true;
    }

    /// <summary>
    /// cbtacts.pas:CastSpellCombat: casts a spell in combat (a player picks when <paramref name="spellId"/> is 0, and a camp-only spell
    /// is refused). A spell with casting time under 3 is cast at once and ends the caster's actions; a longer one is begun: the spell is
    /// noted, the initiative drops by a third of the casting time (to 1 at least) and the caster takes a later place in the round's
    /// order. True when a spell was cast or begun.
    /// </summary>
    // PORT DEFECT: cbtacts.pas:1187-1245 draw the combat interface and print "Camp Only Spell" and "Begins Casting"; only the rules are ported.
    public bool CastSpellCombat(byte spellId, bool aiMode)
    {
        var current = Current;
        var kind = spellId;
        if (kind == 0)
        {
            kind = ChooseSpell?.Invoke() ?? 0;
        }

        if (kind > 0 && (SpellTable.Get(kind) ?? default).CombatOk == 0)
        {
            kind = 0;
        }

        if (kind == 0)
        {
            return false;
        }

        var remainder = (byte)((SpellTable.Get(kind) ?? default).CastingTime / 3);
        if (remainder == 0)
        {
            caster.CastSpell(
                kind, true, aiMode, () => SelectCombatTargets(kind, aiMode), () => ConfirmAbort?.Invoke() ?? false,
                () => CharacterRules.RemoveSpell(current.Character, kind), () => false);
            return CombatAi.EndActions(current);
        }

        current.SpellCast = kind;
        current.Initiative = current.Initiative > remainder ? (sbyte)(current.Initiative - remainder) : (sbyte)1;
        DelayTurn?.Invoke(current);
        return true;
    }

    /// <summary>
    /// cbtacts.pas:CheckAttackAlly: attacking a creature of the other side, or any attack by a quick-fight creature, is allowed; an attack on
    /// an ally asks the player, and a yes records that the party attacked an ally.
    /// </summary>
    public bool CheckAttackAlly(RoundCreature attacker, RoundCreature defender)
    {
        if (CharacterRules.EnemyTeam(defender.Character) == attacker.Character.Combat.Side || attacker.Character.Combat.QuickFight != 0)
        {
            return true;
        }

        if (!(ConfirmAttackAlly?.Invoke() ?? false))
        {
            return false;
        }

        engine.Combat.AttackedAlly = true;
        return true;
    }

    /// <summary>
    /// cbtacts.pas:AimAreaSpell: for the computer, scores each cell an area spell could be centered on by the targets its area would
    /// cover and aims at the best one the caster reaches along a clear line, a tie taken one time in four. A fireball's radius shrinks by
    /// one outside the dungeon. Null when no cell scores above 0.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:2138-2139 read areaHalfWidths[y, baseRange] with a baseRange above 2, which runs into the next rows of the
    // table (and, past it, its 2 tail bytes); read as one run here, with 0 beyond that and for a row outside -3..3 (C# requirement).
    // SOURCE DEFECT: cbtacts.pas:2159 keeps a cell only when its row is under 24, not 24 or less as the arena's last row allows.
    public AimResult? AimAreaSpell(byte spellId)
    {
        var current = Current;
        var row = SpellTable.Get(spellId) ?? default;
        var team = row.Hostile == 0 ? (byte)current.Character.Combat.Side : (byte)CharacterRules.EnemyTeam(current.Character);
        var baseRange = unchecked((byte)(row.Targeting - 8));
        if (spellId is Fireball or DelayBlastFireball && !caster.InDungeon)
        {
            baseRange = unchecked((byte)(baseRange - 1));
        }

        RoundCreature? center = null;
        var outerRange = unchecked((byte)(SpellRange(spellId) + baseRange));
        if (outerRange > 9)
        {
            outerRange = 9;
            center = current.Target;
        }

        var innerRange = unchecked((byte)(outerRange - baseRange));
        center ??= current;
        int baseX = unchecked((sbyte)center.X);
        int baseY = unchecked((sbyte)center.Y);
        var grid = new sbyte[19, 19];
        foreach (var candidate in engine.Services.Creatures)
        {
            var candidateX = unchecked((sbyte)candidate.X);
            var candidateY = unchecked((sbyte)candidate.Y);
            if (!candidate.Character.Enabled || candidateX < baseX - outerRange || candidateX > baseX + outerRange
                || candidateY < baseY - outerRange || candidateY > baseY + outerRange)
            {
                continue;
            }

            var rank = rating.RateSpellTarget(candidate, spellId, team);
            var minY = -baseRange;
            var maxY = (int)baseRange;
            if (minY + candidateY < baseY - innerRange)
            {
                minY = baseY - innerRange - candidateY;
            }

            if (maxY + candidateY > baseY + innerRange)
            {
                maxY = baseY + innerRange - candidateY;
            }

            for (var y = minY; y <= maxY; y++)
            {
                var half = HalfWidth(y, baseRange);
                var minX = Math.Max(candidateX - half, baseX - innerRange);
                var maxX = Math.Min(candidateX + half, baseX + innerRange);
                for (var x = minX; x <= maxX; x++)
                {
                    grid[x - baseX + 9, y + candidateY - baseY + 9] = unchecked((sbyte)(grid[x - baseX + 9, y + candidateY - baseY + 9] + rank));
                }
            }
        }

        var selectorX = unchecked((sbyte)current.X);
        var selectorY = unchecked((sbyte)current.Y);
        sbyte best = 0;
        int bestDx = 0;
        int bestDy = 0;
        for (var x = -innerRange; x <= innerRange; x++)
        {
            for (var y = -innerRange; y <= innerRange; y++)
            {
                var score = grid[x + 9, y + 9];
                if (score > best || (score == best && score > 0 && CharacterRules.PercentileRoll(25, random)))
                {
                    var range = SpellRange(spellId);
                    if (baseX + x is >= 0 and <= 49 && baseY + y is >= 0 and < 24
                        && Reaches(new GridPoint(baseX + x, baseY + y), new GridPoint(selectorX, selectorY), range))
                    {
                        bestDx = x;
                        bestDy = y;
                        best = score;
                    }
                }
            }
        }

        return best > 0 ? new AimResult(null, unchecked((byte)(bestDx + baseX)), unchecked((byte)(bestDy + baseY))) : null;
    }

    private static int HalfWidth(int y, int baseRange)
    {
        var index = (y + 3) * 3 + baseRange;
        return y is < -3 or > 3 || index < 0 || index >= AreaHalfWidths.Length ? 0 : AreaHalfWidths[index];
    }

    private bool Reaches(GridPoint from, GridPoint to, byte range)
    {
        var arena = engine.Combat.Arena;
        return GridLineWalker.Walk(
            from, to, range, arena.Terrain(from.X, from.Y).Clearance,
            point => point.X is < 0 or >= CombatArena.Width || point.Y is < 0 or >= CombatArena.Height
                ? null
                : arena.Terrain(point.X, point.Y).Blocking).Reached;
    }
}
