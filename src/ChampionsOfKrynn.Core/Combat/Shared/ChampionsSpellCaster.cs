using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using Krynn.Core.Moons;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>A spell's bolt for the screen: from a creature's cell to the cell or creature aimed at.</summary>
/// <param name="Burst">True for the bolt to the aimed cell, which an area spell ends with its burst (MG-11).</param>
public sealed record SpellBolt(byte Spell, int FromX, int FromY, int ToX, int ToY, bool Burst);

/// <summary>
/// magic.pas (CoK) on the shared casting core: CoK's spell table and characters, and the spells only CoK has. The shared numbers
/// are used throughout (docs/krynn/dkk/unified-ids.md), and spells both games have run DKK's code (magic.md, MG decisions).
/// </summary>
// Camp casting is ChampionsCampCaster; what both answer the same way is in ChampionsSpellCasterBase.
public sealed partial class ChampionsSpellCaster : ChampionsSpellCasterBase
{
    private const byte Charm = 11;
    private const byte ElectricalElement = 0x04;
    private const byte CharmPersonGift = 106;

    private readonly ChampionsFight fight;

    public ChampionsSpellCaster(ChampionsFight fight)
        : base((fight ?? throw new ArgumentNullException(nameof(fight))).Effects)
    {
        this.fight = fight;
        Map = fight.Map;
        InDungeon = fight.InDungeon;
        Shapes = new SpellShapes(
            fight.State.Arena,
            (x, y) => fight.Map.GetArenaContents(x, y).CreatureSlot,
            (x, y, range) => [.. fight.Targets.BuildTargetList(x, y, 1, range)
                .Select(entry => (byte)(IndexOf(fight.Creatures, entry.Target) + 1))])
        {
            Stretched = (from, to) => Stretched?.Invoke(from, to),
        };
        InitSpellFns();
        // magic.pas:SpellStinkingCloud: FxEngine.ConsiderTerrainEffects(creature, 1) for each creature the cloud catches.
        ConsiderTerrainEffects = creature => fight.Terrain.Consider(creature, 1);
        DirectionToward = (creature, target) => (byte)(target is null
            ? CombatGeometry.DirectionToward(creature.X, creature.Y, 0, 0)
            : AttackFacing.Toward(creature, target));
    }

    /// <summary>The bolt of a spell, before its rules run (magic.pas:956-961, CoK), for the screen to show.</summary>
    public Action<SpellBolt>? Flew { get; set; }

    /// <summary>A stretch of a lightning bolt (magic.pas:1884, CoK), for the screen to show.</summary>
    public Action<GridPoint, GridPoint>? Stretched { get; set; }

    /// <summary>The caster takes its second pose as the spell goes out (magic.pas:947-954, CoK).</summary>
    public Action<CombatantState>? Posed { get; set; }

    protected override ICombatField<CombatantState> Field => fight.State;

    protected override IRandom DurationDice => fight.Dice;

    protected override IRobeMoonSource? Moon => fight.RobeMoon;

    protected override bool InFight => true;

    protected override IEnumerable<CombatantState> AllCreatures => fight.Creatures;

    // fxengine.pas:AttackRoll against the defender's armor class (magic.pas:860, CoK): the raw value, 60 less the shown class.
    protected override bool AttackRoll(CombatantState attacker, CombatantState defender) =>
        fight.Attacks.AttackRoll(attacker, defender, unchecked((byte)(60 - defender.FrontArmorClass)));

    protected override bool IsNextToEnemy(CombatantState creature) => fight.Targets.CountTargets(creature, 1, false) > 0;

    // magic.pas:935-941 (CoK): a caster with effect 74 miscasts half the time. In a fight PrintCastSpellMsg drops the word
    // 'miscasts' (lines 2607-2610), so the line is the ordinary one; the spell is kept. CoK only (CA-14).
    protected override bool Miscasts(byte spellId)
    {
        if (EffectEngine<CombatantState>.Find(Caster, (byte)EffectKind.RandomDispelMagic) is null || fight.Effects.Roll(1, 2) != 1)
        {
            return false;
        }

        PrintCast(spellId);
        return true;
    }

    protected override void AnnounceCast(byte spell)
    {
        PrintCast(spell);
        Posed?.Invoke(Caster);
        Flew?.Invoke(new(spell, Caster.X, Caster.Y, State.TargetX, State.TargetY, Burst: true));
    }

    protected override void ShowNextBolt(byte spell, CombatantState caster, CombatantState target) =>
        Flew?.Invoke(new(spell, caster.X, caster.Y, target.X, target.Y, Burst: false));

