using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// A CoK fight in progress (combat.pas:CombatMain) on the shared loop: the screen plays it a step at a time with <see cref="Step"/> and
/// shows what happened. The fight's parts are wired here.
/// </summary>
public sealed class ChampionsFightSession : ICombatScene<CombatantState>, IDisposable
{
    private readonly PausableSteps steps;
    private CombatEncounterResult? result;

    public ChampionsFightSession(
        ChampionsFight fight, ChampionsAiSettings settings, GameClock? clock = null, byte surpriseMask = 0, bool demoMode = false)
    {
        ArgumentNullException.ThrowIfNull(fight);
        Fight = fight;
        var caster = new ChampionsSpellCaster(fight);
        caster.Flew = bolt => fight.Fly(new SpellBoltFlight(bolt, caster.InDungeon));
        caster.Stretched = (from, to) => fight.Fly(new LightningStretch(from, to));
        Ai = new ChampionsAiServices(fight, new ChampionsCombatSpellActions(fight, caster), settings);
        Services = new ChampionsFightServices(fight, Ai, clock);
        Loop = Services.CreateLoop(surpriseMask, demoMode);
        Actions = new ChampionsManualActions(fight, Ai, caster, Loop);
        steps = new(Loop.Steps());
    }

    public ChampionsFight Fight { get; }

    public ChampionsAiServices Ai { get; }

    /// <summary>The loop's hooks, where the screen puts the player's turn and its questions.</summary>
    public ChampionsFightServices Services { get; }

    public CombatLoop<CombatantState> Loop { get; }

    /// <summary>The player's menu actions.</summary>
    public ChampionsManualActions Actions { get; }

    public IReadOnlyList<CombatantState> Creatures => Fight.Creatures;

    public CombatMap<CombatantState> Map => Fight.Map;

    public CombatArenaGrid Arena => Fight.State.Arena;

    /// <summary>The fight has ended.</summary>
    public bool Finished { get; private set; }

    /// <summary>
    /// Makes <see cref="Step"/> also stop at each thing a screen shows, as the source draws it and goes on; <see cref="Showing"/> is
    /// true at such a stop. Set before the first <see cref="Step"/>.
    /// </summary>
    public bool ShowAsItHappens
    {
        set => Fight.Present = value ? steps.Pause : null;
    }

    /// <summary>True when the last <see cref="Step"/> stopped in the middle of a turn to have something shown.</summary>
    public bool Showing => steps.Paused;

    /// <summary>
    /// Plays to the next stop: the end of a creature's turn, a wait for the player, or with <see cref="ShowAsItHappens"/> something to
    /// show. False once the fight is over.
    /// </summary>
    public bool Step()
    {
        if (!Finished && !steps.MoveNext())
        {
            Finished = true;
        }

        return !Finished;
    }

    /// <summary>The creature whose shown turn began since this was last called, or null.</summary>
    public CombatantState? TakeTurnCursor()
    {
        var creature = Fight.TurnCursor;
        Fight.TurnCursor = null;
        return creature;
    }

    /// <summary>The creatures that took their second pose since this was last called.</summary>
    public IReadOnlyList<CombatantState> TakePoses() => Take(Fight.Posed);

    /// <summary>The steps made since this was last called, in order.</summary>
    public IReadOnlyList<MoveStep<CombatantState>> TakeMoves() => Take(Ai.Steps);

    /// <summary>The missiles, bolts and flames since this was last called, in order.</summary>
    public IReadOnlyList<ChampionsFlight> TakeFlights() => Take(Fight.Flights);

    /// <summary>The messages and flashes since this was last called, in order.</summary>
    public IReadOnlyList<CombatCue<CombatantState>> TakeCues() => Take(Fight.Cues.Cues);

    /// <summary>
    /// What the screens after the fight read. The banked weapons go back to their owners (postcbt.pas:617-638) the first time this is
    /// asked for.
    /// </summary>
    public CombatEncounterResult Result => Finished
        ? result ??= BuildResult()
        : throw new InvalidOperationException("The fight is still going on.");

    private CombatEncounterResult BuildResult()
    {
        var players = CountInPlay(CombatSide.Player);
        var enemies = CountInPlay(CombatSide.Enemy);
        var outcome = (players, enemies) switch
        {
            (0, 0) => CombatOutcome.Draw,
            (0, _) => CombatOutcome.PlayerDefeat,
            (_, 0) => CombatOutcome.PlayerVictory,
            _ => CombatOutcome.RoundLimit,
        };
        var effectsRemoved = Creatures
            .Where(creature => creature.IsPartyMember)
            .ToDictionary(creature => creature.Character.Identity.Id, _ => (IReadOnlyList<EffectId>)[]);
        var end = new CombatEndResult(outcome, Fight.State.RoundNumber, players, enemies, effectsRemoved)
        {
            ThrownTreasure = [.. Fight.State.ThrownTreasure],
            BankReturns = ReturnDisarmedWeapons(),
        };
        return new(end, [], []);
    }

    private int CountInPlay(CombatSide side) => Creatures.Count(creature => creature.Side == side && creature.IsInPlay);

    // postcbt.pas:617-638 BankPoolClone: each banked weapon, in bank order, is given back to its owner (shop.pas:100-125). An owner who
    // cannot carry it loses it.
    private IReadOnlyList<CombatBankReturn> ReturnDisarmedWeapons()
    {
        var baseItems = Fight.Items.BaseItems;
        var giver = new ShopPurchaseService(
            new ItemInventoryService(new CharacterInventoryCalculator(baseItems)), new EquipmentRecalculationService(baseItems));
        var returns = new List<CombatBankReturn>();
        foreach (var (ownerId, item) in Fight.DisarmedWeapons)
        {
            var owner = Creatures.First(creature => creature.Character.Identity.Id == ownerId).Character;
            var given = giver.GiveItemCopyToCreature(owner, item, out var copy);
            returns.Add(new(ownerId, copy ?? item, !given));
        }

        Fight.DisarmedWeapons.Clear();
        return returns;
    }

    public void Dispose() => steps.Dispose();

    private static IReadOnlyList<T> Take<T>(List<T> list)
    {
        var taken = list.ToArray();
        list.Clear();
        return taken;
    }
}
