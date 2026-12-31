using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Deities;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas (DKK): the shared casting core with DKK's spell table, screens and items, and the spell families only DKK's code holds
/// so far.
/// </summary>
/// <param name="engine">The effect engine.</param>
/// <param name="attackRoll">FxEngine.AttackRoll(attacker, defender, defender's armor class): the roll Fireball-like spells (range 255) make.</param>
/// <param name="isNextToEnemy">CharHlp.CountTargets(creature, 1, False) > 0: an enemy is adjacent.</param>
public sealed partial class SpellCaster(EffectEngine engine, Func<RoundCreature, RoundCreature, bool> attackRoll, Func<RoundCreature, bool> isNextToEnemy)
    : Krynn.Core.Combat.Spells.KrynnSpellCaster<RoundCreature>(engine)
{
    /// <summary>
    /// magic.pas:1028-1036: the caster takes its second pose as the spell goes out (SetCreatureFacing(caster, direction, 1, 0)); the screen shows it.
    /// </summary>
    // Unimplemented: the turn toward the aimed cell before the pose (magic.pas:1032-1036). SetCreatureFacing also sets combat.direction, so a
    // caster keeps its old facing, which flanking and rear attacks read.
    public Action<RoundCreature>? Posed { get; set; }

    /// <summary>The bolt of a spell going from the caster to its target (magic.pas:1033-1062, 1253-1262), for the screen to show.</summary>
    public Action<MissileFlight>? Flew { get; set; }

    // magic.pas:1033-1062: the bolt to the aimed cell, then the burst of an area spell. The caster keeps the pose of the cast.
    // magic.pas:1033-1034 (and 1262-1264): the bolt is shown before the spell's rules run.
    private void ShowBolt(byte spellId)
    {
        if (Flew is null)
        {
            return;
        }
        if (MissileFlight.PlanSpell(spellId, Caster.X, Caster.Y, State.TargetX, State.TargetY, InDungeon) is { } flight)
        {
            Flew(flight);
        }
    }

    protected override ModernGoldBox.Core.Combat.Spells.CastSpellRow Row(byte spell)
    {
        var row = SpellTable.Get(spell) ?? default;
        return new(row.Range, row.SaveEffect, row.SaveType, row.EffectId, row.CampTarget);
    }

    protected override ushort Duration(byte spell, byte casterLevel) => SpellRules.CalcSpellDuration(spell, casterLevel, engine.Roll);

    protected override bool AttackRoll(RoundCreature attacker, RoundCreature defender) => attackRoll(attacker, defender);

    protected override bool IsNextToEnemy(RoundCreature creature) => isNextToEnemy(creature);

    protected override void AnnounceCast(byte spell)
    {
        CombatMessageRules.PrintCastSpellMessage(engine.Messages, Caster, Magic.SpellNames.Get(spell), SaysCast);
        Posed?.Invoke(Caster);
        ShowBolt(spell);
    }

    protected override void ShowNextBolt(byte spell, RoundCreature caster, RoundCreature target)
    {
        if (Flew is not null
            && MissileFlight.PlanSpell(spell, caster.X, caster.Y, target.X, target.Y, InDungeon, withBurst: false) is { } flight)
        {
            Flew(flight);
        }
    }

    protected override bool UncurseItem(RoundCreature target)
    {
        var items = target.Character.Items.ToList();
        var at = items.FindIndex(item => item.Cursed);
        if (at < 0)
        {
            return false;
        }

        items[at] = items[at].With(_w => { _w.Equipped = false; });
        target.Character.Items = items;
        if (items[at].Special > 0x7F)
        {
            engine.CallItemHandler(target, items[at], true);
            for (var ability = 0; ability <= 5; ability++)
            {
                engine.RecalcAbility(target, ability);
            }
        }

        return true;
    }

    protected override void RegisterGameSpells()
    {
        Register(4, SpellCharmPersonOrMammal);
        foreach (var spell in new byte[] { 10, 106 })
        {
            Register(spell, SpellCharmPerson);
        }

        RegisterMonsterAttacks();
    }

    /// <summary>magic.pas:SpellCharmPersonOrMammal: a person (any race but monster) or a monster with flag $10 is charmed for the caster's side.</summary>
    public void SpellCharmPersonOrMammal()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Identity.Race < Race.Monster || (target.Character.Identity.TypeFlags & 0x10) != 0)
        {
            ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, CombatMessageText.Charmed);
            RunHandlerIfAffected(target, Charm);
        }
        else
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.NotCharmed, true);
        }
    }

    /// <summary>magic.pas:SpellCharmPerson: a monster without the charmable flag ($02), or one bigger than one combat cell, is unaffected.</summary>
    public void SpellCharmPerson()
    {
        if (First is not { } target)
        {
            return;
        }

        var identity = target.Character.Identity;
        if ((identity.Race == Race.Monster && (identity.TypeFlags & 0x02) == 0) || target.Character.Appearance.IconDimensions > 1)
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.Unaffected, true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, CombatMessageText.CharmedText);
        RunHandlerIfAffected(target, Charm);
    }

    protected override CharacterClass ClassOf(RoundCreature creature) => creature.Character.Identity.CharacterClass;

    protected override byte SaveAgainstSpells(RoundCreature creature) => creature.Character.Combat.SavingThrows[4];

    protected override void SetSaveAgainstSpells(RoundCreature creature, byte value)
    {
        var saves = creature.Character.Combat.SavingThrows.ToArray();
        saves[4] = value;
        creature.Character.Combat.SavingThrows = saves;
    }

    protected override ICombatField<RoundCreature> Field => engine.Combat;

    protected override void ReturnFromStone(RoundCreature target)
    {
        target.Character.Enabled = true;
        target.Character.HitPoints.Current = 1;
    }

    protected override byte? NewStrength(RoundCreature creature, byte strength, byte exceptional) =>
        StrengthEffects.AdjustForNewStrength(creature.Character, strength, exceptional);

    protected override byte Strength(RoundCreature creature) => creature.Character.Abilities[(int)AbilityIndex.Strength].Current;

    protected override byte ExceptionalStrength(RoundCreature creature) => creature.Character.ExceptionalStrength;

    protected override IEnumerable<RoundCreature> AllCreatures => engine.Services.Creatures;

    protected override bool HealsBonus(RoundCreature caster) => DeityRules.HealsBonus(caster.Character.Identity.Deity);

    protected override int BaseConstitution(RoundCreature target) => target.Character.Abilities[Constitution].Base;

    protected override void BringBackAtFullHitPoints(RoundCreature target)
    {
        target.Character.Enabled = true;
        target.Character.HitPoints.Current = target.Character.HitPoints.Maximum;
    }

    protected override void RaiseWithOneHitPoint(RoundCreature target)
    {
        var abilities = target.Character.Abilities.ToArray();
        abilities[Constitution] = abilities[Constitution].With(_w => { _w.Base = (byte)(abilities[Constitution].Base - 1); });
        target.Character.Status = CreatureStatus.Okay;
        target.Character.Enabled = true;
        target.Character.Abilities = abilities;
        engine.RecalcAbility(target, Constitution);
        target.Character.HitPoints.Current = 1;
    }

    protected override void GiveAHitPointIfNone(RoundCreature target)
    {
        if (target.Character.HitPoints.Current == 0)
        {
            target.Character.HitPoints.Current = 1;
        }
    }

    protected override void PutBackInPlay(RoundCreature target) => target.Character.Enabled = true;

    /// <summary>
    /// magic.pas:SpellRestoration (1459-): gives back one lost level, in the class that needs the least experience for it, with a share
    /// of the lost hit points; experience returns to the old total when that was the only lost level.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas:1478-1481 read the experience table at level + 1 (up to 19) for a class at level 18 or 17,
    // beyond the table's 18 levels; the table's -1 entries are read where it ends, and an index past it is taken as -1.
    public override void SpellRestoration()
    {
        if (First is not { } target)
        {
            return;
        }

        var character = target.Character;
        var levels = character.Progression.ClassLevels.ToArray();
        var oldLevels = character.Progression.OldClassLevels;
        var bestIndex = 17;
        long bestValue = ClassTables.ClassProgression[5].Experience[12];
        var active = oldLevels.Take(8).Count(level => level > 0);
        var anyModes = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] >= oldLevels[index])
            {
                continue;
            }

            anyModes = unchecked((byte)(anyModes + (byte)(oldLevels[index] - levels[index])));
            var row = ClassTables.ClassProgression[ClassCalculator.ClassSuborderIndex(character, (byte)index)];
            var at = levels[index] - 1;
            var needed = at >= 0 && at < row.Experience.Length ? row.Experience[at] : -1;
            if (needed <= bestValue)
            {
                bestValue = needed;
                bestIndex = index;
            }
        }

        if (bestIndex != 17)
        {
            var hit = character.HitPoints;
            if (hit.Maximum < hit.OldMaximum)
            {
                unchecked
                {
                    var share = (byte)((hit.OldMaximum - hit.Maximum) / anyModes);
                    var reduction = (byte)((levels[bestIndex] + 1 < ClassTables.FirstFixedHpLevel[bestIndex]
                        ? ClassCalculator.ClassConAdj(character, (byte)bestIndex) / active
                        : 0));
                    hit = hit.With(_w => {
                        _w.Current = (byte)(hit.Current + share);
                        _w.BaseMaximum = (byte)(hit.BaseMaximum + (byte)(share - reduction));
                        _w.Maximum = (byte)(hit.Maximum + share);
                     });
                }
            }

            levels[bestIndex]++;
            character.HitPoints = hit;
            character.Progression.ClassLevels = levels;
            ClassCalculator.RecalcClassStats(character, engine.Services.ItemTable);
            var experience = anyModes == 1 && character.Progression.Experience < character.Progression.OldExperience
                ? character.Progression.OldExperience
                : (int)bestValue;
            character.Progression.Experience = experience;
        }

        character.Progression.LevelUpReady = CharacterRules.CanLevelUp(character) ? (byte)1 : (byte)0;
    }
}
