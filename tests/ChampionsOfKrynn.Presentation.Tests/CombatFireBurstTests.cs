using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// EH-12 (user, 2026-12-25): DKK's ScatterCombatIcon (charhlp.pas:1808-1853,
/// DKK), radius 1, about an immolating creature.
/// </summary>
public sealed class CombatFireBurstTests
{
    [Fact]
    public void EachRingAddsItsPicturesAroundTheCell()
    {
        // Line 1832: radius * 3 + 1 rings; line 1834: 2 * ring - 1 pictures.
        var burst = CombatFireBurst.Plan(new(10, 10), 7, 7, new Fixed(0));

        Assert.Equal(4 * CombatFireBurst.RingSeconds, CombatFireBurst.Seconds, 6);
        Assert.Equal(
            [1, 4, 9, 16],
            Enumerable.Range(0, 4).Select(ring =>
                burst.PicturesAt((ring + 0.5) * CombatFireBurst.RingSeconds).Count()));
        // Angle 0: ring r lies r thirds right of the middle cell (third 9).
        Assert.Equal(new(10, 9, 0, false), burst.PicturesAt(0).Single());
        Assert.Equal(16, burst.PicturesAt(10).Count());
        Assert.Equal(13, burst.PicturesAt(10).Max(picture => picture.ThirdX));
    }

    [Fact]
    public void PicturesOutsideTheViewAreLeftOut()
    {
        // The cell at the arena's right edge is the view's last column
        // (third 18), so every picture to its right is dropped (line 1839).
        var burst = CombatFireBurst.Plan(new(6, 3), 0, 0, new Fixed(0));

        Assert.Empty(burst.PicturesAt(10));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(2, 1, false)]
    [InlineData(3, 1, true)]
    public void ThePictureIsOneOfTheFourPoses(int pick, byte half, bool mirror)
    {
        // Lines 1818-1821.
        var picture = CombatFireBurst
            .Plan(new(10, 10), 7, 7, new Fixed(pick))
            .PicturesAt(0)
            .Single();

        Assert.Equal((half, mirror), (picture.Half, picture.Mirror));
    }

    [Fact]
    public void TheEventBecomesAStepWithTheFireballSound()
    {
        var creature = new CharacterId(1);

        var step = Assert.Single(CombatAttackMessageBuilder.Build(
            [new CombatFireBurstEvent(creature)],
            _ => "Fire Minion",
            _ => true,
            3));

        Assert.Equal(creature, step.FireBurst);
        Assert.Equal(KrynnSoundCommands.Fireball, step.SoundCommand);
        Assert.Equal(CombatFireBurst.Seconds, step.Seconds, 6);
    }

    // Decision MG-11: the fireballs strew the fire picture, Ice Storm and the clouds the sparkles; 3 * radius + 1 rings.
    [Theory]
    [InlineData(SpellKind.Fireball, 3, CombatIconSlot.DamageFlash, 10)]
    [InlineData(SpellKind.IceStorm, 2, CombatIconSlot.EffectFlash, 7)]
    [InlineData(SpellKind.StinkingCloud, 1, CombatIconSlot.EffectFlash, 4)]
    public void ASpellBurstBecomesAStep(SpellKind spell, int radius, byte slot, int rings)
    {
        var step = Assert.Single(CombatAttackMessageBuilder.Build(
            [new CombatSpellPresentationEvent(new(
                SpellPresentationEventKind.Burst,
                new(1),
                new(spell),
                Destination: new CombatPosition(8, 5),
                BurstRadius: radius))],
            _ => "Mage",
            _ => false,
            3));

        Assert.Equal(new CombatSpellBurstCue(new(8, 5), radius, slot), step.SpellBurst);
        Assert.Equal(KrynnSoundCommands.Fireball, step.SoundCommand);
        Assert.Equal(rings * CombatFireBurst.RingSeconds, step.Seconds, 6);
    }

    private sealed class Fixed(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
