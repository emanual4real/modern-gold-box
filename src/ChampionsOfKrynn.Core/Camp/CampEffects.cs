using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The shared effect engine over the party outside a fight, which ends the effects that run out on the camp clock
/// (gametime.pas:85-159 TimeOutEffects). There is no arena: a creature has no neighbours and no target.
/// </summary>
internal sealed class CampEffects : IChampionsFight, IGoldBoxEffectHost<CombatantState>, ICombatMessages<CombatantState>, IRandom
{
    // GDConsts.soundIds[1] (gdconsts.pas:465-466), CreatureDowned's sound.
    private const ushort CreatureDownedSound = 5;

    private readonly CampSession? camp;
    private readonly Character? alone;
    private readonly IRandom? dice;
    private readonly Action<Character>? recalculation;
    private readonly IRobeMoonSource? moon;
    private readonly IReadOnlyList<Character>? present;
    private readonly ChampionsEffectEngine engine;
    private List<CreatureMessage> messages = [];
    private CombatantState? expiring;
    private bool incomplete;
    private int damageDealt;

    public CampEffects(CampSession camp)
        : this(camp, null, null)
    {
    }

    private CampEffects(
        CampSession? camp,
        Character? alone,
        IRandom? dice,
        Action<Character>? recalculation = null,
        IRobeMoonSource? moon = null,
        IReadOnlyList<Character>? present = null)
    {
        this.recalculation = recalculation;
        this.moon = moon;
        this.present = present;
        this.camp = camp;
        this.alone = alone;
        this.dice = dice;
        engine = new ChampionsEffectEngine(this, this, this, this, new EffectState<CombatantState>());

        // effhndlr.pas:1471-1501 EffDisarmAttacker. Turbo Pascal stops at the first False of line 1477, so the d20 is always drawn.
        // SOURCE DEFECT (effhndlr.pas:1477-1479): the rest reads curChar, currentSpell and the arena CombatDoneCleanup has freed; C#
        // cannot, so no one is disarmed and nothing is printed.
        engine.Register(EffectKind.DisarmAttacker, (_, _) =>
        {
            if (Dice is { } random)
            {
                random.Next(1, 20);
            }
            else
            {
                incomplete = true;
            }
        });

        // effhndlr.pas:1579-1597 EffReflectSpell with no spell being cast: RollDice(1, 10), and a 1 prints 'reflects the spell'.
        // PORT DEFECT (effhndlr.pas:1581-1582): the source tests spellTbl[currentSpell].area, stale outside a spell (an area above
        // 14 reflects on any roll); the port treats no spell as in progress. Unimplemented: the target and icon animation
        // (effhndlr.pas:1587-1594), which read the arena.
        // PORT DEFECT (effhndlr.pas:1006): EffMirrorImage, on the shared handler, also tests the stale currentSpell in the source.
        engine.RegisterOutsideCasting(EffectKind.ReflectSpell, call =>
        {
            if (Dice is { } random && random.Next(1, 10) == 1)
            {
                CreatureMessage(call.Creature, "reflects the spell", false);
            }
        });

        // effhndlr.pas:1026 EffCoughing: RecalcStats as the cough ends.
        // DECIDED (user, 2026-12-24, EH-3): DKK's cough worsens the armor class only in a fight (effhndlr.pas:952-964, DKK); CoK's
        // (1027-1031) also does as it ends in camp.
        engine.RegisterAfterShared(EffectKind.StinkingCough, call => RecalcStats(call.Creature));
    }

    /// <summary>
    /// Runs the removal handler of a member's effect that ran out, while the member still has it (fxengine.pas:285-294).
    /// </summary>
    public AgedEffect Expire(Character member, ActiveEffect record, AgedEffect aged, List<CreatureMessage> log)
    {
        engine.RunRemovalHandler(Begin(member, log), ChampionsEffectNodes.NodeOf(record));
        return aged with
        {
            HandlerApplied = true,
            HandlerIncomplete = incomplete,
            DamageApplied = damageDealt,
        };
    }

    // curAtt, which Sticks to Snakes counts (effhndlr.pas:769), stays on the character outside a fight.
    private static CombatantState Creature(Character member) =>
        new(member, (CombatSide)member.Runtime.Hostile, default, isPartyMember: true)
        {
            AttacksLeft1 = member.Runtime.CurrentAttacks[0],
            AttacksLeft2 = member.Runtime.CurrentAttacks[1],
        };

