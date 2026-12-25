using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// cbtacts.pas:1114-1248 SelectCombatTargets for the spell areas that take
/// creature picks one at a time: type 5 (weighted picks) and the separate
/// picks of every type not handled elsewhere ((area and 3) + 1 picks).
/// Type 0 (the caster), 8..14 (a ground cell) and 15 (one pick or a bare
/// cell) keep their own paths. The caller makes each pick
/// (SelectSpellTarget: the player's aim menu, or AcquireTarget for the
/// computer) and offers it here; a pick that fails is
/// <see cref="Cancel"/>.
/// </summary>
public sealed class CombatSpellTargetSelection
{
    private readonly List<CombatantState> picks = [];
    private readonly CombatantState caster;
    private readonly SpellId spell;
    private readonly bool computer;
    private readonly bool weighted;
    private byte remaining;
    private byte limit;
    private byte total;

    private CombatSpellTargetSelection(
        CombatantState caster,
        SpellId spell,
        bool computer,
        bool weighted,
        byte remaining,
        byte limit)
    {
        this.caster = caster;
        this.spell = spell;
        this.computer = computer;
        this.weighted = weighted;
        this.remaining = remaining;
        this.limit = limit;
    }

    /// <summary>The picks kept, in order (GDVars.spellTargets).</summary>
    public IReadOnlyList<CombatantState> Targets => picks;

    /// <summary>The loop has ended.</summary>
    public bool Complete { get; private set; }

    /// <summary>
    /// SelectCombatTargets' cast flag once complete: the separate picks
    /// cast only with at least one pick (line 1244); type 5 always casts
    /// (cast is set True at line 1124 and never cleared), even with no
    /// pick.
    /// </summary>
    public bool Cast => weighted || picks.Count > 0;

    /// <summary>
    /// The creature whose cell the cast aims at (GDVars.targetX/Y): the
    /// last pick, or the caster's own cell (line 1126) when nothing was
    /// picked.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: with no separate pick, line 1246 reads the cell of
    /// spellTargets[0], the entry before the first target; the cast is
    /// refused then, so the port keeps the caster's cell.
    /// </remarks>
    public CombatantState AimTarget => picks.Count > 0 ? picks[^1] : caster;

    /// <summary>Type 5's weight budget (limit) as it stands.</summary>
    public byte Limit => limit;

    /// <summary>Type 5's picked weight so far (total).</summary>
    public byte Total => total;

    /// <summary>The separate picks still owed (remaining).</summary>
    public byte Remaining => remaining;

    /// <summary>
    /// True when the spell's area (low nibble) makes SelectCombatTargets
    /// take picks one at a time: 5, or any type but 0, 8..14 and 15.
    /// </summary>
    public static bool UsesPicks(SpellDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return (definition.Area & 0x0F) is not (0 or >= 8);
    }

    /// <summary>
    /// The number of separate picks a spell takes, (area and 3) + 1, or
    /// null for type 5 and the types with their own paths.
    /// </summary>
    public static int? SeparatePickCount(SpellDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return UsesPicks(definition) && (definition.Area & 0x0F) != 5
            ? (definition.Area & 0x03) + 1
            : null;
    }

