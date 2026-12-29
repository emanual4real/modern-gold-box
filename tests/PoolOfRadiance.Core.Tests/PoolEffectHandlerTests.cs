using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using Fight = PoolOfRadiance.Core.Tests.PoolEffectEngineTests.Fight;
using Rolls = PoolOfRadiance.Core.Tests.PoolEffectEngineTests.Rolls;

namespace PoolOfRadiance.Core.Tests;

/// <summary>The affect handlers of OVL12.PAS, by Pool of Radiance's numbers, one behavior each.</summary>
public sealed class PoolEffectHandlerTests
{
    private const byte Fire = 1, Cold = 2, Electricity = 4, Magic = 8, Acid = 0x10;

    // A creature with the affect, the one it fights, and the one acting on it.
    private sealed class Scene
    {
        public Scene(byte number, params int[] rolls)
        {
            Self = Fight.Add(name: "SELF");
            Foe = Fight.Add(CombatSide.Enemy, "FOE");
            Other = Fight.Add(CombatSide.Enemy, "OTHER");
            Self.Target = Foe;
            Give(Self, number);
            Engine = new(Fight, new Rolls(rolls)) { Messages = Fight };
            Engine.State.CurrentCreature = Other;
            Number = number;
        }

        public Fight Fight { get; } = new();
        public PoolCreature Self { get; }
        public PoolCreature Foe { get; }
        public PoolCreature Other { get; }
        public PoolEffectEngine Engine { get; }
        public byte Number { get; }

        public void Run(bool removed = false) => Engine.CallHandler(
            PoolEffectTables.Id(Number), Self, PoolEffectEngine.Affect(Self, Number), removed);

        public void Hold(Item item) => Fight.Weapon = item;
    }

    private static void Give(PoolCreature creature, byte number, byte data = 0) =>
        creature.Member.Effects.Add(new Effect(PoolEffectTables.Id(number), 10, data, 0));

    private static bool Has(PoolCreature creature, byte number) => PoolEffectEngine.Affect(creature, number) is not null;

    private static Item Weapon(sbyte plus = 0, byte type = 1, byte lastName = 0, byte middleName = 0) =>
        new("", type, [0, middleName, lastName], plus, 0, true, 0, false, 0, 1, 0, 0, 0, 0, null);

    // The handlers that change the damage being dealt by its kind: OVL12.PAS, HalveColdDamage and its kin.
    [Theory]
    [InlineData(0x0A, Cold, 9, 0, 4, 3)]
    [InlineData(0x0A, Fire, 9, 0, 9, 0)]
    [InlineData(0x14, Fire, 9, 0, 4, 3)]
    [InlineData(0x14, Cold, 9, 0, 9, 0)]
    [InlineData(0x1D, 0, 10, 0, 8, 0)]
    [InlineData(0x1D, 0, 11, 0, 9, 0)]
    [InlineData(0x3D, Fire | Magic, 20, 4, 12, 4)]
    [InlineData(0x3D, Fire | Magic, 5, 4, 4, 4)]
    [InlineData(0x3D, Fire, 20, 4, 0, 4)]
    [InlineData(0x3D, Cold, 20, 4, 20, 0)]
    [InlineData(0x5B, Electricity, 9, 0, 0, 0)]
    [InlineData(0x5B, Fire, 9, 0, 9, 0)]
    [InlineData(0x5D, Fire, 9, 0, 4, 0)]
    [InlineData(0x6E, Cold, 9, 0, 0, 0)]
    [InlineData(0x6E, Fire, 9, 0, 9, 0)]
    [InlineData(0x70, Fire, 9, 0, 0, 0)]
    [InlineData(0x70, Acid, 9, 0, 9, 0)]
    [InlineData(0x71, Fire, 12, 4, 8, 0)]
    [InlineData(0x71, Fire, 5, 4, 4, 0)]
    [InlineData(0x71, Cold, 12, 4, 12, 0)]
    [InlineData(0x72, Electricity, 9, 0, 4, 0)]
    [InlineData(0x76, Cold, 9, 0, 4, 0)]
    public void DamageGoesByItsKind(byte number, byte kind, byte damage, byte dice, byte after, byte save)
    {
        var scene = new Scene(number);
        scene.Engine.State.ElementMask = kind;
        scene.Engine.State.CurrentDamage = damage;
        scene.Engine.State.CurrentDiceCount = dice;

        scene.Run();

        Assert.Equal((after, save), (scene.Engine.State.CurrentDamage, scene.Engine.State.CurrentSaveRoll));
    }

    // OVL12.PAS, ImmuneToMagicMissileAndElectricity: Magic Missile does nothing, and it is said.
    [Fact]
    public void MagicMissileDoesNothingToTheImmune()
    {
        var scene = new Scene(0x5B);
        scene.Engine.State.CurrentSpellIndex = (byte)SpellKind.MagicMissile;
        scene.Engine.State.CurrentDamage = 9;

        scene.Run();

        Assert.Equal(0, scene.Engine.State.CurrentDamage);
        Assert.Contains("is unaffected", scene.Fight.Log);
    }

