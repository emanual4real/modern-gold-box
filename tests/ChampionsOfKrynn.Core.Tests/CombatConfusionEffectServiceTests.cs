using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatConfusionEffectServiceTests
{
    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void ConfusionSaveReadsOwnAlignmentForProtectionFromEvil(
        sbyte alignment,
        bool cured)
    {
        // effhndlr.pas:1105 RollSavingThrow(creature, 4, 254) runs from
        // condition 21 on the creature's own turn, so curChar is the
        // confused creature (combat.pas:204, 213); EffProtEvil
        // (effhndlr.pas:809-815) adds 2 when it is itself evil. Roll 90 is
        // the 'is enraged' branch (lines 1101-1105), which changes nothing.
        var combatant = new CombatantState(
            new Character(
                new CharacterIdentity(new(1), "Confused", Race.Human,
                    CharacterClass.Fighter, 0, alignment),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Appearance = new() { IconDimensions = 1 },
            },
            CombatSide.Player,
            new(2, 2),
            true);
        var session = new CombatSession([combatant], new FixedRandom(1));
        session.Start();
        combatant.Character.SavingThrows.Set(4, 10);
        combatant.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Confusion, 5, 1, 0));

        new CombatConfusionEffectService(new SequenceRandom(90, 10))
            .Trigger(session, combatant);

        Assert.Equal(
            cured,
            !combatant.Character.HasEffect(KnownEffectIds.Confusion));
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
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
