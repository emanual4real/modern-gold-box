using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Magic;
using Xunit;

namespace PoolOfRadiance.Core.Tests;

/// <summary>The game's affect handlers (OVL12.PAS) and hook lists (OVL24.PAS:145-328).</summary>
public sealed class PoolEffectEngineTests
{
    private const byte Fire = 0x01;
    private const byte Electricity = 0x04;
    private const byte Magic = 0x08;

    internal sealed class Rolls(params int[] values) : IRandom
    {
        private readonly Queue<int> queue = new(values);

        public int Next(int minimumInclusive, int maximumInclusive) =>
            queue.Count > 0 ? queue.Dequeue() : minimumInclusive;
    }

    internal sealed class Fight : IPoolEffectHost, ICombatMessages<PoolCreature>, IPoolSpellHost
    {
        public List<string> Log { get; } = [];
        public List<PoolCreature> Creatures { get; } = [];
        public bool Saves { get; set; }

        public int FirstFormHits { get; set; }

        public List<(PoolCreature Target, int Form, int Rolls, int Sides, int Attacks, bool FromBehind)> Attacks { get; } = [];

        public void AttackWithForm(
            PoolCreature attacker, PoolCreature target, int form, byte rolls, byte sides, byte attacks, bool fromBehind) =>
            Attacks.Add((target, form, rolls, sides, attacks, fromBehind));
        public byte Apart { get; set; } = 1;
        public Item? Weapon { get; set; }
        public byte Level { get; set; } = 11;
        public bool Room { get; set; } = true;

        public bool InCombat => true;
        public int RoundNumber => 1;
        public IEnumerable<PoolCreature> Party => Creatures;
        public byte CasterLevel(byte spell) => Level;
        public bool InRange(PoolCreature carrier, byte range, PoolCreature creature) => range >= Apart;
        public void RemoveSpell(PoolCreature creature, byte spell) => Log.Add($"forget {spell}");
        public void EndActions(PoolCreature creature) => Log.Add("end");
        public void InflictDamage(PoolCreature creature, byte damage) => PoolDamageRules.Hurt(creature.Member, damage);
        public void CreatureDowned(PoolCreature creature) => Log.Add("falls");
        public void RecalcStats(PoolCreature creature) => Log.Add("recalc");
        public byte WeaponPlus(PoolCreature creature) => (byte)(Weapon?.Plus ?? 0);
        public DamagingWeaponInfo? FindDamagingWeapon(PoolCreature creature) =>
            Weapon is { } item ? new(item.Plus, 0) : null;
        public IReadOnlyList<PoolCreature> BuildTargetList(PoolCreature seeker, byte range) => [seeker];
        public bool RollSavingThrow(PoolCreature creature, byte saveType, byte modifier)
        {
            Log.Add($"save {saveType} {(sbyte)modifier}");
            return Saves;
        }

        public byte Distance(PoolCreature creature, PoolCreature? target) => Apart;
        public void ShowImmolation(PoolCreature creature) { }
        public EffectSpellInfo? Spell(byte spell) => null;
        public bool HasSpiritualHammer(PoolCreature creature) => false;
        public void RemoveSpiritualHammer(PoolCreature creature) { }
        public bool GiveSpiritualHammer(PoolCreature creature) => true;
        public Item? ReadiedWeapon(PoolCreature creature) => Weapon;
        public Item? AttackItem(PoolCreature creature) => Weapon;
        public byte IndexOf(PoolCreature creature) => (byte)Creatures.IndexOf(creature);
        public PoolCreature? CreatureAt(byte index) => index < Creatures.Count ? Creatures[index] : null;
        public int SideCount(int side) => Creatures.Count(c => (int)c.Side == side);
        public bool Revive(PoolCreature creature, byte hitPoints)
        {
            Log.Add($"revive {hitPoints}");
            return Room;
        }