    // What the camp session gives; an action on a character with no session (temple, camp spells, items) has only its dice.
    private IRandom? Dice => camp is null ? dice : camp.EffectRandom;

    private Action<Character>? Recalculation => camp?.StatsRecalculation ?? recalculation;

    private IEnumerable<Character> Members => camp?.Party.Members ?? present ?? [alone!];

    /// <summary>
    /// fxengine.pas:285-294 outside a fight, for a node an action takes off a character (viewchar.pas:598-602, magic.pas:1650,
    /// temple.pas): runs its removal handler while the character still has the node.
    /// </summary>
    /// <returns>
    /// The node to take out, what the handler printed, and whether part of it could not run for want of dice or an item catalog.
    /// </returns>
    public static (ActiveEffect Node, IReadOnlyList<CreatureMessage> Messages, bool Applied, bool Incomplete) Remove(
        Character character, ActiveEffect record, IRandom? random)
    {
        var effects = new CampEffects(null, character, random);
        var creature = effects.Begin(character, []);
        if (!InSourceTable(record.Id.ChampionsNumber))
        {
            return (record, [], false, true);
        }

        var node = effects.engine.RunRemovalHandler(creature, ChampionsEffectNodes.NodeOf(record));
        return (ChampionsEffectNodes.RecordOf(node), effects.messages, true, effects.incomplete);
    }

    /// <summary>
    /// fxengine.pas:589-616 RollSavingThrow for a script's DAMAGE (eclvm.pas:1528-1541). <paramref name="current"/> is curChar, whose
    /// alignment protection from evil and good read.
    /// </summary>
    // PORT DEFECT (effhndlr.pas:829-836, 938-945): the resistances to cold and fire read GDVars.elementMask as the last spell or
    // attack left it; the port keeps no such value outside a fight and reads 0, so they add nothing to a script's save.
    public static SavingThrowResult ScriptSave(
        Character target,
        Character current,
        IReadOnlyList<Character> party,
        byte saveType,
        byte modifier,
        IRandom random,
        IRobeMoonSource? moon)
    {
        var effects = new CampEffects(null, target, random, moon: moon, present: party);
        var creature = effects.Begin(target, []);
        var opposing = ReferenceEquals(current, target) ? creature : Creature(current);
        return effects.engine.RollSave(creature, saveType, modifier, opposing, elementMask: 0);
    }

    /// <summary>
    /// fxengine.pas:547-560 AttackRollNoAttacker for a script's DAMAGE (eclvm.pas:1555): a 1 misses, a 20 counts as 100, the
    /// defender's condition 16 effects change the roll, and the total must beat the stored armor class (60 - the armor class).
    /// </summary>
    // SOURCE DEFECT (C# requirement): effhndlr.pas:1116-1122 EffBlinking reads combatAddr^.initiative, which outside a fight is nil or
    // freed; C# cannot, so blinking does nothing to a script's attack.
    // PORT DEFECT (effhndlr.pas:1889): EffDisplaced reads GDVars.roundNumber as the last fight left it; the port reads 0, so a roll
    // that Invisible brings to exactly 0 readies the cloak again.
    public static bool ScriptAttack(
        Character defender,
        Character current,
        IReadOnlyList<Character> party,
        byte sixtyMinusThac0,
        IRandom random)
    {
        var effects = new CampEffects(null, defender, random, present: party);
        var creature = effects.Begin(defender, []);
        effects.engine.State.CurrentCreature = ReferenceEquals(current, defender) ? creature : Creature(current);
        var roll = effects.engine.Roll(1, 20);
        if (roll == 1)
        {
            return false;
        }

        effects.EffectAttackRoll = roll == 20 ? 100 : roll;
        effects.engine.Trigger(EffectCondition.AttackRollDefender, creature);
        return effects.EffectAttackRoll >= 0 && effects.EffectAttackRoll + sixtyMinusThac0 > 60 - creature.FrontArmorClass;
    }

    /// <summary>charhlp.pas:InflictDamage (1308-1339) outside combat. It runs no effect.</summary>
    public static void InflictDamage(Character character, byte damage)
    {
        ArgumentNullException.ThrowIfNull(character);
        var result = HitPointDamage.Apply(character.CurrentHitPoints, damage, character.Status);
        character.Status = result.Status;
        character.CurrentHitPoints = (byte)result.HitPoints;
        if (result.IsOut)
        {
            character.InPlay = false;
        }
    }

