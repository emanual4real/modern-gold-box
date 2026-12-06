using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Combat;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCombat
{
    private CombatScreenSession? session;
    private KeyboardState previousKeyboard;
    private string combatStatus = "PRESS ENTER TO BEGIN COMBAT";

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Outcome ??
        throw new InvalidOperationException(
            "Combat has not produced an outcome.");

    public void Start(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog? catalog,
        KeyboardState keyboard)
    {
        session = new(
            party,
            encounter,
            catalog ?? new SyntheticCreatureCatalog(),
            new SystemRandom());
        previousKeyboard = keyboard;
        combatStatus = "PRESS ENTER TO BEGIN COMBAT";
    }

    public void Reset()
    {
        session = null;
        previousKeyboard = default;
        combatStatus = "PRESS ENTER TO BEGIN COMBAT";
    }

    public void Update(KeyboardState keyboard)
    {
        if (session is not null &&
            Pressed(keyboard, Keys.Enter))
        {
            session.Activate();
            combatStatus = session.Completed
                ? "COMBAT COMPLETE  ENTER TO CONTINUE"
                : "COMBAT IN PROGRESS";
        }
        previousKeyboard = keyboard;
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
            "ECL COMBAT");
        screen.Write(
            2,
            4,
            10,
            0,
            $"ENEMIES {session.EnemyCount}");
        if (session.Result is { } result)
        {
            screen.Write(
                2,
                6,
                13,
                0,
                $"OUTCOME {result.Outcome.Outcome}");
            screen.Write(
                2,
                8,
                7,
                0,
                $"ROUNDS {result.Rounds.Count}");
            screen.Write(
                2,
                9,
                7,
                0,
                $"ACTIONS {result.Actions.Count}");
        }
        screen.Write(
            2,
            22,
            10,
            0,
            combatStatus);
    }

    private bool Pressed(
        KeyboardState keyboard,
        Keys key) =>
        keyboard.IsKeyDown(key) &&
        previousKeyboard.IsKeyUp(key);

    private sealed class SyntheticCreatureCatalog :
        IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            new(
                new(
                    new(1_000 + encounterIndex),
                    $"Creature {creatureId}",
                    Race.Monster,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CreatureId = creatureId,
                },
                new(),
                new())
            {
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 8,
                MaximumHitPoints = 8,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 6,
                    ExperienceAward = 100,
                    RolledHitPoints = 8,
                },
            };
    }
}
