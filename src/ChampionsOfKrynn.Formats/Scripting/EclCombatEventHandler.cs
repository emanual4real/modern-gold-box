using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclCombatEventHandler : IEclEventHandler
{
    private readonly Party party;
    private readonly EclEncounterState encounter;
    private readonly EclCombatEncounterFactory factory;
    private readonly Func<ICombatArenaMap> arenaFactory;
    private readonly IRandom random;
    private readonly byte roundLimit;
    private readonly Func<Character, int, CombatPosition> partyPosition;
    private readonly Func<int, CombatPosition> enemyPosition;
    private readonly Func<CombatantState, CombatWeaponProfile> weaponProfile;
    private readonly Action<
        ICombatArenaMap,
        IReadOnlyList<CombatantState>>? placeCombatants;
    private readonly IEclEventHandler? next;
    private readonly ReadiedItemQuery? readiedItemQuery;

    public CombatEncounterResult? LastEncounter { get; private set; }
    public ICombatArenaMap? LastArena { get; private set; }
    public CombatTerrainState? LastTerrain { get; private set; }
    public IReadOnlyDictionary<CharacterId, int>
        LastExperienceAwards { get; private set; } =
            new Dictionary<CharacterId, int>();
    public PostCombatLoot LastLoot { get; private set; } =
        new(Money.Empty, []);
    public IReadOnlyList<Character> LastNpcShareRecipients
    {
        get;
        private set;
    } = [];

    public EclCombatEventHandler(
        Party party,
        EclEncounterState encounter,
        EclCombatEncounterFactory factory,
        ICombatArenaMap arena,
        IRandom random,
        Func<Character, int, CombatPosition> partyPosition,
        Func<int, CombatPosition> enemyPosition,
        Func<CombatantState, CombatWeaponProfile> weaponProfile,
        byte roundLimit = 15,
        IEclEventHandler? next = null,
        ReadiedItemQuery? readiedItemQuery = null,
        Action<ICombatArenaMap, IReadOnlyList<CombatantState>>? placeCombatants = null)
        : this(
            party,
            encounter,
            factory,
            () => arena,
            random,
            partyPosition,
            enemyPosition,
            weaponProfile,
            roundLimit,
            next,
            readiedItemQuery,
            placeCombatants)
    {
    }

    public EclCombatEventHandler(
        Party party,
        EclEncounterState encounter,
        EclCombatEncounterFactory factory,
        Func<ICombatArenaMap> arenaFactory,
        IRandom random,
        Func<Character, int, CombatPosition> partyPosition,
        Func<int, CombatPosition> enemyPosition,
        Func<CombatantState, CombatWeaponProfile> weaponProfile,
        byte roundLimit = 15,
        IEclEventHandler? next = null,
        ReadiedItemQuery? readiedItemQuery = null,
        Action<ICombatArenaMap, IReadOnlyList<CombatantState>>? placeCombatants = null)
    {
        this.party = party ?? throw new ArgumentNullException(nameof(party));
        this.encounter = encounter ??
            throw new ArgumentNullException(nameof(encounter));
        this.factory = factory ??
            throw new ArgumentNullException(nameof(factory));
        this.arenaFactory = arenaFactory ??
            throw new ArgumentNullException(nameof(arenaFactory));
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        ArgumentOutOfRangeException.ThrowIfZero(roundLimit);
        this.roundLimit = roundLimit;
        this.partyPosition = partyPosition ??
            throw new ArgumentNullException(nameof(partyPosition));
        this.enemyPosition = enemyPosition ??
            throw new ArgumentNullException(nameof(enemyPosition));
        this.weaponProfile = weaponProfile ??
            throw new ArgumentNullException(nameof(weaponProfile));
        this.next = next;
        this.readiedItemQuery = readiedItemQuery;
        this.placeCombatants = placeCombatants;
    }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        ArgumentNullException.ThrowIfNull(session);
        if (eclEvent.Kind != EclEventKind.Combat)
        {
            return next?.Handle(eclEvent, session);
        }

        var partyCombatants = party.Members.Select((member, index) =>
            new CombatantState(
                member,
                CombatTeamRules.SideOf(member),
                partyPosition(member, index),
                isPartyMember: true)).ToArray();

        var combatants = factory.CreateCombatants(
            encounter,
            partyCombatants,
            enemyPosition);
        foreach (var combatant in combatants)
        {
            combatant.SetPrimaryWeapon(
                weaponProfile(combatant));
        }

        var arena = arenaFactory() ??
            throw new InvalidOperationException(
                "The combat arena factory returned null.");
        LastArena = arena;
        placeCombatants?.Invoke(arena, combatants);
        var combat = new CombatSession(
            combatants,
            random,
            roundLimit,
            arena,
            // cbtacts.pas:248 CalcCreatureMovement adds the zone's
            // modPartyMove word to the party's movement.
            partyMovementModifier: session.Memory.ReadWord(
                KrynnZone1Registers.PartyMovementModifier),
            readiedItemQuery: readiedItemQuery,
            // zone0^.view3dFlag (byte offset $1CC), read by
            // magic.pas:1755 SpellFireball.
            view3D: session.Memory.ReadWord(
                KrynnZone0Registers.View3D) != 0,
            // The robe orders' moon phases are the zone 0 words from
            // BankFlag (zone0^.ecl[robeOrder + $4CF8], charhlp.pas:1501-1508),
            // the same words KrynnWorldState.RobeMoonPhase reads.
            robeMoon: new FuncRobeMoonSource(order =>
            {
                if (order == 0)
                {
                    return 0;
                }

                var phase = session.Memory.ReadWord(
                    (ushort)(KrynnZone0Registers.BankFlag +
                        order * sizeof(ushort)));
                return phase <= byte.MaxValue ? (byte)phase : (byte)0;
            }))
        {
            ZoneThac0 = ZoneThac0Modifiers.FromWords(
                session.Memory.ReadWord(KrynnZone1Registers.PartyThac0Modifier),
                session.Memory.ReadWord(KrynnZone1Registers.MonsterThac0Modifier)),
        };
        LastTerrain = combat.Terrain;
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(random, combat.RobeMoon),
            ammunition: combatant =>
                readiedItemQuery?.FindDamagingRangedWeapon(
                    combatant.Character));
        LastEncounter = coordinator.Run(
            combat,
            new(
                // The session's own round limit ends the battle; attacks
                // move it on (cbtacts.pas:899).
                MaximumRounds: int.MaxValue,
                SurpriseMask: encounter.SurpriseMask));
        var reviveZone = session.Memory.ReadWord(KrynnZone1Registers.ReviveFlag) != 0;
        var resolution = PostCombatResolver.Resolve(
            party, encounter.Duel, reviveZone, combatants);
        var withholdExperience =
            session.Memory.ReadWord(KrynnZone0Registers.MirrorDuel) != 0;
        LastLoot = PostCombatLootCollector.CollectFor(
            resolution,
            combatants,
            suppressItems:
                session.Memory.ReadWord(
                    KrynnZone1Registers.NoCombatItems) == 1);
        var pendingTreasure = session.ConsumeTreasure();
        if (pendingTreasure is { } pending &&
            !resolution.PartyDestroyed &&
            !resolution.PartyFled)
        {
            LastLoot = PostCombatLoot.Merge(
                LastLoot,
                new(
                    pending.Money,
                    pending.Items));
        }
        if (!resolution.PartyDestroyed &&
            !resolution.PartyFled)
        {
            // cbtacts.pas:930-946; postcbt.pas:660-683.
            LastLoot = PostCombatLoot.AppendThrown(
                LastLoot,
                LastEncounter.Outcome.ThrownTreasure);
        }
        // postcbt.pas:629: BankPoolClone leaves GDVars.curChar on the last
        // bank owner, which a duel's share reads (lines 57-58).
        // Unimplemented: the "OverLoaded" bottom line (shop.pas:106) for a
        // weapon the owner could not carry; this headless path has no
        // bottom line.
        var bankCurrent = LastEncounter.Outcome.LastBankOwner is { } bankOwner
            ? combatants.First(combatant =>
                combatant.Character.Identity.Id == bankOwner).Character
            : null;
        LastExperienceAwards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                resolution,
                combatants,
                encounter.Duel,
                LastLoot.Money,
                LastLoot.ExperienceItems,
                withholdExperience,
                bankCurrent);
        var cleanup = PostCombatResolver.CompleteCreatureCleanup(
            party, combatants, resolution, encounter.Duel, reviveZone);
        // postcbt.pas:PostCombat, lines 657-661: every member is
        // recalculated after the creature cleanup, whatever the outcome.
        // PORT DEFECT: postcbt.pas:659 runs RecalcStats unconditionally;
        // the port skips it without a readied-item query's catalog.
        if (readiedItemQuery is not null)
        {
            var recalculation =
                new EquipmentRecalculationService(readiedItemQuery.BaseItems);
            foreach (var member in party.Members)
            {
                recalculation.Recalculate(member);
            }
        }
        // postcbt.pas:PostCombat, lines 662-674: a flight frees only the
        // treasure items, so NpcTreasureShare still divides treasureMoney,
        // the ECL treasure pending before the fight. PostCombatSummary
        // (lines 290-300) then clears what is left when monsters were
        // fought (PostCombatCreatureCleanup, lines 536-537, sets
        // monstersKilled for any non-party or hostile creature).
        var monstersFought = combatants.Any(combatant =>
            !combatant.IsPartyMember ||
            combatant.Side == CombatSide.Enemy);
        var npcShare = NpcTreasureShareService.Share(
            party,
            resolution.PartyFled
                ? pendingTreasure?.Money ?? Money.Empty
                : LastLoot.Money);
        LastLoot = LastLoot with
        {
            Money = resolution.PartyFled && monstersFought
                ? Money.Empty
                : npcShare.RemainingMoney,
        };
        LastNpcShareRecipients = npcShare.Recipients;
        return new(
            CombatOutcome: resolution.Outcome,
            SourceCombatResult: cleanup.SourceCombatResult,
            MonstersDefeated: cleanup.MonstersDefeated,
            PartyDefeated: resolution.PartyDestroyed,
            BankFlagRaised: cleanup.BankFlagRaised);
    }
}