    // The ids effhndlr.pas:2183 onward give a handler; one with none in the port's engine has nothing to run.
    private static bool InSourceTable(int id) => id is > 0 and < 120 and not (4 or 6 or 78 or 83 or 84 or 85 or 90 or 104);

    /// <summary>What an effect changes on a character as a spell puts it on outside a fight.</summary>
    /// <returns>False for an id effhndlr.pas gives no handler.</returns>
    public static bool Add(Character character, ActiveEffect record)
    {
        var effects = new CampEffects(null, character, null);
        var creature = effects.Begin(character, []);
        switch (record.Id.Kind)
        {
            // effhndlr.pas:835-856 EffCharm and 892-898 EffShield, on the shared handlers.
            case EffectKind.Charm:
                effects.engine.CallHandler((byte)record.Id.Kind, creature, ChampionsEffectNodes.NodeOf(record), removed: false);
                // PORT DEFECT (effhndlr.pas:854): the source writes the scratch GDVars.effectScratch.morale, which CheckMorale
                // (combatai.pas:677-689) reads; the port keeps the morale on the character.
                character.Runtime.Morale = effects.engine.State.MoraleValue;
                break;
            case EffectKind.Shield:
                effects.engine.CallHandler((byte)record.Id.Kind, creature, ChampionsEffectNodes.NodeOf(record), removed: false);
                break;

            // EffFriends and EffStrengthBonus are empty (effhndlr.pas:877); the spells work the ability out again (magic.pas).
            case EffectKind.Friends:
                effects.engine.RecalcAbility(creature, (int)Ability.Charisma);
                break;
            case EffectKind.Enlarge or EffectKind.Strength:
                effects.engine.RecalcAbility(creature, (int)Ability.Strength);
                break;
        }

        return InSourceTable(record.Id.ChampionsNumber);
    }

    /// <summary>Whether a spell has a handler outside a fight.</summary>
    public static bool Handles(byte spell, IRandom random)
    {
        var effects = new CampEffects(null, null, random);
        return new ChampionsCampCaster(effects.engine, effects, null).Handles(spell);
    }

    /// <summary>
    /// magic.pas:CastSpell's camp half once the targets are chosen: runs a spell's handler on the shared casting core
    /// (<see cref="ChampionsCampCaster"/>) and returns what it printed.
    /// </summary>
    /// <param name="flameChoice">The Fire Shield menu's answer: 0 hot, 1 cold.</param>
    public static IReadOnlyList<CreatureMessage> Cast(
        Character caster,
        IReadOnlyList<Character> targets,
        byte spell,
        bool usedItem,
        int? flameChoice,
        IRandom random,
        Action<Character>? recalculation,
        IRobeMoonSource? moon)
    {
        Character[] present = [.. targets.Prepend(caster).Distinct()];
        var before = present.SelectMany(member => member.Effects).ToHashSet<ActiveEffect>(ReferenceEqualityComparer.Instance);
        var effects = new CampEffects(null, caster, random, recalculation, moon, present);
        var self = effects.Begin(caster, []);
        var state = effects.engine.State;
        state.CurrentCreature = self;
        state.UsingItem = usedItem;
        state.SpellTargets.AddRange(targets.Select(target => ReferenceEquals(target, caster) ? self : Creature(target)));
        var casting = new ChampionsCampCaster(effects.engine, effects, moon);
        if (flameChoice is { } choice)
        {
            casting.FlameChoice = () => choice;
        }

        casting.Cast(spell);
        var printed = effects.messages;

        // PORT DEFECT: fxengine.pas:637-655 AddEffect runs no handler. The camp runs Shield's as it is added, as it always has, so
        // the armor class shows at once instead of at the next recalculation.
        foreach (var member in present)
        {
            foreach (var added in member.Effects
                         .Where(effect => effect.Id.Kind == EffectKind.Shield && !before.Contains(effect))
                         .ToArray())
            {
                Add(member, added);
            }
        }

        return printed;
    }

    private CombatantState Begin(Character member, List<CreatureMessage> log)
    {
        messages = log;
        incomplete = false;
        damageDealt = 0;
        expiring = Creature(member);
        // GDVars.effectLock: a cure removes its effects with the lock set, so their handlers add nothing back.
        engine.State.EffectLock = member.EffectsLocked ? (byte)1 : (byte)0;
        return expiring;
    }

