using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Spells;

// magic.pas (DKK line numbers): the spells that change a creature: Enlarge, Reduce, Strength, Giant Strength, Friends, Youth, the
// invisibility spells, Ray of Enfeeblement, Poison, Slow Poison, Bestow Curse, Dispel Magic, Dispel Evil, Fumble and the detection spells.
// The messages of Enlarge, Reduce, Giant Strength, Youth and Dispel Magic are printed through engine.Messages. Unimplemented: the messages
// of the other spells here (their effects pass none to AddEffectWithMessage) and CbtMap.ScrollView in Dispel Magic.
public abstract partial class SpellCaster<TCreature>
{
    // What the Strength spells ask of the game's character.

    /// <summary>charhlp.pas:AdjustForNewStrength: the effect strength when the score beats the creature's own, else null.</summary>
    protected abstract byte? NewStrength(TCreature creature, byte strength, byte exceptional);

    /// <summary>The current Strength score.</summary>
    protected abstract byte Strength(TCreature creature);

    protected abstract byte ExceptionalStrength(TCreature creature);

    private const byte EnlargeEffect = 12;
    private const byte StrengthSpellEffect = 38;
    private const byte FrostGiantStrengthEffect = 113;
    private const byte SlowPoisonHitEffect = 15;
    private const byte PoisonedEffect = 55;
    private const byte PoisonAttackEffect = 64;
    private const byte DispellingEvilEffect = 4;
    private const byte BefuddledEffect = 27;
    private const byte SlowedEffectId = 42;
    private const byte SlowPoisonSpell = 26;
    private const byte DispelEvilSpell = 73;
    private const byte FumbleSpell = 86;
    private const byte StrengthAbility = 0;
    private const byte CharismaAbility = 5;

    private void RegisterChanging()
    {
        foreach (var spell in new byte[] { 5, 11, 18, 22, 29, 77, 103 })
        {
            Register(spell, SpellDetection);
        }

        foreach (var spell in new byte[] { 30, 50, 109 })
        {
            Register(spell, SpellInvisibility);
        }

        foreach (var spell in new byte[] { 41, 46 })
        {
            Register(spell, SpellDispelMagic);
        }

        foreach (var spell in new byte[] { 44, 100 })
        {
            Register(spell, SpellBestowCurse);
        }

        Register(12, SpellEnlarge);
        Register(13, SpellReduce);
        Register(14, SpellFriends);
        Register(SlowPoisonSpell, SpellSlowPoison);
        Register(33, SpellRayOfEnfeeblement);
        Register(35, SpellStrength);
        Register(59, SpellGiantStrength);
        Register(68, SpellPoison);
        Register(DispelEvilSpell, SpellDispelEvil);
        Register(80, SpellInvisibilityToAnimals);
        Register(FumbleSpell, SpellFumble);
        Register(96, SpellYouth);
        Register(97, SpellTurnInvisible);
    }

    /// <summary>magic.pas:SpellDetection (1345) and the plain Invisibility, Ray of Enfeeblement, Bestow Curse, Invisibility to Animals and Turn Invisible: the spell's effect on its targets.</summary>
    public void SpellDetection() => ResolveCurrent(0, SpellTexts.IsAffected);

    public void SpellInvisibility() => ResolveCurrent(0, SpellTexts.Invisible);

    public void SpellRayOfEnfeeblement() => ResolveCurrent(0, SpellTexts.Weakened);

    public void SpellBestowCurse() => ResolveCurrent(0, SpellTexts.Cursed);

    public void SpellInvisibilityToAnimals() => ResolveCurrent(0, SpellTexts.Invisible);

    public void SpellTurnInvisible() => ResolveCurrent(0, SpellTexts.Invisible);

    /// <summary>
    /// magic.pas:SpellEnlarge (1401): Strength 18 with exceptional Strength 0 to 100 by caster level (levels 1 to 6), then Strength 19 to
    /// 22; a target it would not make stronger is unaffected.
    /// </summary>
    // SOURCE DEFECT: magic.pas:1405 read targets[1] with no check that there is a target; with none the Pascal reads nil (C# requires a return).
    public void SpellEnlarge()
    {
        if (First is not { } target)
        {
            return;
        }

        byte budget = 18;
        byte cost = 0;
        switch (Level)
        {
            case 1: cost = 0; break;
            case 2: cost = 1; break;
            case 3: cost = 51; break;
            case 4: cost = 76; break;
            case 5: cost = 91; break;
            case 6: cost = 100; break;
            case 7: budget = 19; break;
            case 8: budget = 20; break;
            case 9: budget = 21; break;
            default: budget = 22; break;
        }

        State.SpellBudget = budget;
        State.SpellCost = cost;
        if (NewStrength(target, budget, cost) is { } result)
        {
            engine.Messages.CreatureMessage(target, SpellTexts.Stronger, true);
            EffectEngine<TCreature>.AddEffect(
                target, EnlargeEffect, Duration(State.CurrentSpellIndex, Level), result, true);
            engine.RecalcAbility(target, StrengthAbility);
        }
        else
        {
            engine.Messages.CreatureMessage(target, SpellTexts.Unaffected, true);
        }
    }