        public void Leave(PoolCreature creature) => Log.Add("leaves");
        public bool CanGazeAt(PoolCreature creature, PoolCreature target) => true;
        public void ShowRay(PoolCreature from, PoolCreature to, bool acid) =>
            Log.Add($"ray {from.Member.Name} {to.Member.Name}{(acid ? " acid" : "")}");

        public void CreatureMessage(PoolCreature creature, string text, bool pause) => Log.Add(text);
        public void NameAnimation(PoolCreature creature, bool effect, string text) => Log.Add(text);
        public void SpellLine(string text) => Log.Add(text);

        IReadOnlyList<PoolCreature> IPoolSpellHost.Creatures => Creatures;
        public ICombatField<PoolCreature> Field => throw new NotSupportedException();
        public bool Hit { get; set; } = true;
        public bool AttackRoll(PoolCreature attacker, PoolCreature defender) => Hit;
        public bool IsNextToEnemy(PoolCreature creature) => creature.Member.Name == "BESET";
        public bool Place(PoolCreature creature) => Room;

        public void ClearCloud(PoolCreature owner, byte data) => Log.Add($"clear {data}");
        public byte TrackCloud(PoolCreature owner, SpellCloud<PoolCreature> cloud, byte level) => level;

        public PoolCreature Add(CombatSide side = CombatSide.Player, string name = "ONE", byte hitPoints = 30)
        {
            var member = new PoolCharacter
            {
                Name = name, Race = Race.Human, CurrentHitPoints = hitPoints, MaximumHitPoints = hitPoints,
            };
            member.Abilities[(int)Ability.Strength] = 12;
            member.Abilities[(int)Ability.Charisma] = 12;
            var creature = new PoolCreature(member) { Side = side };
            Creatures.Add(creature);
            return creature;
        }
    }

    private static PoolEffectEngine Engine(Fight fight, params int[] rolls) =>
        new(fight, new Rolls(rolls)) { Messages = fight };

    private static void Give(PoolCreature creature, byte number, byte data = 0, byte onRemove = 0) =>
        creature.Member.Effects.Add(new Effect(PoolEffectTables.Id(number), 10, data, onRemove));

    private static bool Has(PoolCreature creature, byte number) => PoolEffectEngine.Affect(creature, number) is not null;

    // Runs one affect's handler, as CallAffectHandler does.
    private static void Run(PoolEffectEngine engine, byte number, PoolCreature creature, bool removed = false) =>
        engine.CallHandler(PoolEffectTables.Id(number), creature, PoolEffectEngine.Affect(creature, number), removed);

    private static Item Weapon(sbyte plus = 0, byte type = 1, byte lastName = 0) =>
        new("", type, [0, 0, lastName], plus, 0, true, 0, false, 0, 1, 0, 0, 0, 0, null);

    // OVL13.PAS:2036-2051, RakeAttack: two of 2d4 when both of the first attacks hit.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void ACatRakesAfterBothClaws(int hits, int rakes)
    {
        var fight = new Fight { FirstFormHits = hits };
        var creature = fight.Add();
        var foe = fight.Add(CombatSide.Enemy);
        creature.Target = foe;
        Give(creature, 0x49);

        Run(Engine(fight), 0x49, creature);

        Assert.Equal(rakes, fight.Attacks.Count);
        Assert.All(fight.Attacks, attack => Assert.Equal((foe, 2, 2, 4, 2, false), attack));
    }

    // OVL13.PAS:2063-2091, ForcedAttack: one of 3d4 from behind at the one it holds; let go when the holder falls.
    [Fact]
    public void AHolderStrikesItsCaptiveUntilItFalls()
    {
        var fight = new Fight();
        var creature = fight.Add();
        var foe = fight.Add(CombatSide.Enemy);
        Give(creature, 0x4A, data: fight.IndexOf(foe), onRemove: 1);
        Give(foe, 0x3A);
        var engine = Engine(fight);

        Run(engine, 0x4A, creature);

        Assert.Equal((foe, 1, 3, 4, 1, true), Assert.Single(fight.Attacks));
        Assert.True(Has(creature, 0x4A));

        creature.Member.Status = CreatureStatus.Dead;
        Run(engine, 0x4A, creature);

        Assert.False(Has(creature, 0x4A));
        Assert.False(Has(foe, 0x3A));
        Assert.Single(fight.Attacks);
    }