    // The messages. Outside a fight a flash is charhlp.pas:PrintCreatureMessage (1288-1289); the pauses and clears are the screen's.
    // PORT DEFECT (fxengine.pas:248-249, 258-259): for a creature already dead, stoned or gone KillCreature skips the pause and the
    // window clear; the camp screen pauses on every message alike.
    public void CreatureMessage(CombatantState creature, string text, bool pause) =>
        messages.Add(new(creature.Character.Identity.Id, text, creature.Character.InPlay));

    public void NameAnimation(CombatantState creature, bool effect, string text) => CreatureMessage(creature, text, false);

    public void DamageTaken(CombatantState creature, byte damage, byte elementMask, string text)
    {
        damageDealt += damage;
        CreatureMessage(creature, text, false);
    }

    public void SpellLine(string text) => messages.Add(Magic.CreatureMessage.BottomLine(expiring!.Character.Identity.Id, text));

    // IRandom: the dice of EffectRandom. A handler that rolls with none leaves the expiry incomplete.
    int IRandom.Next(int minimumInclusive, int maximumInclusive)
    {
        if (Dice is { } random)
        {
            return random.Next(minimumInclusive, maximumInclusive);
        }

        incomplete = true;
        return minimumInclusive;
    }

    // IChampionsFight.
    public bool InCombat => false;

    public IRobeMoonSource? RobeMoon => moon;

    public int EffectAttackRoll { get; set; }

    public int Round => 1;

    public Item? ReadiedWeapon(CombatantState creature) => creature.Character.Runtime.Equipped[0];

    public bool HasItemData => Recalculation is not null;

    public bool ShootsFromAfar(CombatantState creature) => false;

    public void BankDisarmedWeapon(CharacterId ownerId, Item item)
    {
    }

    public void RefreshDisarmed(CombatantState combatant) => RecalcStats(combatant);

    public bool IsExplosionBusy => false;

    // effhndlr.pas:1503-1515 EffQueueExplosion: a creature out of play is marked exploded and loses effect 68.
    // SOURCE DEFECT (effhndlr.pas:1507-1512): outside combat it is also put in GDVars.explosionQueue, which only
    // ProcessExplodingCreatures reads (fxengine.pas:1106-1140, in combat) and combat start empties (combatst.pas:869) before any
    // read, so the entry is never used; the port keeps no queue outside combat.
    public void QueueDownedExplosion(CombatantState combatant)
    {
        if (!combatant.Character.InPlay)
        {
            combatant.Character.Status = CreatureStatus.Exploded;
            combatant.Character.RemoveEffect(KnownEffectIds.ExplodeWhenDowned);
        }
    }

    public void ProcessExplosionQueue()
    {
    }

    // effhndlr.pas:1522-1577 EffCreateAcidPool outside combat: a fallen creature's pool is listed and it gets effect 80 for 1d6
    // minutes (NoncombatAcidPoolList). Line 1538 draws the die before the node is filled.
    // SOURCE DEFECT (effhndlr.pas:1541-1574): the node's cell and terrain, the arena write and ScrollView use the combat arena
    // CombatDoneCleanup (combat.pas:64-96) has freed; C# cannot, so nothing is drawn.
    public void DissolveIntoAcid(CombatantState creature, IRandom random)
    {
        var character = creature.Character;
        if (character.CurrentHitPoints > 0 && character.InPlay)
        {
            return;
        }

        if (Dice is null)
        {
            incomplete = true;
            return;
        }

        // A pool is listed only on a camp session, which holds the list.
        var instance = camp?.NoncombatAcidPools.Add(character.Identity.Id) ?? 0;
        character.AddEffect(new(KnownEffectIds.RemoveAcidPool, (byte)random.Next(1, 6), instance, 1));
        CreatureMessage(creature, "dissolves into acid!", false);
    }

    // effhndlr.pas:1767-1787 EffRemoveAcidPool: false, and silent, with no pool of the owner and instance.
    // SOURCE DEFECT (effhndlr.pas:1788-1797, 1806-1832): the corpse check and the arena writes use the freed combat arena.
    public bool DrainAcidPool(CharacterId owner, byte instanceId) =>
        camp is not null && (camp.Terrain.DrainAcidPool(owner, instanceId) | camp.NoncombatAcidPools.TryDrain(owner, instanceId));