    /// <summary>magic.pas:SpellReduce (1429): a target with Enlarge that fails its save loses the effect.</summary>
    public void SpellReduce()
    {
        if (First is { } target && State.SpellTargets.Count > 0 && !engine.Host.RollSavingThrow(target, 4, 0)
            && EffectEngine<TCreature>.Find(target, EnlargeEffect) is not null)
        {
            engine.RemoveEffect(target, EnlargeEffect);
            engine.RecalcAbility(target, StrengthAbility);
            engine.Messages.CreatureMessage(target, SpellTexts.Reduced, true);
        }
    }

    /// <summary>magic.pas:SpellFriends (1443): 2d4 as the effect's strength, and the caster's Charisma is worked out again.</summary>
    public void SpellFriends()
    {
        ResolveSpell(State.CurrentSpellIndex, engine.Roll(2, 4), true, 0, 0, SpellTexts.Friendly);
        engine.RecalcAbility(Caster, CharismaAbility);
    }

    /// <summary>
    /// magic.pas:SpellSlowPoison (1579): an animated target is dropped from the spell; a poisoned one is made Okay (at 1 hit point at least),
    /// given the spell's effect (strength 255) and the Slow Poison hit effect for 10 minutes.
    /// </summary>
    public void SpellSlowPoison()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Status == CreatureStatus.Animated)
        {
            State.SpellTargets[0] = null;
        }
        else if (EffectEngine<TCreature>.Find(target, PoisonedEffect) is not null)
        {
            GiveAHitPointIfNone(target);
            target.Character.Status = CreatureStatus.Okay;
            PutBackInPlay(target);
            ResolveSpell(State.CurrentSpellIndex, 255, true, 0, 0, SpellTexts.IsAffected);
            EffectEngine<TCreature>.AddEffect(target, SlowPoisonHitEffect, 10, 255, true);
        }
    }

    /// <summary>
    /// magic.pas:SpellStrength (1684): a bonus of 1d4 (mage), 1d6 (cleric, thief) or 1d8 (fighter, ranger, knight, paladin), the last class
    /// held deciding it, is added to the target's Strength; a fighter type past 18 gains exceptional Strength. When that beats the target's own
    /// Strength the effect goes on.
    /// </summary>
    // SOURCE DEFECT: magic.pas:1692-1706 leave `bonus` unset for a target with none of those classes (the Pascal reads whatever the stack held;
    // C# requires a value, 0 is used). The effect's strength is the bonus + 100 (1715), not the Strength AdjustForNewStrength worked out (1714), which is dropped.
    public void SpellStrength()
    {
        if (First is not { } target)
        {
            return;
        }

        bool Has(CharacterClass characterClass) => target.ClassLevel(characterClass) > 0;
        var fighterType = Has(CharacterClass.Fighter) || Has(CharacterClass.Ranger) || Has(CharacterClass.Knight) || Has(CharacterClass.Paladin);
        byte bonus = 0;
        if (Has(CharacterClass.Mage))
        {
            bonus = engine.Roll(1, 4);
        }

        if (Has(CharacterClass.Cleric) || Has(CharacterClass.Thief))
        {
            bonus = engine.Roll(1, 6);
        }

        if (fighterType)
        {
            bonus = engine.Roll(1, 8);
        }

        unchecked
        {
            var value = (byte)(Strength(target) + bonus);
            byte percentage = 0;
            if (value > 18)
            {
                if (fighterType)
                {
                    percentage = (byte)(ExceptionalStrength(target) + (value - 18) * 10);
                    if (percentage > 100)
                    {
                        percentage = 100;
                    }
                }

                value = 18;
            }

            if (NewStrength(target, value, percentage) is not null)
            {
                EffectEngine<TCreature>.AddEffect(
                    target, StrengthSpellEffect, Duration(State.CurrentSpellIndex, Level),
                    (byte)(bonus + 100), true);
                engine.RecalcAbility(target, StrengthAbility);
            }
        }
    }

    /// <summary>magic.pas:SpellGiantStrength (2108): Frost Giant Strength for 1d4 x 10 + 40 minutes, Strength 21.</summary>
    // SOURCE DEFECT: magic.pas:2111-2113 add the effect even when AdjustForNewStrength says no, with `result` left unset (the Pascal reads
    // the stack; C# requires a value, 0 is used).
    public void SpellGiantStrength()
    {
        if (First is not { } target)
        {
            return;
        }

        var adjusted = NewStrength(target, 21, 0);
        if (adjusted is not null)
        {
            engine.Messages.CreatureMessage(target, SpellTexts.Stronger, true);
        }
        var result = adjusted ?? 0;
        EffectEngine<TCreature>.AddEffect(target, FrostGiantStrengthEffect, unchecked((ushort)(engine.Roll(1, 4) * 10 + 40)), result, true);
        engine.RecalcAbility(target, StrengthAbility);
    }

    /// <summary>
    /// magic.pas:SpellPoison (2203): the spell's effect on its targets, then the caster's own target is asked whether it takes Poison Attack
    /// (effect-added effects may cancel it) and, if so, the Poison Attack handler runs on the caster.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2209-2213 read the caster's combat target without a check and pass an unset `source` to the handler; with no
    // target the Pascal reads nil (C# requires a return), and the handler's node is nil here.
    public void SpellPoison()
    {
        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0x08);
        if ((TCreature?)Caster.Target is not { } target)
        {
            return;
        }

        State.CurrentEffectId = PoisonAttackEffect;
        engine.Trigger(9, target);
        if (State.CurrentEffectId == PoisonAttackEffect)
        {
            engine.CallHandler(PoisonAttackEffect, Caster, null, false);
        }
    }

    /// <summary>magic.pas:SpellDispelEvil (2253): the caster is given Dispelling Evil, then the spell's effect goes on its targets.</summary>
    public void SpellDispelEvil()
    {
        engine.AddEffectWithMessage(
            Caster, DispellingEvilEffect, Duration(DispelEvilSpell, Level), 0, false, false, false);
        ResolveCurrent(0, SpellTexts.IsAffected);
    }

    /// <summary>
    /// magic.pas:SpellFumble (2443): a target that fails its save is befuddled, one that makes it is slowed; either way the handler of the
    /// effect that took runs, then the spell's effect goes on the targets.
    /// </summary>
    public void SpellFumble()
    {
        if (First is not { } target)
        {
            return;
        }

        State.ElementMask = 0x40;
        var effect = engine.Host.RollSavingThrow(target, 4, 0) ? SlowedEffectId : BefuddledEffect;
        engine.AddEffectWithMessage(
            target, effect, Duration(FumbleSpell, Level), 0, false, false, false,
            effect == BefuddledEffect ? SpellTexts.Clumsy : SpellTexts.SlowedText);
        if (EffectEngine<TCreature>.Find(target, effect) is not null)
        {
            engine.CallHandler(effect, target, null, false);
        }

        ResolveSpell(State.CurrentSpellIndex, 0, true, 0, 0, SpellTexts.Clumsy);
    }

    /// <summary>magic.pas:SpellYouth (2517): the caster is 1d4 + 1 years younger, and never under 18.</summary>
    public void SpellYouth()
    {
        var age = Caster.Age - (engine.Roll(1, 4) + 1);
        Caster.Age = (ushort)Math.Max(age, 18);
        engine.Messages.CreatureMessage(
            Caster, age < 18 ? SpellTexts.EighteenYearsOld : SpellTexts.Younger, true);
    }

    /// <summary>
    /// magic.pas:SpellDispelMagic (1760): each effect on each target with a strength under 255
    /// is removed on a d100 against 50, plus 5 a caster level above its low nibble and minus 2 a level below; the clouds on the 9 cells
    /// around the aimed one are dispelled the same way and then go.
    /// </summary>
    // DECIDED (user, 2026-12-25): each target is dispelled, as DQK (spellfx.c spell_dispel_magic); DKK (magic.pas:1790) took targets[1]
    // on every pass of the loop, so the first was dispelled once per target and the others never.
    // Unimplemented: CbtMap.ScrollView of the cloud.
    public void SpellDispelMagic()
    {
        State.AreaSpellActive = 1;
        var roll = Level;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } character)
            {
                continue;
            }

            var removed = false;
            foreach (var link in character.Effects.ToList())
            {
                if (link.Strength >= 255)
                {
                    continue;
                }

                State.SpellCost = (byte)(link.Strength & 0x0F);
                State.SpellBudget = unchecked(roll > State.SpellCost
                    ? (byte)((roll - State.SpellCost) * 5 + 50)
                    : roll < State.SpellCost
                        ? (byte)(50 - (State.SpellCost - roll) * 2)
                        : (byte)50);
                if (engine.Roll(1, 100) <= State.SpellBudget)
                {
                    engine.RemoveEffect(character, link.Id, link);
                    removed = true;
                }
            }

            if (removed)
            {
                engine.Messages.NameAnimation(character, true, SpellTexts.IsAffected);
            }
        }

        if (!InArena)
        {
            return;
        }

        var shapes = Shapes ?? throw new InvalidOperationException("Dispel Magic needs the arena's shapes.");
        for (var direction = 0; direction <= 8; direction++)
        {
            var x = (sbyte)State.TargetX + StepX[direction];
            var y = (sbyte)State.TargetY + StepY[direction];
            var cell = shapes.Contents(x, y).Terrain;
            var terrains = Field.Arena.Policy.SpecialTerrains;
            if (cell != terrains.StinkingCloud && cell != terrains.Cloudkill)
            {
                continue;
            }

            var count = cell == terrains.StinkingCloud ? 4 : 9;
            foreach (var cloud in Field.Clouds)
            {
                for (var index = 0; index < count; index++)
                {
                    // The source tests the cell's own count of cells, not the cloud's.
                    if (x == cloud.Cell(index).X && y == cloud.Cell(index).Y
                        && CloudDispelled(roll, cloud.CasterLevel))
                    {
                        cloud.Countdown = -1;
                    }
                }
            }
        }

        if (AreaEffects.CountDownAreaEffects(Field, true))
        {
            engine.Messages.BottomLine(RoundTexts.AirClears);
        }
    }
}
