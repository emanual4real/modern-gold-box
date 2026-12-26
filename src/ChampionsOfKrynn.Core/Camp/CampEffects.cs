using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The shared effect engine over the party outside a fight, which ends the effects that run out on the camp clock
/// (gametime.pas:85-159 TimeOutEffects). There is no arena: a creature has no neighbours and no target.
/// </summary>
internal sealed class CampEffects : IChampionsFight, IKrynnEffectHost<CombatantState>, ICombatMessages<CombatantState>, IRandom
{
    // GDConsts.soundIds[1] (gdconsts.pas:465-466), CreatureDowned's sound.
    private const ushort CreatureDownedSound = 5;

    private readonly CampSession camp;
    private readonly ChampionsEffectEngine engine;
    private List<CreatureMessage> messages = [];
    private CombatantState? expiring;
    private bool incomplete;
    private int damageDealt;

    public CampEffects(CampSession camp)
    {
        this.camp = camp;
        engine = new ChampionsEffectEngine(this, this, this, this, new EffectState<CombatantState>());

        // effhndlr.pas:1471-1501 EffDisarmAttacker. Turbo Pascal stops at the first False of line 1477, so the d20 is always drawn.
        // SOURCE DEFECT (effhndlr.pas:1477-1479): the rest reads curChar, currentSpell and the arena CombatDoneCleanup has freed; C#
        // cannot, so no one is disarmed and nothing is printed.
        engine.Register(EffectKind.DisarmAttacker, (_, _) =>
        {
            if (camp.EffectRandom is { } random)
            {
                random.Next(1, 20);
            }
            else
            {
                incomplete = true;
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
        messages = log;
        incomplete = false;
        damageDealt = 0;
        expiring = Creature(member);
        engine.RunRemovalHandler(expiring, ChampionsEffectNodes.NodeOf(record));
        return aged with
        {
            HandlerApplied = true,
            HandlerIncomplete = incomplete,
            DamageApplied = damageDealt,
        };
    }

    private static CombatantState Creature(Character member) =>
        new(member, (CombatSide)member.Runtime.Hostile, default, isPartyMember: true);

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
        if (camp.EffectRandom is { } random)
        {
            return random.Next(minimumInclusive, maximumInclusive);
        }

        incomplete = true;
        return minimumInclusive;
    }

    // IChampionsFight.
    public bool InCombat => false;

    public IRobeMoonSource? RobeMoon => null;

    public int EffectAttackRoll { get; set; }

    public int Round => 1;

    public Item? ReadiedWeapon(CombatantState creature) => creature.Character.Runtime.Equipped[0];

    public bool HasItemData => camp.StatsRecalculation is not null;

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

        if (camp.EffectRandom is null)
        {
            incomplete = true;
            return;
        }

        var instance = camp.NoncombatAcidPools.Add(character.Identity.Id);
        character.AddEffect(new(KnownEffectIds.RemoveAcidPool, (byte)random.Next(1, 6), instance, 1));
        CreatureMessage(creature, "dissolves into acid!", false);
    }

    // effhndlr.pas:1767-1787 EffRemoveAcidPool: false, and silent, with no pool of the owner and instance.
    // SOURCE DEFECT (effhndlr.pas:1788-1797, 1806-1832): the corpse check and the arena writes use the freed combat arena.
    public bool DrainAcidPool(CharacterId owner, byte instanceId) =>
        camp.Terrain.DrainAcidPool(owner, instanceId) | camp.NoncombatAcidPools.TryDrain(owner, instanceId);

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
    IEnumerable<CombatantState> IEffectHost<CombatantState>.Party => camp.Party.Members.Select(
        member => ReferenceEquals(member, expiring?.Character) ? expiring! : Creature(member));

    byte IEffectHost<CombatantState>.CasterLevel(byte spell) => 0;

    bool IEffectHost<CombatantState>.InRange(CombatantState carrier, byte range, CombatantState creature) => true;

    void IEffectHost<CombatantState>.RemoveSpell(CombatantState creature, byte spell)
    {
    }

    // SOURCE DEFECT (charhlp.pas:1439-1446): outside combat EndActions writes through a nil or stale combatAddr^.
    void IEffectHost<CombatantState>.EndActions(CombatantState creature)
    {
    }

    // charhlp.pas:InflictDamage (1308-1339) outside combat.
    void IEffectHost<CombatantState>.InflictDamage(CombatantState creature, byte damage)
    {
        var character = creature.Character;
        var result = HitPointDamage.Apply(character.CurrentHitPoints, damage, character.Status);
        character.Status = result.Status;
        character.CurrentHitPoints = (byte)result.HitPoints;
        if (result.IsOut)
        {
            character.InPlay = false;
        }
    }

    // fxengine.pas:256-257 CreatureDowned outside combat (cbtmap.pas:529-531) plays soundIds[1].
    void IEffectHost<CombatantState>.CreatureDowned(CombatantState creature) =>
        messages.Add(Magic.CreatureMessage.SoundCommand(creature.Character.Identity.Id, CreatureDownedSound));

    // PORT DEFECT (effhndlr.pas:982, 1026): without an item catalog the statistics are not worked out again.
    public void RecalcStats(CombatantState creature)
    {
        if (camp.StatsRecalculation is { } recalculate)
        {
            recalculate(creature.Character);
        }
        else
        {
            incomplete = true;
        }
    }

    byte IKrynnEffectHost<CombatantState>.WeaponPlus(CombatantState creature) =>
        unchecked((byte)(ReadiedWeapon(creature)?.Plus ?? 0));

    DamagingWeaponInfo? IKrynnEffectHost<CombatantState>.FindDamagingWeapon(CombatantState creature) => null;

    IReadOnlyList<CombatantState> IKrynnEffectHost<CombatantState>.BuildTargetList(CombatantState seeker, byte range) => [seeker];

    bool IKrynnEffectHost<CombatantState>.RollSavingThrow(CombatantState creature, byte saveType, byte modifier) =>
        EffectSavingThrows.Roll(engine, creature, creature.Character, saveType, modifier, RobeMoon);

    byte IKrynnEffectHost<CombatantState>.Distance(CombatantState creature, CombatantState? target) => byte.MaxValue;

    void IKrynnEffectHost<CombatantState>.ShowImmolation(CombatantState creature)
    {
    }

    EffectSpellInfo? IKrynnEffectHost<CombatantState>.Spell(byte spell) => null;

    bool IKrynnEffectHost<CombatantState>.HasSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.FindItem(creature.Character) is not null;

    void IKrynnEffectHost<CombatantState>.RemoveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.RemoveItem(creature.Character);

    bool IKrynnEffectHost<CombatantState>.GiveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.Grant(creature.Character, recalculate: null);
}