    // SOURCE DEFECT (effhndlr.pas:1646-1724): EffGateInDeadAllies reads the freed combat arena outside combat; nothing is ported.
    public void GateInDeadAllies(CombatantState creature, Action<CombatantState> revived, Action spent)
    {
    }

    // Outside combat IsValidCreatureLoc accepts any place (cbtmap.pas:586, 616).
    public bool TryRestoreToArena(CombatantState combatant, bool moving) => true;

    public void ShowReflection(CombatantState reflecting, CombatantState caster)
    {
    }

    // The effect host.
    // Outside combat an aura any member carries reaches the whole party (fxengine.pas:318-337 walks partyHead).
    IEnumerable<CombatantState> IEffectHost<CombatantState>.Party => Members.Select(
        member => ReferenceEquals(member, expiring?.Character) ? expiring! : Creature(member));

    byte IEffectHost<CombatantState>.CasterLevel(byte spell) =>
        engine.State.CurrentCreature is { } caster && KnownSpellDefinitions.Find(new SpellId((SpellKind)spell)) is { } definition
            ? unchecked((byte)CasterLevelRules.Calculate(
                caster.Character, definition, usedItem: engine.State.UsingItem, moon: moon))
            : (byte)0;

    bool IEffectHost<CombatantState>.InRange(CombatantState carrier, byte range, CombatantState creature) => true;

    void IEffectHost<CombatantState>.RemoveSpell(CombatantState creature, byte spell)
    {
    }

    // SOURCE DEFECT (charhlp.pas:1439-1446): outside combat EndActions writes through a nil or stale combatAddr^.
    void IEffectHost<CombatantState>.EndActions(CombatantState creature)
    {
    }

    void IEffectHost<CombatantState>.InflictDamage(CombatantState creature, byte damage) => InflictDamage(creature.Character, damage);

    // fxengine.pas:256-257 CreatureDowned outside combat (cbtmap.pas:529-531) plays soundIds[1].
    void IEffectHost<CombatantState>.CreatureDowned(CombatantState creature) =>
        messages.Add(Magic.CreatureMessage.SoundCommand(creature.Character.Identity.Id, CreatureDownedSound));

    // PORT DEFECT (effhndlr.pas:982, 1026): without an item catalog the statistics are not worked out again.
    public void RecalcStats(CombatantState creature)
    {
        if (Recalculation is { } recalculate)
        {
            recalculate(creature.Character);
        }
        else
        {
            incomplete = true;
        }
    }

    byte IGoldBoxEffectHost<CombatantState>.WeaponPlus(CombatantState creature) =>
        unchecked((byte)(ReadiedWeapon(creature)?.Plus ?? 0));

    DamagingWeaponInfo? IGoldBoxEffectHost<CombatantState>.FindDamagingWeapon(CombatantState creature) => null;

    IReadOnlyList<CombatantState> IGoldBoxEffectHost<CombatantState>.BuildTargetList(CombatantState seeker, byte range) => [seeker];

    bool IGoldBoxEffectHost<CombatantState>.RollSavingThrow(CombatantState creature, byte saveType, byte modifier) =>
        EffectSavingThrows.Roll(engine, creature, creature.Character, saveType, modifier, RobeMoon);

    byte IGoldBoxEffectHost<CombatantState>.Distance(CombatantState creature, CombatantState? target) => byte.MaxValue;

    void IGoldBoxEffectHost<CombatantState>.ShowImmolation(CombatantState creature)
    {
    }

    // SOURCE DEFECT (C# requirement): effhndlr.pas:1582-1583 reads spellTbl[currentSpell] with no spell being cast; C# reads a zeroed
    // record, as ChampionsFight does.
    EffectSpellInfo? IGoldBoxEffectHost<CombatantState>.Spell(byte spell) => spell == 0
        ? new(0, 0)
        : KnownSpellDefinitions.Find(new SpellId((SpellKind)spell)) is { } row ? new(row.Level, checked((byte)row.Area)) : null;

    bool IGoldBoxEffectHost<CombatantState>.HasSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.FindItem(creature.Character) is not null;

    void IGoldBoxEffectHost<CombatantState>.RemoveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.RemoveItem(creature.Character);

    bool IGoldBoxEffectHost<CombatantState>.GiveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.Grant(creature.Character, Recalculation);
}
