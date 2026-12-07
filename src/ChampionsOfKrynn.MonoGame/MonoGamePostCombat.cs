using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Core.Items;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGamePostCombat
{
    private PostCombatScreenSession? session;
    private readonly InputEdgeTracker<Keys> input = new();

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Resolution.Outcome ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort SourceCombatResult =>
        session?.SourceCombatResult ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort MonstersDefeated =>
        session?.MonstersDefeated ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public bool BankFlagRaised =>
        session?.BankFlagRaised ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public void Start(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        KeyboardState keyboard,
        bool reviveZone,
        bool duel,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null)
    {
        session = new(
            party,
            combat,
            combatants,
            duel: duel,
            reviveZone: reviveZone,
            suppressLootItems: suppressLootItems,
            itemCatalog: itemCatalog);
        input.Reset(keyboard.GetPressedKeys());
    }

    public void Reset()
    {
        session = null;
        input.Reset([]);
    }

    public void Update(KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (session is not null &&
            input.IsPressed(Keys.Enter))
        {
            session.Activate();
        }
    }

    public void Draw(MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        screen.Write(
            2,
            1,
            14,
            0,
            "POST COMBAT");
        screen.Write(
            2,
            3,
            10,
            0,
            $"OUTCOME {session.Resolution.Outcome}");
        screen.Write(
            2,
            4,
            7,
            0,
            $"ROUNDS {session.Combat.Rounds.Count}  " +
            $"REMOVED {session.Resolution.RemovedMembers.Count}");
        var row = 6;
        foreach (var line in session.MemberLines)
        {
            screen.Write(
                2,
                row++,
                7,
                0,
                Truncate(line, 36));
        }
        row++;
        foreach (var award in session.ExperienceAwards)
        {
            screen.Write(
                2,
                row++,
                10,
                0,
                $"ID {award.Key.Value} XP +{award.Value}");
        }
        foreach (var message in session.NpcShareMessages)
        {
            if (row >= 20)
            {
                break;
            }
            screen.Write(
                2,
                row++,
                14,
                0,
                Truncate(message, 36));
        }
        screen.Write(
            2,
            22,
            10,
            0,
            session.Resolution.PartyDestroyed
                ? "THE PARTY HAS FALLEN."
                : session.Resolution.PartyFled
                    ? "THE PARTY ESCAPED."
                    : "THE PARTY SURVIVED.");
        screen.Write(
            2,
            24,
            8,
            0,
            "ENTER CONTINUE");
    }

    private static string Truncate(
        string value,
        int maximum) =>
        value.Length <= maximum
            ? value
            : value[..maximum];
}