    // OVL12.PAS:1499-1529, GazeStonesTarget: a failed stone save stones; a mirror (name $76) turns a reflectable gaze back.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStoningGazeIsTurnedBackByAMirror(bool mirror)
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy, "BASILISK");
        var foe = fight.Add(name: "ANN");
        creature.Target = foe;
        Give(creature, 0x53);
        Give(creature, 0x7F);
        if (mirror)
        {
            foe.Member.Items.Add(Weapon(lastName: 0x76));
        }

        Run(Engine(fight), 0x53, creature);

        Assert.Equal(mirror ? CreatureStatus.Stoned : CreatureStatus.Okay, creature.Member.Status);
        Assert.Equal(mirror ? CreatureStatus.Okay : CreatureStatus.Stoned, foe.Member.Status);
        Assert.Contains("ray BASILISK ANN", fight.Log);
        Assert.Equal(mirror, fight.Log.Contains("ray ANN BASILISK"));
    }

    // OVL12.PAS:2125-2145, SpitAcidAtTarget: on 25 or less of 1d100, within 3, for 8d4, once.
    [Theory]
    [InlineData(25, 1, true)]
    [InlineData(26, 1, false)]
    [InlineData(25, 4, false)]
    public void AcidIsSpatOnce(int roll, byte distance, bool spits)
    {
        var fight = new Fight { Apart = distance };
        var creature = fight.Add(CombatSide.Enemy, "BEETLE");
        var foe = fight.Add(name: "ANN");
        creature.Target = foe;
        Give(creature, 0x79);
        Give(creature, 0x50);

        Run(Engine(fight, roll), 0x79, creature);

        Assert.Equal(spits ? 22 : 30, foe.Member.CurrentHitPoints);
        Assert.Equal(spits, fight.Log.Contains("ray BEETLE ANN acid"));
        Assert.Equal(!spits, Has(creature, 0x79));
        Assert.Equal(!spits, Has(creature, 0x50));
    }

    // OVL12.PAS, RaiseAttackAndMorale and LowerAttackAndMorale: 5 morale and 1 on the roll; morale stops at 0.
    [Theory]
    [InlineData(0x01, 3, 8, 1)]
    [InlineData(0x02, 3, 0, -1)]
    public void BlessAndCurseMoveMoraleAndTheRoll(byte number, byte morale, byte after, int roll)
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, number);
        var engine = Engine(fight);
        engine.State.MoraleValue = morale;

        engine.Trigger(10, creature);

        Assert.Equal(after, engine.State.MoraleValue);
        Assert.Equal(roll, engine.CurrentAttackRoll);
    }

    // OVL12.PAS, ShiftAttackToSaveVsEvil and VsGood: against the attacker's alignment, 2 on the save and 2 off the roll.
    [Theory]
    [InlineData(0x08, Alignment.NeutralEvil, 2)]
    [InlineData(0x08, Alignment.NeutralGood, 0)]
    [InlineData(0x09, Alignment.ChaoticGood, 2)]
    [InlineData(0x09, Alignment.TrueNeutral, 0)]
    public void ProtectionGoesByTheAttackersAlignment(byte number, Alignment alignment, int change)
    {
        var fight = new Fight();
        var creature = fight.Add();
        var attacker = fight.Add(CombatSide.Enemy);
        attacker.Member.Alignment = alignment;
        Give(creature, number);
        var engine = Engine(fight);
        engine.State.CurrentCreature = attacker;

        engine.Trigger(12, creature);

        Assert.Equal((byte)change, engine.State.CurrentSaveRoll);
        Assert.Equal(-change, engine.CurrentAttackRoll);
    }

    // OVL12.PAS:596-603: the veto, and the 4 off (user, 2026-12-29), need an attacker without detect invisibility ($18).
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void InvisibilityVetoesUnlessDetected(bool detects, bool refused)
    {
        var fight = new Fight();
        var creature = fight.Add();
        var attacker = fight.Add(CombatSide.Enemy);
        Give(creature, 0x19);
        if (detects)
        {
            Give(attacker, 0x18);
        }

        var engine = Engine(fight);
        engine.State.CurrentCreature = attacker;

        engine.Trigger(16, creature);

        Assert.Equal(refused, engine.State.TargetRefused);
        Assert.Equal(detects ? 0 : -4, engine.CurrentAttackRoll);
    }

    // OVL12.PAS, SetAttackMissIfTurnPending: once the initiative is spent (user, 2026-12-29).
    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, -1)]
    public void BlinkingAvoidsAttacksAfterItsTurn(int initiative, int roll)
    {
        var fight = new Fight();
        var creature = fight.Add();
        creature.Initiative = (sbyte)initiative;
        Give(creature, 0x25);
        var engine = Engine(fight);

        engine.Trigger(16, creature);

        Assert.Equal(roll, engine.CurrentAttackRoll);
    }

    // OVL12.PAS, BoostAttackVsOrcGoblinHobgoblin: a small humanoid with a listed name.
    [Theory]
    [InlineData("HOBGOBLIN", 1, 1)]
    [InlineData("HOBGOBLIN", 2, 0)]
    [InlineData("OGRE", 1, 0)]
    public void DwarvesHitOrcsAndGoblinsBetter(string name, byte size, int bonus)
    {
        var fight = new Fight();
        var creature = fight.Add();
        var foe = fight.Add(CombatSide.Enemy, name);
        foe.Member.CreatureType = 1;
        foe.Member.CombatSize = size;
        creature.Target = foe;
        Give(creature, 0x1A);
        var engine = Engine(fight);

        engine.Trigger(10, creature);

        Assert.Equal(bonus, engine.CurrentAttackRoll);
    }

    // OVL12.PAS, BoostFireAttackByTarget: undead take 3 more, and the damage is magical fire.
    [Fact]
    public void FlameTongueBurnsTheUndead()
    {
        var fight = new Fight();
        var creature = fight.Add();
        var foe = fight.Add(CombatSide.Enemy);
        foe.Member.CreatureType = 4;
        creature.Target = foe;
        Give(creature, 0x06);
        var engine = Engine(fight);
        engine.State.CurrentDamage = 5;

        engine.Trigger(4, creature);

        Assert.Equal(8, engine.State.CurrentDamage);
        Assert.Equal(Fire | Magic, engine.State.ElementMask);
    }

    // DKK charhlp.pas EffRangerDamageBonus (1677-1684): the ranger's levels against the giant class, which here is
    // creature types 1, 2 and 10 (POOLVARS.PAS:759-761).
    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 8)]
    [InlineData(10, 8)]
    [InlineData(0, 5)]
    [InlineData(4, 5)]
    public void ARangerHitsTheGiantClassHarder(byte creatureType, int damage)
    {
        var fight = new Fight();
        var ranger = fight.Add();
        ranger.Member.ClassLevels[(int)CharacterClass.Ranger] = 3;
        ranger.Member.Effects.Add(new Effect((byte)EffectKind.RangerBonusDamage, 0, 0xFF, 0));
        var foe = fight.Add(CombatSide.Enemy);
        foe.Member.CreatureType = creatureType;
        ranger.Target = foe;
        var engine = Engine(fight);
        engine.State.CurrentDamage = 5;

        engine.Trigger(4, ranger);

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // OVL12.PAS, CoughStopsCasting: the rear byte loses 2 above 52, else becomes 50, and is used all round.
    [Theory]
    [InlineData(55, 53)]
    [InlineData(52, 50)]
    [InlineData(40, 50)]
    public void CoughingStopsCastingAndSetsTheArmorClass(byte rear, byte after)
    {
        var fight = new Fight();
        var creature = fight.Add();
        creature.CanCast = creature.CanUseItem = true;
        creature.Member.Combat.RearArmorClass = rear;
        Give(creature, 0x1E);

        Run(Engine(fight), 0x1E, creature);

        Assert.False(creature.CanCast);
        Assert.False(creature.CanUseItem);
        Assert.Equal(after, creature.Member.Combat.ArmorClass);
        Assert.Equal(after, creature.Member.Combat.RearArmorClass);
    }

    // OVL12.PAS, ImageAbsorbsHit: only while a spell that is not an area one is cast.
    [Theory]
    [InlineData(15, 0, 0, 2)]
    [InlineData(0, 0, 0, 2)]
    [InlineData(15, 1, 9, 3)]
    public void MirrorImagesTakeBlowsAndAimedSpells(byte spell, byte area, byte damage, byte images)
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, 0x1C, 3);
        var engine = Engine(fight, 2);
        engine.State.CurrentSpellIndex = spell;
        engine.State.AreaSpellActive = area;
        engine.State.CurrentDamage = 9;

        Run(engine, 0x1C, creature);

        Assert.Equal(damage, engine.State.CurrentDamage);
        Assert.Equal(images, PoolEffectEngine.Affect(creature, 0x1C)!.Strength);
    }

    // OVL12.PAS, ReduceFireDamageByRoll: 2 a die off, not below a point a die; plain fire is then cancelled.
    [Theory]
    [InlineData(Fire | Magic, 22, 14)]
    [InlineData(Fire | Magic, 5, 4)]
    [InlineData(Fire, 22, 0)]
    public void FireProtectionReducesByTheDice(byte mask, byte damage, byte after)
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, 0x3D);
        var engine = Engine(fight);
        engine.State.ElementMask = mask;
        engine.State.CurrentDiceCount = 4;
        engine.State.CurrentDamage = damage;

        engine.Trigger(6, creature);

        Assert.Equal(after, engine.State.CurrentDamage);
    }

    // OVL12.PAS, ImmuneToMagicMissileAndElectricity.
    [Fact]
    public void ElectricityDoesNothingToTheImmune()
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, 0x5B);
        var engine = Engine(fight);
        engine.State.ElementMask = Electricity;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(0, engine.State.CurrentDamage);
    }

    // OVL12.PAS, HalveOrCancelDamageForUnenchantedSlotItem: silver ($B1) does half, plain nothing, magic all.
    [Theory]
    [InlineData(0, 0xB1, 5)]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 10)]
    public void SilverDoesHalf(sbyte plus, byte name, byte after)
    {
        var fight = new Fight { Weapon = Weapon(plus, lastName: name) };
        var creature = fight.Add();
        Give(creature, 0x7B);
        var engine = Engine(fight);
        engine.State.CurrentCreature = fight.Add(CombatSide.Enemy);
        engine.State.CurrentDamage = 10;

        Run(engine, 0x7B, creature);

        Assert.Equal(after, engine.State.CurrentDamage);
    }

    // OVL12.PAS, RollMagicResistance: 50 percent, 5 more a level the caster is short of 11.
    [Theory]
    [InlineData(11, 50, 0)]
    [InlineData(11, 51, 1)]
    [InlineData(6, 25, 0)]
    [InlineData(6, 26, 1)]
    public void MagicResistanceFollowsTheCastersLevel(byte level, int roll, byte kept)
    {
        var fight = new Fight { Level = level };
        var creature = fight.Add();
        Give(creature, 0x69);
        var engine = Engine(fight, roll);
        engine.State.ElementMask = Magic;
        engine.State.CurrentDamage = 1;

        engine.Trigger(6, creature);

        Assert.Equal(kept, engine.State.CurrentDamage);
    }

    // User, 2026-12-29: the chance stops at 0 where the source's byte wraps (50 less 5 for each level under 11).
    [Fact]
    public void MagicResistanceNeverWrapsAgainstALowCaster()
    {
        var fight = new Fight { Level = 0 };
        var creature = fight.Add();
        Give(creature, 0x69);
        var engine = Engine(fight, 1);
        engine.State.ElementMask = Magic;
        engine.State.CurrentDamage = 1;

        engine.Trigger(6, creature);

        Assert.Equal(1, engine.State.CurrentDamage);
    }

    // User, 2026-12-29: Silence loses the spell being cast, as in the Krynn games.
    [Fact]
    public void SilenceLosesTheSpellBeingCast()
    {
        var fight = new Fight();
        var creature = fight.Add();
        creature.SpellCast = 3;
        Give(creature, 0x15);

        Run(Engine(fight), 0x15, creature);

        Assert.Contains("forget 3", fight.Log);
        Assert.Contains("end", fight.Log);
    }

    // OVL12.PAS, PoisonAttackTarget: the save against poison with the affect's bonus, or death.
    [Theory]
    [InlineData(0x40, 0)]
    [InlineData(0x41, 4)]
    [InlineData(0x42, 2)]
    [InlineData(0x46, -2)]
    public void PoisonousBitesKill(byte number, int bonus)
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy);
        var target = fight.Add();
        creature.Target = target;
        Give(creature, number);

        Run(Engine(fight), number, creature);

        Assert.Contains($"save 0 {bonus}", fight.Log);
        Assert.Equal(CreatureStatus.Dead, target.Member.Status);
        Assert.True(Has(target, 0x37));
    }

    // OVL12.PAS, ParalyzeAttackTargetUnlessImmune: not an elf, for $3F.
    [Theory]
    [InlineData(Race.Human, true)]
    [InlineData(Race.HalfElf, true)]
    [InlineData(Race.Elf, false)]
    public void GhoulsDoNotParalyzeElves(Race race, bool held)
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy);
        var target = fight.Add();
        target.Member.Race = race;
        creature.Target = target;

        Run(Engine(fight), 0x44, creature);

        Assert.Equal(held, Has(target, 0x34));
        if (held)
        {
            Assert.Equal(100, PoolEffectEngine.Affect(target, 0x34)!.Duration);
        }
    }

    // OVL12.PAS:1586-1690, DrainLevels: the level goes with its share of the hit points.
    [Fact]
    public void DrainingTakesALevelAndItsHitPoints()
    {
        var fight = new Fight();
        var target = fight.Add(hitPoints: 30);
        var member = target.Member;
        member.Classes = ClassCombination.Fighter;
        member.ClassLevels[(int)CharacterClass.Fighter] = 3;
        member.HighestLevel = 3;
        member.RolledHitPoints = 24;
        member.Experience = 5000;

        Engine(fight).DrainLevels(target, 1);

        Assert.Equal(2, member.ClassLevels[(int)CharacterClass.Fighter]);
        Assert.Equal(20, member.MaximumHitPoints);
        Assert.Equal(20, member.CurrentHitPoints);
        Assert.Equal(14, member.RolledHitPoints);
        Assert.Equal(10, member.LostHitPoints);
        Assert.Equal(1, member.DrainedLevels);
        Assert.Contains("is drained a level", fight.Log);
    }

    // OVL12.PAS, ProgressRot: 2 Charisma and a stage each time; the last takes the creature.
    [Fact]
    public void RotEatsCharismaUntilItKills()
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, 0x39, 0x2F, 1);
        var engine = Engine(fight);

        engine.RemoveEffect(creature, PoolEffectTables.Id(0x39));

        Assert.Equal(10, creature.Member.Score(Ability.Charisma));
        var next = PoolEffectEngine.Affect(creature, 0x39)!;
        Assert.Equal(0x1F, next.Strength);
        Assert.Equal(43200, next.Duration);

        engine.RemoveEffect(creature, PoolEffectTables.Id(0x39));

        Assert.Equal(CreatureStatus.Gone, creature.Member.Status);
    }

    // OVL12.PAS, GiveAffectUnlessFireOrAcid: fire or acid keeps a troll down.
    [Theory]
    [InlineData(0, true)]
    [InlineData(Fire, false)]
    [InlineData(0x10, false)]
    public void TrollsGetUpUnlessBurned(byte mask, bool revives)
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy);
        var engine = Engine(fight);
        engine.State.ElementMask = mask;

        Run(engine, 0x64, creature);

        Assert.Equal(revives, Has(creature, 0x66));
    }

    // OVL12.PAS, StartBloodDrain and DrainBloodFromCombatant: a d4 a turn, taken from the affect's 12 points.
    [Fact]
    public void BloodDrainHoldsAndDrinks()
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy);
        var target = fight.Add();
        creature.Target = target;
        var engine = Engine(fight, 3);

        Run(engine, 0x4C, creature);
        Assert.True(Has(target, 0x3A));
        Assert.Equal(0, target.Movement);

        Run(engine, 0x4B, creature);

        Assert.Equal(27, target.Member.CurrentHitPoints);
        Assert.Equal(0xCF - 48, PoolEffectEngine.Affect(creature, 0x4B)!.Duration);
    }

    // OVL12.PAS, ParalyzeSideWithFear: a save with 2 for humans, or held for 1d4.
    [Fact]
    public void FearParalyzesTheOtherSide()
    {
        var fight = new Fight();
        var creature = fight.Add(CombatSide.Enemy);
        var target = fight.Add();
        Give(creature, 0x52);

        Run(Engine(fight, 3), 0x52, creature);

        Assert.Contains("save 0 2", fight.Log);
        Assert.Equal(3, PoolEffectEngine.Affect(target, 0x34)!.Duration);
        Assert.False(Has(creature, 0x52));
    }

    // OVL24.PAS:92-135: Prayer reaches six squares from whoever has it.
    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 0)]
    public void PrayerReachesSixSquares(byte apart, int roll)
    {
        var fight = new Fight { Apart = apart };
        var caster = fight.Add();
        var other = fight.Add();
        Give(caster, 0x31);
        var engine = Engine(fight);

        engine.Trigger(10, other);

        Assert.Equal(roll, engine.CurrentAttackRoll);
    }

    // OVL24.PAS:710-733: a lasting affect takes the place of a shorter one; a save that negates leaves nothing.
    [Fact]
    public void ApplyingAnAffectReplacesAShorterOne()
    {
        var fight = new Fight();
        var creature = fight.Add();
        var engine = Engine(fight);

        Assert.True(engine.ApplyAffect(creature, 0x34, 5, 0, false, true, false));
        Assert.True(engine.ApplyAffect(creature, 0x34, 9, 0, false, true, false));
        Assert.False(engine.ApplyAffect(creature, 0x34, 20, 0, false, true, true));

        Assert.Equal(9, Assert.Single(creature.Member.Effects).Duration);
        Assert.Contains("is Unaffected", fight.Log);
    }

    // OVL24.PAS:533-540: the sixteen death affects go when a creature falls.
    [Fact]
    public void DeathTakesTheDeathAffects()
    {
        var fight = new Fight();
        var creature = fight.Add();
        Give(creature, 0x34);
        Give(creature, 0x01);

        Engine(fight).KillCreature(creature, CreatureStatus.Dead);

        Assert.False(Has(creature, 0x34));
        Assert.True(Has(creature, 0x01));
    }

    // OVL24.PAS:644-704, DealDamage: the text, and the spell being cast is lost.
    [Fact]
    public void DamageNamesItsElementAndBreaksCasting()
    {
        var fight = new Fight();
        var creature = fight.Add();
        creature.SpellCast = 15;
        var engine = Engine(fight);
        engine.State.ElementMask = Fire | Magic;

        engine.InflictNonWeaponDamage(creature, 7, 0, false);

        Assert.Equal(23, creature.Member.CurrentHitPoints);
        Assert.Contains("forget 15", fight.Log);
    }
}