    /// <summary>
    /// Starts the selection. Type 5's budget is the caster level for spell
    /// 79 (lines 1141-1142, GetCasterLevel) and 2d4 otherwise (1144).
    /// </summary>
    /// <param name="casterLevel">GetCasterLevel(79) for the caster; read
    /// only for spell 79.</param>
    public static CombatSpellTargetSelection Begin(
        SpellDefinition definition,
        CombatantState caster,
        bool computer,
        IRandom random,
        int casterLevel = 0)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(random);
        caster.OverBudgetPick = null;
        if (!UsesPicks(definition))
        {
            throw new ArgumentException(
                "The spell's area does not take separate picks.",
                nameof(definition));
        }
        if ((definition.Area & 0x0F) == 5)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(casterLevel);
            var budget = definition.Id.ChampionsNumber == 79
                ? unchecked((byte)casterLevel)
                : (byte)(random.Next(1, 4) + random.Next(1, 4));
            return new(
                caster,
                definition.Id,
                computer,
                weighted: true,
                remaining: 0,
                limit: budget);
        }
        return new(
            caster,
            definition.Id,
            computer,
            weighted: false,
            remaining: (byte)((definition.Area & 0x03) + 1),
            limit: 0);
    }

    /// <summary>
    /// Offers one pick that SelectSpellTarget found.
    /// </summary>
    public CombatSpellPickResult Offer(CombatantState pick)
    {
        ArgumentNullException.ThrowIfNull(pick);
        if (Complete)
        {
            throw new InvalidOperationException(
                "The target selection is complete.");
        }
        return weighted ? OfferWeighted(pick) : OfferSeparate(pick);
    }

    /// <summary>
    /// SelectSpellTarget returned False (the player left the aim menu, or
    /// the computer found no target): type 5 stops (line 1178) and the
    /// separate picks end (remaining := 0, line 1240).
    /// </summary>
    public void Cancel()
    {
        remaining = 0;
        Complete = true;
    }

    /// <summary>Lines 1146-1179.</summary>
    private CombatSpellPickResult OfferWeighted(CombatantState pick)
    {
        var stop = false;
        CombatSpellPickResult result;
        if (!picks.Contains(pick))
        {
            picks.Add(pick);
            total = unchecked((byte)(total + Weight(pick)));
            // Lines 1170-1171: only a second or later pick can end it.
            if (picks.Count > 1 && total > limit)
            {
                stop = true;
                caster.OverBudgetPick = pick;
            }
            result = CombatSpellPickResult.Added;
        }
        else if (computer)
        {
            // Line 1173: a repeat costs the computer a point of budget.
            limit = unchecked((byte)(limit - 1));
            result = CombatSpellPickResult.Repeated;
        }
        else
        {
            result = CombatSpellPickResult.AlreadyTargeted;
        }
        // Line 1179: until stop or (limit = 0).
        Complete = stop || limit == 0;
        return result;
    }

    /// <summary>
    /// Lines 1158-1168: Faerie Fire (79) weighs a pick by its icon
    /// dimensions (1, 2 for 2 or 3, 4 for 4); other spells by the
    /// creature's highest level (1 for 0 or 1, 2, 4 for 3, else 8).
    /// </summary>
    /// <remarks>
    /// The source case has no else for spell 79, so icon dimensions other
    /// than 1..4 (such as a large icon's $8x byte) weigh nothing.
    /// </remarks>
    private byte Weight(CombatantState pick)
    {
        if (spell.ChampionsNumber == 79)
        {
            return pick.Character.Appearance.IconDimensions switch
            {
                1 => 1,
                2 or 3 => 2,
                4 => 4,
                _ => 0,
            };
        }
        return unchecked((byte)pick.Character.Progression.HighestLevel) switch
        {
            0 or 1 => 1,
            2 => 2,
            3 => 4,
            _ => 8,
        };
    }

    /// <summary>Lines 1215-1241.</summary>
    private CombatSpellPickResult OfferSeparate(CombatantState pick)
    {
        var duplicate = picks.Contains(pick);
        // Lines 1222-1224: Hold Person (23 and 49) refuses the caster.
        if (spell.ChampionsNumber is 23 or 49 &&
            ReferenceEquals(pick, caster))
        {
            duplicate = true;
        }
        CombatSpellPickResult result;
        if (!duplicate)
        {
            picks.Add(pick);
            remaining--;
            result = CombatSpellPickResult.Added;
        }
        else if (!computer)
        {
            // Lines 1231-1234. SOURCE DEFECT: the message is chosen by
            // whether the pick is the caster, not by why it was refused,
            // so the caster picked a second time for any spell gets
            // 'Cannot target yourself'.
            result = ReferenceEquals(pick, caster)
                ? CombatSpellPickResult.CannotTargetSelf
                : CombatSpellPickResult.AlreadyTargeted;
        }
        else
        {
            // Line 1236: a refused computer pick uses one up.
            remaining--;
            result = CombatSpellPickResult.Repeated;
        }
        Complete = remaining == 0;
        return result;
    }
}
