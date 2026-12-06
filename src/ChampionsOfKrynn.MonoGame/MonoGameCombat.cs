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

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Outcome ??
        throw new InvalidOperationException(
            "Combat has not produced an outcome.");

    public CombatEncounterResult Result =>
        session?.Result ??
        throw new InvalidOperationException(
            "Combat has not produced a result.");

    public IReadOnlyList<CombatantState> Combatants =>
        session?.Combatants ??
        throw new InvalidOperationException(
            "Combat has not started.");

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
    }

    public void Reset()
    {
        session = null;
        previousKeyboard = default;
    }

    public void Update(KeyboardState keyboard)
    {
        if (session is null)
        {
            return;
        }
        if (session.Completed)
        {
            if (Pressed(keyboard, Keys.Up))
            {
                session.MoveAction(-1);
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.MoveAction(1);
            }
        }
        else if (session.Options.Count > 0)
        {
            if (Pressed(keyboard, Keys.Up))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.MoveSelection(1);
            }
        }
        if (Pressed(keyboard, Keys.Enter))
        {
            session.Activate();
        }
        if (Pressed(keyboard, Keys.Escape))
        {
            session.Cancel();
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
            2,
            10,
            0,
            session.Current is { } current
                ? $"ROUND {session.Round}  " +
                  $"TURN {current.Character.Identity.Name}"
                : session.Round > 0
                    ? $"ROUND {session.Round}"
                    : "ENCOUNTER READY");
        if (session.Result is { } result)
        {
            screen.Write(
                2,
                3,
                10,
                0,
                $"OUTCOME {result.Outcome.Outcome}  " +
                $"P{result.Outcome.PlayerSurvivors}/" +
                $"E{result.Outcome.EnemySurvivors}");
            screen.Write(
                2,
                4,
                7,
                0,
                $"ROUNDS {result.Rounds.Count}  " +
                $"ACTIONS {result.Actions.Count}");
            screen.Write(
                2,
                17,
                7,
                0,
                $"{session.ActionSelection + 1,3}/" +
                $"{result.Actions.Count,-3} " +
                Truncate(session.ActionSummary, 30));
        }
        else
        {
            screen.Write(
                2,
                4,
                10,
                0,
                $"ENEMIES {session.EnemyCount}");
        }
        if (session.Combatants.Count > 0)
        {
            DrawBattlefield(screen);
        }
        if (!session.Completed && session.Options.Count > 0)
        {
            DrawOptions(screen);
        }
        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(session.Status, 36));
        screen.Write(
            2,
            24,
            8,
            0,
            session.Completed
                ? "UP/DOWN LOG  ENTER CONTINUE"
                : session.Options.Count > 0
                    ? "UP/DOWN SELECT  ENTER ACTIVATE  ESC BACK"
                    : "ENTER CONTINUE");
    }

    private void DrawBattlefield(MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        const int width = 34;
        const int height = 10;
        var cells = new char[width, height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                cells[x, y] = ' ';
            }
        }
        foreach (var combatant in session.Combatants)
        {
            var x = Math.Min(
                width - 1,
                combatant.Position.X * width /
                (CombatPosition.MaximumX + 1));
            var y = Math.Min(
                height - 1,
                combatant.Position.Y * height /
                (CombatPosition.MaximumY + 1));
            cells[x, y] = combatant.IsPartyMember
                ? '@'
                : combatant.Character.InPlay
                    ? '#'
                    : 'x';
        }
        for (var y = 0; y < height; y++)
        {
            var row = new string(
                Enumerable.Range(0, width)
                    .Select(x => cells[x, y])
                    .ToArray());
            screen.Write(
                3,
                6 + y,
                7,
                0,
                row);
        }
        screen.Write(
            2,
            16,
            10,
            0,
            " @ PARTY  # ENEMY  x DOWN");
    }

    private void DrawOptions(MonoGameTextScreen screen)
    {
        for (var index = 0;
             index < session!.Options.Count;
             index++)
        {
            var selected = index == session.Selection;
            screen.Write(
                3,
                17 + index,
                selected ? (byte)0 : (byte)10,
                selected ? (byte)15 : (byte)0,
                Truncate(session.Options[index], 34));
        }
    }

    private bool Pressed(
        KeyboardState keyboard,
        Keys key) =>
        keyboard.IsKeyDown(key) &&
        previousKeyboard.IsKeyUp(key);

    private static string Truncate(
        string value,
        int maximum) =>
        value.Length <= maximum
            ? value
            : value[..maximum];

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
