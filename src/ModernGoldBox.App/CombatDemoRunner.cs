using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Console.Combat;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Engine;

namespace ModernGoldBox.App;

public static class CombatDemoRunner
{
    public static void Run(
        ICombatPresentation? presentation = null)
    {
        var player = CreateCombatant(
            1,
            "Demo fighter",
            new(1, 1),
            CombatSide.Player,
            20);
        var enemy = CreateCombatant(
            2,
            "Goblin",
            new(4, 1),
            CombatSide.Enemy,
            6);
        player.InitiativeModifier = 5;
        player.SetPrimaryWeapon(new(2, 1, 8));
        enemy.SetPrimaryWeapon(new(2, 1, 6));
        var combat = new CombatSession(
            [player, enemy],
            new SystemRandom(),
            roundLimit: 5,
            arenaMap: new FlatArena());
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new SystemRandom()));

        var result = coordinator.Run(combat, new(MaximumRounds: 5));
        (presentation ??
            new ConsoleCombatPresentation(Console.Out))
            .WriteEncounter(result);
    }

    private static CombatantState CreateCombatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side,
        byte hitPoints) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    name,
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FlatArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