    protected override void RegisterGameSpells()
    {
        RegisterChampionsSpells();
        Register((byte)SpellKind.Curse, SpellCurse);
        Register((byte)SpellKind.CauseLightWounds, SpellCauseLightWounds);
        Register((byte)SpellKind.CauseSeriousWounds, SpellCauseSeriousWounds);
        Register((byte)SpellKind.CauseDisease, SpellCauseDisease);
        foreach (var spell in new[] { SpellKind.ProtectionFromGoodCleric, SpellKind.ProtectionFromGoodMage, SpellKind.ProtectionFromGoodRadius })
        {
            Register((byte)spell, SpellProtection);
        }

        Register((byte)SpellKind.CharmPersonMage, SpellCharmPerson);
        Register(CharmPersonGift, SpellCharmPerson);
        Register((byte)SpellKind.ItemSpell60, SpellJavelinOfLightning);
        Register((byte)SpellKind.ReflectSpellItem, SpellDustOfDisappearance);

        // CoK's 96 is Immune to Paralysis; the shared number is DKK's Youth.
        Register((byte)SpellKind.Spell96, SpellImmuneBreath);

        // magic.pas (CoK) 1556, 2059 and 2293: Animate Dead, Cause Critical Wounds and the cone blast are empty.
        foreach (var spell in new[]
                 {
                     SpellKind.AnimateDead, SpellKind.AnimateDeadDruid, SpellKind.CauseCriticalWounds, SpellKind.ItemSpell98,
                 })
        {
            Register((byte)spell, SpellNoEffect);
        }

        RegisterMonsterAttacks();
    }

    /// <summary>magic.pas:SpellCurse (1194, CoK): the other side; unlike Bless, adjacency does not drop a target (MG-8).</summary>
    public void SpellCurse() => CastOneSide(
        Caster.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player, false, "is Cursed");

    /// <summary>magic.pas:SpellCauseLightWounds (1212, CoK).</summary>
    public void SpellCauseLightWounds() =>
        ResolveSpell(State.CurrentSpellIndex, 0, false, fight.Effects.RollDamageDice(1, 8), 8);

    /// <summary>magic.pas:SpellCauseSeriousWounds (1994, CoK): deity 4 adds 3, any other 1.</summary>
    public void SpellCauseSeriousWounds()
    {
        var bonus = Caster.Character.Identity.Deity == 4 ? 3 : 1;
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(fight.Effects.RollDamageDice(2, 8) + bonus)), 8);
    }

    /// <summary>magic.pas:SpellCauseDisease (1597, CoK).</summary>
    public void SpellCauseDisease() => ResolveSpell(State.CurrentSpellIndex, 0, true, 0, 0, "is diseased");

    /// <summary>magic.pas:SpellCharmPerson (1237, CoK): only type flags 0 or 1 and a small icon can be charmed (MG-2, CoK's own rule).</summary>
    public void SpellCharmPerson()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Identity.CharacterType > 1 || target.Character.Appearance.IconDimensions > 1)
        {
            fight.Effects.Messages.CreatureMessage(target, SpellTexts.Unaffected, true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, SpellTexts.CharmedText);
        RunHandlerIfAffected(target, Charm);
    }

    /// <summary>
    /// magic.pas:SpellJavelinOfLightning (1964, CoK): 1d6 + 20 on the aimed cell, then a bolt of 3 cells doing a flat 20, with no
    /// longer run after a rebound; each creature struck saves (type 4) for half.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas:1969 passes its `blocked` unset; the first strike starts as not yet rebounded.
    public void SpellJavelinOfLightning()
    {
        var shapes = Shapes!;
        State.ElementMask = ElectricalElement;
        var damage = unchecked((byte)(fight.Effects.Roll(1, 6) + 20));
        void Strike(byte slot)
        {
            if (CreatureOfSlot(slot) is { } creature)
            {
                fight.Effects.InflictNonWeaponDamage(creature, damage, 2, fight.Effects.Host.RollSavingThrow(creature, 4, 0));
            }
        }

        byte bounced = 0;
        shapes.LightningAttackAt(State.TargetX, State.TargetY, 0, InDungeon, ref bounced, Strike);
        damage = 20;
        var targetX = unchecked((byte)State.TargetX);
        var targetY = unchecked((byte)State.TargetY);
        var caster = Caster;
        shapes.LightningPath(
            ref targetX, ref targetY, unchecked((sbyte)caster.X), unchecked((sbyte)caster.Y), 3, 0, InDungeon, Strike,
            area => State.AreaSpellActive = area);
        State.TargetX = targetX;
        State.TargetY = targetY;
    }

    /// <summary>magic.pas:SpellDustOfDisappearance (1984, CoK).</summary>
    public void SpellDustOfDisappearance() => ResolveCurrent(0, SpellTexts.Invisible);

    // DECIDED (user, 2026-12-26): both games use DKK's words (magic.pas:2813, DKK). CoK's magic.pas:2608-2610 writes
    // "Casts a Spell" and "Spell:" with no space.
    private void PrintCast(byte spell)
    {
        fight.Effects.Messages.CreatureMessage(Caster, "casts a spell", true);
        fight.Effects.Messages.SpellLine("Spell: " + (KnownSpellNames.Get(new SpellId((SpellKind)spell)) ?? $"spell {spell}"));
    }

    private static int IndexOf(IReadOnlyList<CombatantState> creatures, CombatantState creature)
    {
        for (var index = 0; index < creatures.Count; index++)
        {
            if (ReferenceEquals(creatures[index], creature))
            {
                return index;
            }
        }

        return -1;
    }
}
