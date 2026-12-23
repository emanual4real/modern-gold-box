using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiSpellSelectionServiceTests
{
    [Fact]
    public void ExcludesSlotZeroAndUsesThreePicksPerPriorityBand()
    {
        var character = CreateCaster();
        character.Spells.SetMemorized(0, new(SpellKind.Spell99));
        character.Spells.SetMemorized(1, new(SpellKind.CharmPersonMage));
        character.Spells.SetMemorized(2, new(SpellKind.ShockingGrasp));
        var selectedPriorities = new List<int>();
        var service = new CombatAiSpellSelectionService(
            new SequenceRandom(1, 1, 2, 2));

        var selected = service.Select(
            character,
            magicEnabled: false,
            hasEnemies: true,
            (spell, priority) =>
            {
                selectedPriorities.Add(priority);
                return spell == new SpellId(SpellKind.ShockingGrasp);
            });

        Assert.Equal(new SpellId(SpellKind.ShockingGrasp), selected);
        Assert.Equal(7, selectedPriorities[0]);
        Assert.All(selectedPriorities, priority => Assert.Equal(7, priority));
    }

    [Fact]
    public void LaterPriorityBandReducesMinimumAndCanSelect()
    {
        var character = CreateCaster();
        character.Spells.SetMemorized(1, new(SpellKind.CharmPersonMage));
        var minimumPriorities = new List<int>();
        var service = new CombatAiSpellSelectionService(
            new SequenceRandom(2, 1, 1, 1, 1, 1, 1));

        var selected = service.Select(
            character,
            magicEnabled: false,
            hasEnemies: true,
            (_, priority) =>
            {
                minimumPriorities.Add(priority);
                return priority == 6;
            });

        Assert.Equal(new SpellId(SpellKind.CharmPersonMage), selected);
        Assert.Equal([7, 7, 7, 6], minimumPriorities);
    }

    // A spent spell keeps its slot as pending (user override), and the AI
    // must not pick it (DKK combatai.pas:166).
    [Fact]
    public void SkipsSpellsWaitingToBeMemorized()
    {
        var character = CreateCaster();
        character.Spells.SetMemorized(1, new(SpellKind.CharmPersonMage), pending: true);
        var service = new CombatAiSpellSelectionService(new FixedRandom(1));

        Assert.Null(service.Select(
            character,
            magicEnabled: true,
            hasEnemies: true,
            (_, _) => true));
    }

    [Fact]
    public void PartyCasterRequiresMagicEnabled()
    {
        var character = CreateCaster(npc: 0);
        character.Spells.SetMemorized(1, new(SpellKind.CharmPersonMage));
        var service = new CombatAiSpellSelectionService(
            new FixedRandom(1));

        Assert.Null(service.Select(
            character,
            magicEnabled: false,
            hasEnemies: true,
            (_, _) => true));
        Assert.Equal(
            new SpellId(SpellKind.CharmPersonMage),
            service.Select(
                character,
                magicEnabled: true,
                hasEnemies: true,
                (_, _) => true));
    }

    private static Character CreateCaster(byte npc = 0xb3)
    {
        var identity = new CharacterIdentity(
            new(1),
            "Caster",
            Race.Human,
            CharacterClass.Mage,
            0,
            0);
        identity.SetNpc(npc);
        return new(identity, new(), new());
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                values[index++ % values.Length],
                minimumInclusive,
                maximumInclusive);
    }
}