    // The handlers that look at the attacker's weapon: no weapon, a plain one, an enchanted one, a silver one.
    // CancelDamageUnlessMagicSlotItem ($60), HalveDamageByFirstSlotItemRow ($73, row byte 0),
    // HalveDamageForEnchantedSlotItem ($74) and HalveOrCancelDamageForUnenchantedSlotItem ($7B).
    [Theory]
    [InlineData(0x60, null, 0, 0)]
    [InlineData(0x60, 0, 0, 0)]
    [InlineData(0x60, 1, 0, 8)]
    [InlineData(0x60, 0, 0xB1, 8)]
    [InlineData(0x73, null, 0, 8)]
    [InlineData(0x73, 0, 0, 4)]
    [InlineData(0x74, 0, 0, 8)]
    [InlineData(0x74, 1, 0, 4)]
    [InlineData(0x74, -1, 0, 8)]
    [InlineData(0x7B, null, 0, 0)]
    [InlineData(0x7B, 0, 0, 0)]
    [InlineData(0x7B, 0, 0xB1, 4)]
    [InlineData(0x7B, 1, 0, 8)]
    public void DamageGoesByTheWeapon(byte number, int? plus, byte lastName, byte after)
    {
        var scene = new Scene(number);
        if (plus is { } bonus)
        {
            scene.Hold(Weapon((sbyte)bonus, lastName: lastName));
        }

        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentDamage);
    }

    // OVL12.PAS, SetDamageFromHolyWater (1d6 + 1, type $55) and SetDamageFromOilFlask (3d8, type $56; fire or magic
    // adds the dice count). The dice here roll ones.
    [Theory]
    [InlineData(0x75, 0x55, 0, 0, 2)]
    [InlineData(0x75, 0x01, 0, 0, 8)]
    [InlineData(0x7A, 0x56, 0, 0, 3)]
    [InlineData(0x7A, 0x01, 0, 0, 8)]
    [InlineData(0x7A, 0x01, Fire, 2, 10)]
    public void FlasksSetTheDamage(byte number, byte type, byte kind, byte dice, byte after)
    {
        var scene = new Scene(number);
        scene.Hold(Weapon(type: type));
        scene.Engine.State.CurrentDamage = 8;
        scene.Engine.State.ElementMask = kind;
        scene.Engine.State.CurrentDiceCount = dice;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentDamage);
    }

    // OVL12.PAS, AvoidDistantAttack: from more than a square off, on 60 ($68) or, for boulders ($57, $58), 50 ($78).
    [Theory]
    [InlineData(0x68, 1, 2, 60, true)]
    [InlineData(0x68, 1, 2, 61, false)]
    [InlineData(0x68, 1, 1, 1, false)]
    [InlineData(0x78, 0x57, 2, 50, true)]
    [InlineData(0x78, 0x58, 2, 51, false)]
    [InlineData(0x78, 1, 2, 1, false)]
    public void SomeAvoidWhatFliesAtThem(byte number, byte type, byte distance, int roll, bool avoids)
    {
        var scene = new Scene(number, roll);
        scene.Hold(Weapon(type: type));
        scene.Fight.Apart = distance;
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(avoids ? 0 : 8, scene.Engine.State.CurrentDamage);
        Assert.Equal(avoids, scene.Fight.Log.Contains("Avoids it"));
    }

    // OVL12.PAS, RollMagicResistance: the chance less 5 for each caster level under 11; only against magic.
    [Theory]
    [InlineData(0x69, 11, Magic, 50, 0)]
    [InlineData(0x69, 11, Magic, 51, 8)]
    [InlineData(0x69, 9, Magic, 41, 8)]
    [InlineData(0x69, 13, Magic, 60, 0)]
    [InlineData(0x6A, 11, Magic, 15, 0)]
    [InlineData(0x6A, 11, Magic, 16, 8)]
    [InlineData(0x69, 11, Fire, 1, 8)]
    public void MagicResistanceCancelsByARoll(byte number, byte level, byte kind, int roll, byte after)
    {
        var scene = new Scene(number, roll);
        scene.Fight.Level = level;
        scene.Engine.State.ElementMask = kind;
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentDamage);
    }

    // The handlers that cancel an affect about to be put on: elves ($6B, 90 in 100) and half-elves ($7C, 30) against
    // charm ($0B) and sleep ($35); immunity to both ($6C), to paralysis ($6D), to poison and paralysis ($6F) and to
    // all four ($7D).
    [Theory]
    [InlineData(0x6B, 0x0B, 90, true)]
    [InlineData(0x6B, 0x35, 90, true)]
    [InlineData(0x6B, 0x0B, 91, false)]
    [InlineData(0x7C, 0x35, 30, true)]
    [InlineData(0x7C, 0x35, 31, false)]
    [InlineData(0x6C, 0x0B, 100, true)]
    [InlineData(0x6C, 0x35, 100, true)]
    [InlineData(0x6C, 0x34, 100, false)]
    [InlineData(0x6D, 0x34, 100, true)]
    [InlineData(0x6D, 0x0B, 100, false)]
    [InlineData(0x6F, 0x37, 100, true)]
    [InlineData(0x6F, 0x34, 100, true)]
    [InlineData(0x7D, 0x0B, 100, true)]
    [InlineData(0x7D, 0x35, 100, true)]
    [InlineData(0x7D, 0x34, 100, true)]
    [InlineData(0x7D, 0x37, 100, true)]
    public void SomeAffectsNeverTakeHold(byte number, byte affect, int roll, bool cancelled)
    {
        var scene = new Scene(number, roll);
        scene.Engine.State.CurrentEffectId = PoolEffectTables.Id(affect);

        scene.Run();

        Assert.Equal(cancelled ? 0 : PoolEffectTables.Id(affect), scene.Engine.State.CurrentEffectId);
    }

    // OVL12.PAS, CancelPoisonAndParalysisHooks ($6F, $7D): a poison save (kind 0) is always made.
    [Theory]
    [InlineData(0x6F, 0, 100)]
    [InlineData(0x6F, 1, 5)]
    [InlineData(0x7D, 0, 100)]
    public void TheImmuneAlwaysSaveAgainstPoison(byte number, byte kind, byte after)
    {
        var scene = new Scene(number);
        scene.Engine.State.CurrentSaveType = kind;
        scene.Engine.State.CurrentSaveRoll = 5;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentSaveRoll);
    }

    // OVL12.PAS, DwarfHalflingPoisonSaveBonus ($5A) and DwarfGnomeHalflingWandSpellSaveBonus ($61), by Constitution.
    [Theory]
    [InlineData(0x5A, 0, 3, 0)]
    [InlineData(0x5A, 0, 6, 1)]
    [InlineData(0x5A, 0, 10, 2)]
    [InlineData(0x5A, 0, 13, 3)]
    [InlineData(0x5A, 0, 17, 4)]
    [InlineData(0x5A, 0, 18, 5)]
    [InlineData(0x5A, 4, 18, 0)]
    [InlineData(0x61, 2, 14, 4)]
    [InlineData(0x61, 4, 14, 4)]
    [InlineData(0x61, 0, 14, 0)]
    public void SmallFolkSaveBetter(byte number, byte kind, byte constitution, byte bonus)
    {
        var scene = new Scene(number);
        scene.Self.Member.Abilities[(int)Ability.Constitution] = constitution;
        scene.Engine.State.CurrentSaveType = kind;
        scene.Engine.State.CurrentSaveRoll = 10;

        scene.Run();

        Assert.Equal(10 + bonus, scene.Engine.State.CurrentSaveRoll);
    }

    // The handlers that move the attack roll, the save and the damage.
    // $03 undead +2; $06 by the target's type; $23 +1; $24 -4 and -4; $47 -4.
    [Theory]
    [InlineData(0x03, 4, 2, 10, 2)]
    [InlineData(0x03, 1, 0, 10, 0)]
    [InlineData(0x06, 10, 1, 10, 1)]
    [InlineData(0x06, 9, 2, 10, 2)]
    [InlineData(0x06, 12, 2, 10, 2)]
    [InlineData(0x06, 4, 3, 10, 3)]
    [InlineData(0x06, 1, 0, 10, 0)]
    [InlineData(0x23, 1, 1, 11, 0)]
    [InlineData(0x24, 1, -4, 6, 0)]
    [InlineData(0x47, 1, -4, 10, 0)]
    public void RollsMove(byte number, byte creatureType, int attack, byte save, byte damage)
    {
        var scene = new Scene(number);
        scene.Foe.Member.CreatureType = creatureType;
        scene.Engine.State.CurrentSaveRoll = 10;

        scene.Run();

        Assert.Equal(
            (attack, save, damage),
            (scene.Engine.CurrentAttackRoll, scene.Engine.State.CurrentSaveRoll, scene.Engine.State.CurrentDamage));
    }

    // OVL12.PAS, BoostAttackVsKoboldGoblin ($12) and BoostAttackVsOrcGoblinHobgoblin ($1A): a man-sized or smaller
    // humanoid by name.
    [Theory]
    [InlineData(0x12, "KOBOLD", 1, 1)]
    [InlineData(0x12, "GOBLIN LEADER", 1, 1)]
    [InlineData(0x12, "ORC", 1, 0)]
    [InlineData(0x1A, "ORC", 1, 1)]
    [InlineData(0x1A, "HOBGOBLIN CHIEF", 1, 1)]
    [InlineData(0x1A, "ORC", 2, 0)]
    public void SomeHitTheirOldFoesBetter(byte number, string name, byte size, int bonus)
    {
        var scene = new Scene(number);
        scene.Foe.Member.Name = name;
        scene.Foe.Member.CreatureType = 1;
        scene.Foe.Member.CombatSize = size;

        scene.Run();

        Assert.Equal(bonus, scene.Engine.CurrentAttackRoll);
    }

    // OVL12.PAS, LowerAttackVsOgreTrollGiant ($2F) and LowerAttackIfSelectedIsBugbearOrGnoll ($30): the attacker's kind
    // and size; for $2F the attacker's name (user, 2026-12-29; the source takes the defender's own target's).
    [Theory]
    [InlineData(0x2F, "OGRE", 2, "BOB", -4)]
    [InlineData(0x2F, "OGRE", 1, "BOB", 0)]
    [InlineData(0x2F, "BOB", 2, "OGRE", 0)]
    [InlineData(0x30, "GNOLL", 2, "ORC", -4)]
    [InlineData(0x30, "BUGBEAR", 2, "ORC", -4)]
    [InlineData(0x30, "ORC", 2, "ORC", 0)]
    public void SomeAreHarderForGiantsToHit(byte number, string attacker, byte size, string target, int change)
    {
        var scene = new Scene(number);
        scene.Other.Member.Name = attacker;
        scene.Other.Member.CreatureType = 1;
        scene.Other.Member.CombatSize = size;
        scene.Foe.Member.Name = target;

        scene.Run();

        Assert.Equal(change, scene.Engine.CurrentAttackRoll);
    }

    // OVL12.PAS, InvisibleTargetHardToHit ($19) and InvisibleTargetCannotBeTargeted ($47). Detecting invisibility spares $19's
    // 4 too (user, 2026-12-29).
    [Theory]
    [InlineData(0x19, false, true, -4)]
    [InlineData(0x19, true, false, 0)]
    [InlineData(0x47, true, true, -4)]
    public void TheUnseenCannotBeAimedAt(byte number, bool detects, bool refused, int roll)
    {
        var scene = new Scene(number);
        if (detects)
        {
            Give(scene.Other, 0x18);
        }

        scene.Run();

        Assert.Equal((refused, roll), (scene.Engine.State.TargetRefused, scene.Engine.CurrentAttackRoll));
    }

    // OVL12.PAS, VetoTargetWithMirrorOrWoodenHolySymbol ($7E): a readied mirror ($76), or a wooden ($FC) holy symbol
    // ($98).
    [Theory]
    [InlineData(0x76, 0, true)]
    [InlineData(0x98, 0xFC, true)]
    [InlineData(0x98, 0x01, false)]
    public void MirrorsAndWoodenSymbolsRepel(byte middle, byte last, bool refused)
    {
        var scene = new Scene(0x7E);
        scene.Foe.Member.Items.Add(Weapon(middleName: middle, lastName: last));

        scene.Run();

        Assert.Equal(refused, scene.Engine.State.TargetRefused);
    }

    // OVL12.PAS, SetAttackMissIfTurnPending ($25), Blinking: after the turn (user, 2026-12-29).
    [Theory]
    [InlineData(5, false, 0)]
    [InlineData(0, true, -1)]
    public void ABlinkerIsGoneUntilItsTurn(byte initiative, bool refused, int roll)
    {
        var scene = new Scene(0x25);
        scene.Self.Initiative = (sbyte)initiative;

        scene.Run();

        Assert.Equal((refused, roll), (scene.Engine.State.TargetRefused, scene.Engine.CurrentAttackRoll));
    }

    // OVL12.PAS, RegainHitPoints ($62): 3, up to the maximum.
    [Theory]
    [InlineData(10, 13)]
    [InlineData(29, 30)]
    public void RegenerationGivesThreeBack(byte before, byte after)
    {
        var scene = new Scene(0x62);
        scene.Self.Member.CurrentHitPoints = before;

        scene.Run();

        Assert.Equal(after, scene.Self.Member.CurrentHitPoints);
    }

    // OVL12.PAS, GiveAffectUnlessFireOrAcid ($64): the troll's revival ($66) waits 3d6 unless fire or acid felled it.
    [Theory]
    [InlineData(0, true)]
    [InlineData(Fire, false)]
    [InlineData(Acid, false)]
    public void ATrollRisesUnlessBurned(byte kind, bool rises)
    {
        var scene = new Scene(0x64);
        scene.Engine.State.ElementMask = kind;

        scene.Run();

        Assert.Equal(rises, Has(scene.Self, 0x66));
    }

    // OVL12.PAS, GiveRegeneratingUnlessAffected ($65): $3B for 3 rounds, unless it has $3B or $62 already.
    [Fact]
    public void RegenerationStartsOnce()
    {
        var scene = new Scene(0x65);

        scene.Run();
        scene.Run();

        Assert.Equal(1, scene.Self.Member.Effects.Count(effect => effect.Id == PoolEffectTables.Id(0x3B)));
    }

    // OVL12.PAS, CauseRotOnAttackTarget ($57): the healing block ($32) and the rot ($39), once.
    [Fact]
    public void AMummysTouchDiseases()
    {
        var scene = new Scene(0x57);

        scene.Run();
        scene.Run();

        Assert.True(Has(scene.Foe, 0x32));
        Assert.Equal(1, scene.Foe.Member.Effects.Count(effect => effect.Id == PoolEffectTables.Id(0x39)));
        Assert.Single(scene.Fight.Log, "is Diseased");
    }

    // OVL12.PAS, GiveInvisibilityForOneRound ($38) and CamouflageGivesInvisibility ($48, 95 in 100).
    [Theory]
    [InlineData(0x38, 100, true)]
    [InlineData(0x48, 95, true)]
    [InlineData(0x48, 96, false)]
    public void SomeFadeFromSight(byte number, int roll, bool unseen)
    {
        var scene = new Scene(number, roll);

        scene.Run();

        Assert.Equal(unseen, Has(scene.Self, 0x19));
    }

    // OVL12.PAS, FallDeadIfInFight ($5F).
    [Fact]
    public void TheRevivedFallDeadWhenItsTimeEnds()
    {
        var scene = new Scene(0x5F);

        scene.Run();

        Assert.Equal(CreatureStatus.Dead, scene.Self.Member.Status);
        Assert.Contains("Falls dead", scene.Fight.Log);
    }

    // OVL12.PAS, DieIfPoisoned ($16): the end of Slow Poison; the poisoned collapse (user, 2026-12-29).
    [Theory]
    [InlineData(true, CreatureStatus.Unconscious)]
    [InlineData(false, CreatureStatus.Okay)]
    public void SlowPoisonEndsInCollapse(bool poisoned, CreatureStatus after)
    {
        var scene = new Scene(0x16);
        Give(scene.Self, 0x0F);
        if (poisoned)
        {
            Give(scene.Self, 0x37);
        }

        scene.Run();

        Assert.Equal(after, scene.Self.Member.Status);
        Assert.False(Has(scene.Self, 0x0F));
    }

    // OVL12.PAS, SetCharismaFromAffect ($0E), with the affect's data.
    [Fact]
    public void FriendsSetsCharisma()
    {
        var scene = new Scene(0x10);
        Give(scene.Self, 0x0E, data: 17);

        scene.Engine.CallHandler(PoolEffectTables.Id(0x0E), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x0E), false);

        Assert.Equal(17, scene.Self.Member.Abilities[(int)Ability.Charisma]);
    }

    // OVL12.PAS, StopMovement ($3A): nothing left to move with.
    [Fact]
    public void TheHeldCannotMove()
    {
        var scene = new Scene(0x3A);
        scene.Self.Movement = 12;

        scene.Run();

        Assert.Equal(0, scene.Self.Movement);
    }

    // OVL12.PAS, EndAffectedCombatantTurn ($1F, $33, $34, $35).
    [Theory]
    [InlineData(0x1F)]
    [InlineData(0x33)]
    [InlineData(0x34)]
    [InlineData(0x35)]
    public void TheHelplessLoseTheirTurn(byte number)
    {
        var scene = new Scene(number);

        scene.Run();

        Assert.Contains("end", scene.Fight.Log);
    }

    // OVL12.PAS, ShowSilenceAndStopCasting ($15) and CoughStopsCasting ($1E).
    [Theory]
    [InlineData(0x15, "is silenced")]
    [InlineData(0x1E, "is coughing")]
    public void SilenceAndCoughingStopCasting(byte number, string said)
    {
        var scene = new Scene(number);
        scene.Self.CanCast = true;
        scene.Self.CanUseItem = true;

        scene.Run();

        Assert.Equal((false, false), (scene.Self.CanCast, scene.Self.CanUseItem));
        Assert.Contains(said, scene.Fight.Log);
    }

    // The numbers whose handler is empty (IgnoreAffect, IgnoreAffectShared, IgnoreAffect36 and 37).
    [Theory]
    [InlineData(0x05)]
    [InlineData(0x0D)]
    [InlineData(0x10)]
    [InlineData(0x13)]
    [InlineData(0x18)]
    [InlineData(0x1B)]
    [InlineData(0x36)]
    [InlineData(0x37)]
    [InlineData(0x3C)]
    [InlineData(0x3F)]
    [InlineData(0x5C)]
    [InlineData(0x7F)]
    public void SomeAffectsDoNothingThemselves(byte number)
    {
        var scene = new Scene(number);
        scene.Engine.State.CurrentDamage = 8;
        scene.Engine.State.CurrentSaveRoll = 10;

        scene.Run();

        Assert.Empty(scene.Fight.Log);
        Assert.Equal(
            (8, 10, 0),
            (scene.Engine.State.CurrentDamage, scene.Engine.State.CurrentSaveRoll, scene.Engine.CurrentAttackRoll));
    }

    // OVL12.PAS, GiveRegainHitPointsAffect ($3B): the permanent $62.
    [Fact]
    public void RegeneratingGivesTheHealing()
    {
        var scene = new Scene(0x3B);

        scene.Run();

        Assert.True(Has(scene.Self, 0x62));
    }

    // OVL12.PAS, ForceFirstAttackMiss ($59): the first attack at it misses, and only that one.
    [Fact]
    public void TheFirstAttackMisses()
    {
        var scene = new Scene(0x59);
        scene.Engine.CurrentAttackRoll = 15;

        scene.Run();
        Assert.Equal(-1, scene.Engine.CurrentAttackRoll);

        scene.Engine.CurrentAttackRoll = 15;
        scene.Run();
        Assert.Equal(15, scene.Engine.CurrentAttackRoll);
    }

    // OVL12.PAS, AcidAttackTargetFor1d4 ($50) and FireAttackTargetFor2d10 ($4F), without a save; the dice roll ones.
    [Theory]
    [InlineData(0x50, 29)]
    [InlineData(0x4F, 28)]
    public void SomeStrikesBurn(byte number, byte left)
    {
        var scene = new Scene(number);

        scene.Run();

        Assert.Equal(left, scene.Foe.Member.CurrentHitPoints);
    }

    // OVL12.PAS, PoisonAttackTarget ($40, $41, $42, $46): a poison save with 0, 4, 2 or -2, or death.
    [Theory]
    [InlineData(0x40, 0)]
    [InlineData(0x41, 4)]
    [InlineData(0x42, 2)]
    [InlineData(0x46, -2)]
    public void PoisonKillsThoseWhoFailToSave(byte number, int bonus)
    {
        var scene = new Scene(number);

        scene.Run();

        Assert.Equal(CreatureStatus.Dead, scene.Foe.Member.Status);
        Assert.Contains($"save 0 {bonus}", scene.Fight.Log);
    }

    // OVL12.PAS, ParalyzeAttackTarget ($43, $44, $45): a paralysis save or $34; ghouls ($44) cannot take elves.
    [Theory]
    [InlineData(0x43, Race.Elf, false, true)]
    [InlineData(0x44, Race.Human, false, true)]
    [InlineData(0x44, Race.Elf, false, false)]
    [InlineData(0x45, Race.Human, false, true)]
    [InlineData(0x45, Race.Human, true, false)]
    public void SomeTouchesParalyze(byte number, Race race, bool saves, bool held)
    {
        var scene = new Scene(number);
        scene.Foe.Member.Race = race;
        scene.Fight.Saves = saves;

        scene.Run();

        Assert.Equal(held, Has(scene.Foe, 0x34));
    }

    // OVL12.PAS, StartTrainingWithManual ($04) starts the manual's $07.
    [Fact]
    public void AManualStartsTraining()
    {
        var scene = new Scene(0x04);

        scene.Run();

        Assert.True(Has(scene.Self, 0x07));
        Assert.Contains("starts to train", scene.Fight.Log);
    }

    // OVL12.PAS, TrainConstitution ($07): 1 Constitution, and the hit points above those rolled (6 here) shared over
    // the levels' weight; from 17 only a fighter gains; at 20 the training ends ($3E).
    [Theory]
    [InlineData(CharacterClass.Fighter, 15, 32)]
    [InlineData(CharacterClass.Cleric, 14, 32)]
    [InlineData(CharacterClass.Cleric, 16, 30)]
    [InlineData(CharacterClass.Cleric, 13, 30)]
    [InlineData(CharacterClass.Cleric, 19, 30)]
    public void ConstitutionTrainingRaisesHitPoints(CharacterClass which, byte constitution, byte maximum)
    {
        var scene = new Scene(0x07);
        var member = scene.Self.Member;
        member.Abilities[(int)Ability.Constitution] = constitution;
        member.ClassLevels[(int)which] = 3;
        member.RolledHitPoints = 24;

        scene.Run();

        Assert.Equal((constitution + 1, maximum, maximum),
            (member.Score(Ability.Constitution), member.MaximumHitPoints, member.CurrentHitPoints));
        Assert.Equal(constitution == 19, Has(scene.Self, 0x3E));
    }

    // OVL12.PAS, RaiseResistanceAndSave ($11), Shield: the stored armor class is at least $39, saves gain 1, and Magic
    // Missile does nothing.
    [Theory]
    [InlineData(50, 57)]
    [InlineData(59, 59)]
    public void ShieldRaisesArmorAndStopsMissiles(byte before, byte after)
    {
        var scene = new Scene(0x11);
        scene.Self.Member.Combat.ArmorClass = before;
        scene.Engine.State.CurrentSaveRoll = 10;
        scene.Engine.State.CurrentSpellIndex = (byte)SpellKind.MagicMissile;
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal((after, 11, 0), (scene.Self.Member.Combat.ArmorClass, scene.Engine.State.CurrentSaveRoll,
            scene.Engine.State.CurrentDamage));
    }

    // OVL12.PAS, CoughStopsCasting ($1E): the rear armor class steps down by 2 above 52, else becomes 50.
    [Theory]
    [InlineData(55, 53)]
    [InlineData(52, 50)]
    public void CoughingOpensTheGuard(byte before, byte after)
    {
        var scene = new Scene(0x1E);
        scene.Self.Member.Combat.RearArmorClass = before;

        scene.Run();

        Assert.Equal((after, after), (scene.Self.Member.Combat.ArmorClass, scene.Self.Member.Combat.RearArmorClass));
    }

    // OVL12.PAS, LowerAttackSaveAndResistance ($21): 4 off the roll, both armor classes and the save.
    [Fact]
    public void AStrongCurseTakesFourOffEverything()
    {
        var scene = new Scene(0x21);
        scene.Self.Member.Combat.ArmorClass = 50;
        scene.Self.Member.Combat.RearArmorClass = 48;
        scene.Engine.State.CurrentSaveRoll = 10;

        scene.Run();

        Assert.Equal((46, 44), (scene.Self.Member.Combat.ArmorClass, scene.Self.Member.Combat.RearArmorClass));
        Assert.Equal((-4, 6), (scene.Engine.CurrentAttackRoll, scene.Engine.State.CurrentSaveRoll));
    }

    // OVL12.PAS, ApplyHaste ($27) and ApplySlow ($2A): twice and half the moves; Haste ages a year, once.
    [Fact]
    public void HasteDoublesAndAgesOnceAndSlowHalves()
    {
        var scene = new Scene(0x27);
        scene.Self.Member.Age = 20;
        scene.Engine.State.MovementRate = 6;

        scene.Run();
        Assert.Equal((12, 21), (scene.Engine.State.MovementRate, scene.Self.Member.Age));
        scene.Run();
        Assert.Equal((24, 21), (scene.Engine.State.MovementRate, scene.Self.Member.Age));

        Give(scene.Self, 0x2A);
        scene.Engine.CallHandler(PoolEffectTables.Id(0x2A), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x2A), false);
        Assert.Equal(12, scene.Engine.State.MovementRate);
    }

    // OVL12.PAS, ApplyCharmPerson ($0B): the side of the data's bit 7, on quick; removed, the side kept in bit 6.
    [Fact]
    public void CharmChangesSidesUntilItEnds()
    {
        var scene = new Scene(0x10);
        Give(scene.Self, 0x0B, data: 0x8C);

        scene.Engine.CallHandler(PoolEffectTables.Id(0x0B), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x0B), false);
        Assert.Equal((CombatSide.Enemy, true), (scene.Self.Side, scene.Self.Member.QuickFight));

        scene.Engine.CallHandler(PoolEffectTables.Id(0x0B), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x0B), true);
        // Off quick fight again (user, 2026-12-29).
        Assert.Equal((CombatSide.Player, false), (scene.Self.Side, scene.Self.Member.QuickFight));
    }

    // OVL12.PAS, ApplyStrengthAffect ($0C, $26) as one ends: the strength it kept (100 more than the score) comes back,
    // unless another strength affect still holds a higher one.
    [Theory]
    [InlineData(0, 12)]
    [InlineData(119, 19)]
    public void AStrengthSpellEnding(byte other, byte strength)
    {
        var scene = new Scene(0x10);
        scene.Self.Member.Abilities[(int)Ability.Strength] = 18;
        Give(scene.Self, 0x26, data: 112);
        if (other != 0)
        {
            Give(scene.Self, 0x0C, data: other);
        }

        scene.Engine.CallHandler(PoolEffectTables.Id(0x26), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x26), true);

        Assert.Equal(strength, scene.Self.Member.Score(Ability.Strength));
    }

    // OVL12.PAS, CollapseAndChangeSide ($20): the animated falls, its old side and its own movement again.
    [Fact]
    public void TheAnimatedCollapse()
    {
        var scene = new Scene(0x10);
        Give(scene.Self, 0x20, data: 0x10);

        scene.Engine.CallHandler(PoolEffectTables.Id(0x20), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x20), true);

        Assert.Equal((CreatureStatus.Dead, CombatSide.Enemy, 12),
            (scene.Self.Member.Status, scene.Self.Side, scene.Self.Member.Movement));
    }

    // OVL12.PAS, ProtectFromNormalMissiles ($29): a plain weapon from more than a square off is always avoided.
    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 8)]
    [InlineData(0, 1, 8)]
    public void NormalMissilesMiss(sbyte plus, byte distance, byte after)
    {
        var scene = new Scene(0x29, 100);
        scene.Hold(Weapon(plus));
        scene.Fight.Apart = distance;
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentDamage);
    }

    // OVL12.PAS, CancelDamageUnlessEnchantedSlotItem ($77): without an enchanted weapon only monsters of level 4 up hurt.
    [Theory]
    [InlineData(0, 1, 9, 0)]
    [InlineData(1, 1, 1, 8)]
    [InlineData(0, 0, 3, 0)]
    [InlineData(0, 0, 4, 8)]
    public void OnlyMagicOrTheMightyHurt(sbyte plus, byte race, byte level, byte after)
    {
        var scene = new Scene(0x77);
        scene.Hold(Weapon(plus));
        scene.Other.Member.Race = (Race)race;
        scene.Other.Member.HighestLevel = level;
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(after, scene.Engine.State.CurrentDamage);
    }

    // OVL12.PAS, WeakenStrength ($2B) and CauseDiseaseAndDamage ($2C): a point of Strength or a hit point, then
    // helpless ($1F). RunDiseaseHandlers ($22) does both.
    [Theory]
    [InlineData(0x2B, 12, 30, 11, 30, false)]
    [InlineData(0x2B, 3, 30, 3, 30, true)]
    [InlineData(0x2C, 12, 30, 12, 29, false)]
    [InlineData(0x2C, 12, 1, 12, 1, true)]
    [InlineData(0x22, 12, 30, 11, 29, false)]
    public void DiseaseWastesTheBody(byte number, byte strength, byte hitPoints, byte strengthAfter, byte after, bool helpless)
    {
        var scene = new Scene(number);
        scene.Self.Member.Abilities[(int)Ability.Strength] = strength;
        scene.Self.Member.CurrentHitPoints = hitPoints;

        scene.Run();

        Assert.Equal((strengthAfter, after, helpless),
            (scene.Self.Member.Score(Ability.Strength), scene.Self.Member.CurrentHitPoints, Has(scene.Self, 0x1F)));
    }

    // OVL12.PAS, AddHealingBlockAndHeal ($32) and AddTrainedOutAndHeal ($3E): the affect returns, with a hit point.
    [Theory]
    [InlineData(0x32)]
    [InlineData(0x3E)]
    public void SomeAffectsHealAsTheyReturn(byte number)
    {
        var scene = new Scene(number);
        scene.Self.Member.CurrentHitPoints = 10;
        scene.Self.Member.Effects.Clear();

        scene.Run();

        Assert.Equal(11, scene.Self.Member.CurrentHitPoints);
        Assert.True(Has(scene.Self, number));
    }

    // OVL12.PAS, ProgressRot ($39): 2 Charisma, never below 3, down a stage; the last stage takes the creature.
    [Theory]
    [InlineData(0x2F, 12, 10, CreatureStatus.Okay)]
    [InlineData(0x2F, 4, 3, CreatureStatus.Okay)]
    [InlineData(0x1F, 12, 10, CreatureStatus.Gone)]
    public void TheRotProgresses(byte data, byte charisma, byte after, CreatureStatus status)
    {
        var scene = new Scene(0x10);
        scene.Self.Member.Abilities[(int)Ability.Charisma] = charisma;
        Give(scene.Self, 0x39, data);

        scene.Engine.CallHandler(PoolEffectTables.Id(0x39), scene.Self, PoolEffectEngine.Affect(scene.Self, 0x39), true);

        Assert.Equal((after, status), (scene.Self.Member.Score(Ability.Charisma), scene.Self.Member.Status));
    }

    // OVL12.PAS, HoldWeakTargetFast ($4D): one below 19 Strength is held ($3A), and struck as $4A ends.
    [Theory]
    [InlineData(18, true)]
    [InlineData(19, false)]
    public void TheWeakAreHeldFast(byte strength, bool held)
    {
        var scene = new Scene(0x4D);
        scene.Foe.Member.Abilities[(int)Ability.Strength] = strength;

        scene.Run();

        Assert.Equal((held, held), (Has(scene.Foe, 0x3A), Has(scene.Self, 0x4A)));
    }

    // OVL12.PAS, FrightenSideWithFear ($51): to level 3 paralysis, levels 4 and 5 a curse, above nothing.
    [Theory]
    [InlineData(3, false, true, false)]
    [InlineData(4, false, false, true)]
    [InlineData(6, false, false, false)]
    [InlineData(3, true, false, false)]
    public void FearGoesByLevel(byte level, bool saves, bool paralyzed, bool cursed)
    {
        var scene = new Scene(0x51);
        scene.Foe.Member.HighestLevel = level;
        scene.Other.Member.HighestLevel = 9;
        scene.Fight.Saves = saves;

        scene.Run();

        Assert.Equal((paralyzed, cursed), (Has(scene.Foe, 0x34), Has(scene.Foe, 0x02)));
    }

    // OVL12.PAS, GazeCharmsTarget ($54): a spell save at -2 or charm ($0B).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACharmingGazeIsSavedAgainst(bool saves)
    {
        var scene = new Scene(0x54);
        scene.Fight.Saves = saves;

        scene.Run();

        Assert.Equal(!saves, Has(scene.Foe, 0x0B));
        Assert.Contains("save 4 -2", scene.Fight.Log);
    }

    // OVL12.PAS, DrainLevels ($55, $56): a level's hit points and level for each; below level 2 the creature is gone.
    [Theory]
    [InlineData(0x55, 3, 20, 2, CreatureStatus.Okay)]
    [InlineData(0x56, 3, 10, 1, CreatureStatus.Okay)]
    [InlineData(0x55, 1, 0, 1, CreatureStatus.Gone)]
    public void LevelsAreDrained(byte number, byte level, byte hitPoints, byte levelAfter, CreatureStatus status)
    {
        var scene = new Scene(number);
        var member = scene.Foe.Member;
        member.Classes = ClassCombination.Fighter;
        member.ClassLevels[(int)CharacterClass.Fighter] = level;
        member.HighestLevel = level;
        member.RolledHitPoints = 30;

        scene.Run();

        Assert.Equal((hitPoints, status), (member.MaximumHitPoints, member.Status));
        if (status == CreatureStatus.Okay)
        {
            Assert.Equal(levelAfter, member.ClassLevels[(int)CharacterClass.Fighter]);
        }
    }

    // OVL12.PAS, ReviveDyingCharacter ($63): the unconscious rise with 6, the dying with what their rounds leave of 6,
    // and fall dead ($5F) later.
    [Theory]
    [InlineData(CreatureStatus.Unconscious, 0, 6)]
    [InlineData(CreatureStatus.Dying, 2, 4)]
    [InlineData(CreatureStatus.Dying, 6, 0)]
    [InlineData(CreatureStatus.Okay, 0, 0)]
    public void TheDyingRise(CreatureStatus status, byte rounds, int hitPoints)
    {
        var scene = new Scene(0x63);
        scene.Self.Member.Status = status;
        scene.Self.DyingTurns = rounds;

        scene.Run();

        Assert.Equal(hitPoints > 0, scene.Fight.Log.Contains($"revive {hitPoints}"));
        Assert.Equal(hitPoints > 0, Has(scene.Self, 0x5F));
        Assert.Equal(hitPoints == 0, Has(scene.Self, 0x63));
    }

    // OVL12.PAS, ReviveOrRetryRevival ($4E, at the hit points it has) and RetryRevivalAtFullHitPoints ($66).
    [Theory]
    [InlineData(0x4E, 30)]
    [InlineData(0x66, 30)]
    public void RevivalWaitsForRoom(byte number, int hitPoints)
    {
        var scene = new Scene(number);
        scene.Fight.Room = false;
        scene.Self.Member.Effects.Clear();

        scene.Run();

        Assert.Contains($"revive {hitPoints}", scene.Fight.Log);
        Assert.True(Has(scene.Self, number));
    }

    // OVL12.PAS, TurnGaseousAndEscape ($67).
    [Fact]
    public void GaseousFormEscapes()
    {
        var scene = new Scene(0x67);

        scene.Run();

        Assert.Equal(CreatureStatus.Running, scene.Self.Member.Status);
        Assert.Contains("leaves", scene.Fight.Log);
    }

    // OVL12.PAS, SlowPoisonDamage ($0F): the affect returns and takes a hit point, never the last.
    [Theory]
    [InlineData(10, 9)]
    [InlineData(1, 1)]
    public void SlowedPoisonStillHurts(byte before, byte after)
    {
        var scene = new Scene(0x0F);
        scene.Self.Member.Effects.Clear();
        scene.Self.Member.CurrentHitPoints = before;

        scene.Run();

        Assert.Equal(after, scene.Self.Member.CurrentHitPoints);
        Assert.True(Has(scene.Self, 0x0F));
    }

    // OVL12.PAS, GiveSpiritualHammer ($17).
    [Fact]
    public void TheSpellGivesAHammer()
    {
        var scene = new Scene(0x17);

        scene.Run();

        Assert.Contains("Gains an item", scene.Fight.Log);
    }

    // OVL12.PAS, ShiftAttackToSaveVsEvil ($2D) and VsGood ($2E), the radius of the protections.
    [Theory]
    [InlineData(0x2D, Alignment.LawfulEvil, 2)]
    [InlineData(0x2D, Alignment.LawfulGood, 0)]
    [InlineData(0x2E, Alignment.NeutralGood, 2)]
    [InlineData(0x2E, Alignment.ChaoticEvil, 0)]
    public void RadiusProtectionGoesByAlignment(byte number, Alignment alignment, int change)
    {
        var scene = new Scene(number);
        scene.Other.Member.Alignment = alignment;
        scene.Engine.State.CurrentSaveRoll = 10;

        scene.Run();

        Assert.Equal((10 + change, -change), (scene.Engine.State.CurrentSaveRoll, scene.Engine.CurrentAttackRoll));
    }

    // OVL12.PAS, HalveDamageForFirstSlotItem ($5E): only for an item row with bit 0 or 7 of its last byte.
    [Fact]
    public void AnUnmarkedWeaponKeepsItsDamage()
    {
        var scene = new Scene(0x5E);
        scene.Hold(Weapon());
        scene.Engine.State.CurrentDamage = 8;

        scene.Run();

        Assert.Equal(8, scene.Engine.State.CurrentDamage);
    }
}
