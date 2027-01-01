using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// The handlers of effhndlr.pas that behave the same in CoK and DKK; each test names the lines of both sources. The creature here
// belongs to neither game. DKK's own tests cover the same handlers through its engine.
public sealed class GoldBoxEffectEngineTests
{
    private sealed class Body : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Body";
        public bool InPlay => true;
        public int CurrentHitPoints => 0;
        public int MaximumHitPoints => 0;
        public byte Dexterity => 17;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 0;
        public byte IconDimensions => 1;
    }

    private sealed class Subject() : CombatCreature(new Body()), IGoldBoxEffectSubject
    {
        public IReadOnlyList<Effect> Effects { get; set; } = [];
        public byte SpellResistance { get; set; }
        public CreatureStatus Status { get; set; }
        public bool InPlay { get; set; } = true;
        public byte HitPoints { get; set; } = 10;
        public byte MaximumHitPoints => 20;
        public bool OnlyGoesDown => false;
        public bool IsAnimatedMember => Npc == 0xB3;
        public bool IsElf { get; set; }
        public bool IsMonster { get; set; }
        public int Alignment { get; set; }
        public byte TypeFlags { get; set; }
        public byte ImmunityFlags { get; set; }
        public byte Npc { get; set; }
        public bool QuickFight { get; set; }
        public ushort Age { get; set; } = 20;
        public bool AgedSinceFight { get; set; }
        public int HighestLevel { get; set; } = 1;
        public void ForgetPendingSpells() { }
        public int RangerLevel => 6;
        public byte Constitution { get; set; } = 10;
        public int FrontArmorClass { get; set; } = 5;
        public int RearArmorClass { get; set; } = 6;
        public byte BaseThac0 => 40;
        public byte AdjustedThac0 { get; set; }
        public int StrengthToHitAdjustment => 2;
        public int StrengthDamageAdjustment => 3;
    }

    private sealed class Rolls(params int[] values) : IRandom
    {
        private readonly Queue<int> values = new(values);

        public int Next(int minimumInclusive, int maximumInclusive) => values.Dequeue();
    }

    private sealed class Game : IGoldBoxEffectHost<Subject>, ICombatMessages<Subject>
    {
        public List<string> Log { get; } = [];
        public List<Subject> Near { get; } = [];
        public bool Saves { get; set; }
        public byte Apart { get; set; } = 1;
        public DamagingWeaponInfo? Weapon { get; set; }
        public EffectSpellInfo? Row { get; set; }
        public bool Hammer { get; set; }
        public bool HandsFull { get; set; }

        public IEnumerable<Subject> Party => [];
        public byte Level { get; set; } = 11;
        public byte CasterLevel(byte spell) => Level;
        public bool InRange(Subject carrier, byte range, Subject creature) => true;
        public void RemoveSpell(Subject creature, byte spell) => Log.Add($"forget {spell}");
        public void EndActions(Subject creature) => Log.Add("end");
        public void InflictDamage(Subject creature, byte damage) => creature.HitPoints -= damage;
        public void CreatureDowned(Subject creature) => Log.Add("falls");
        public void RecalcStats(Subject creature) => Log.Add("recalc");
        public byte WeaponPlus(Subject creature) => (byte)(Weapon?.Plus ?? 0);
        public DamagingWeaponInfo? FindDamagingWeapon(Subject creature) => Weapon;
        public IReadOnlyList<Subject> BuildTargetList(Subject seeker, byte range) => [seeker, .. Near];
        public bool RollSavingThrow(Subject creature, byte saveType, byte modifier) => Saves;
        public byte Distance(Subject creature, Subject? target) => Apart;
        public void ShowImmolation(Subject creature) => Log.Add($"burst {creature.X},{creature.Y}");
        public EffectSpellInfo? Spell(byte spell) => Row;
        public bool HasSpiritualHammer(Subject creature) => Hammer;
        public void RemoveSpiritualHammer(Subject creature) => Hammer = false;

        public bool GiveSpiritualHammer(Subject creature)
        {
            Hammer = !HandsFull;
            return Hammer;
        }

        public void CreatureMessage(Subject creature, string text, bool pause) => Log.Add(text);
        public void NameAnimation(Subject creature, bool effect, string text) => Log.Add("*" + text);
        public void SpellLine(string text) => Log.Add(text);
        public bool LogsClears { get; init; }
        public void ClearWindow()
        {
            if (LogsClears)
            {
                Log.Add("(clear)");
            }
        }
        public void Pause() => Log.Add("pause");
    }

    private sealed class Engine(Game game, bool inCombat, EffectHandlerTexts texts, int[] rolls)
        : GoldBoxEffectEngine<Subject>(game, Tables, texts, new Rolls(rolls))
    {
        public override bool InCombat => inCombat;
        public override int CurrentAttackRoll { get; set; }
        public override int RoundNumber => 1;
        public override bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon) => weapon.WeaponClass == 7;
        public override void RecalcAbility(Subject creature, int ability) { }
    }

    private static readonly EffectTables Tables = new()
    {
        Conditions = new Dictionary<byte, byte[]> { [EffectCondition.DamageTaken] = [(byte)EffectKind.ResistFire] },
        EndAtZeroHitPoints = [],
        AuraRanges = new Dictionary<byte, byte>(),
        NotStoppedByResistance = [],
        AbilityAfterRemoval = new Dictionary<byte, int[]>(),
        Texts = new()
        {
            Unaffected = "", Cured = "", Killed = "killed", LostSpell = "lost", GoesDown = "down", DyingSuffix = "", TakesPrefix = "takes ",
            PointsOfDamage = "", OnePointOfDamage = "takes 1", FromFire = " fire", FromCold = "", FromElectricity = "", FromAcid = "",
            FromMagic = " magic",
        },
    };

    private static readonly EffectHandlerTexts HandlerTexts = new()
    {
        Unaffected = "unaffected", LostSpell = "lost", FullyHealed = "full", PartiallyHealed = "partial", Silenced = "silenced",
        Coughing = "coughing", FightingSnakes = "snakes", GainsItem = "gains", LostImage = "image", AvoidsIt = "avoids",
        ReflectsSpell = "reflects", RunsAway = "runs", Confused = "confused", Berserk = "berserk", Enraged = "enraged", Ages = "ages",
        Terrified = "terrified", EvilStench = "stench", AffectedByStench = "affected", Paralyzed = "paralyzed", Poisoned = "poisoned",
        Zapped = "zapped", PoisonCollapse = "collapses",
    };

    private static Engine Make(Game game, bool inCombat = true, params int[] rolls) =>
        new(game, inCombat, HandlerTexts, rolls) { Messages = game };

    private static Engine Make(Game game, EffectHandlerTexts texts, params int[] rolls) => new(game, true, texts, rolls) { Messages = game };

    private static void Run(Engine engine, EffectKind effect, Subject creature, bool removed = false) =>
        engine.CallHandler((byte)effect, creature, EffectEngine<Subject>.Find(creature, (byte)effect), removed);

    private static Effect Node(EffectKind effect, byte strength = 0) => new((byte)effect, 10, strength, 0);

    private static bool Has(Subject creature, EffectKind effect) => EffectEngine<Subject>.Find(creature, (byte)effect) is not null;

    // CoK 916-922, DKK 846-862. Decided EH-1: the queued spell is lost in both games.
    [Fact]
    public void SilenceStopsItemsAndCastingAndLosesTheQueuedSpell()
    {
        var game = new Game();
        var creature = new Subject { CanUseItem = true, CanCast = true, SpellCast = 9 };

        Run(Make(game), EffectKind.Silence, creature);

        Assert.False(creature.CanUseItem || creature.CanCast);
        Assert.Equal(["silenced", "lost", "forget 9", "end"], game.Log);
    }

    // CoK 1004-1014, DKK 935-945. User, 2026-12-29: each image struck takes 16, keeping the casting level in the low nibble,
    // and the effect ends with the last one.
    [Theory]
    [InlineData(37, 21)]
    [InlineData(21, null)]
    public void AStruckMirrorImageIsGone(byte strength, int? left)
    {
        var creature = new Subject { Effects = [Node(EffectKind.MirrorImage, strength)] };

        Run(Make(new Game(), true, 2), EffectKind.MirrorImage, creature);

        Assert.Equal(left, (int?)EffectEngine<Subject>.Find(creature, (byte)EffectKind.MirrorImage)?.Strength);
    }

    // CoK 1021-1035, DKK 952-964. Decided EH-3: 2 worse, front and rear, on the figures just worked out.
    [Fact]
    public void CoughingMakesBothArmorClassesTwoWorse()
    {
        var game = new Game();
        var creature = new Subject { CanUseItem = true };

        Run(Make(game), EffectKind.StinkingCough, creature);

        Assert.Equal((7, 8), (creature.FrontArmorClass, creature.RearArmorClass));
        Assert.Equal(["coughing", "recalc"], game.Log);
    }

    // RemoveEffect (fxengine.pas, both games) takes the node itself out after its handler. EffDisplaced (CoK 1887-1895, DKK 1578-1586)
    // ignores the removed flag and changes the node's strength, which must not leave a changed copy behind.
    [Fact]
    public void AnEffectThatChangesItsOwnStrengthAsItEndsIsStillRemoved()
    {
        var creature = new Subject { Effects = [new((byte)EffectKind.MagicCloak, 10, 0, 1), Node(EffectKind.Silence)] };
        var engine = Make(new Game());

        engine.RemoveEffect(creature, (byte)EffectKind.MagicCloak);

        Assert.Equal([(byte)EffectKind.Silence], creature.Effects.Select(effect => effect.Id));
        Assert.Equal(-1, engine.CurrentAttackRoll);
    }

    // CoK 994-1002, DKK 924-933: in combat, 1 on the attack roll against a target of the kind flag $80.
    [Theory]
    [InlineData(0x80, true, 1)]
    [InlineData(0x7F, true, 0)]
    [InlineData(0x80, false, 0)]
    public void ADwarfHitsItsKindOfFoeBetter(int flags, bool inCombat, int bonus)
    {
        var creature = new Subject { Target = new Subject { TypeFlags = (byte)flags } };
        var engine = Make(new Game(), inCombat);

        Run(engine, EffectKind.DwarfThac0, creature);

        Assert.Equal(bonus, engine.CurrentAttackRoll);
    }

    // CoK 1016-1019, DKK 947-950: the damage loses a quarter, rounded down.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(11, 9)]
    [InlineData(255, 192)]
    public void EnfeeblementTakesAQuarterOffTheDamage(int damage, int left)
    {
        var engine = Make(new Game());
        engine.State.CurrentDamage = (byte)damage;

        Run(engine, EffectKind.Enfeeble, new Subject());

        Assert.Equal(left, engine.State.CurrentDamage);
    }

    // CoK 1941-1944: element bit $02 is cold.
    [Theory]
    [InlineData(0x02, 0)]
    [InlineData(0x0A, 0)]
    [InlineData(0x01, 12)]
    public void ImmunityToColdStopsOnlyColdDamage(int element, int left)
    {
        var engine = Make(new Game());
        engine.State.ElementMask = (byte)element;
        engine.State.CurrentDamage = 12;

        Run(engine, EffectKind.ImmuneCold, new Subject());

        Assert.Equal(left, engine.State.CurrentDamage);
    }

    // CoK 1982-1987 and 2076-2082, DKK 1677-1684 and 1798-1805: ranger levels (6 here) against flag $08, 3 against flag $20.
    [Theory]
    [InlineData(EffectKind.RangerBonusDamage, 0x08, true, 16)]
    [InlineData(EffectKind.RangerBonusDamage, 0x20, true, 10)]
    [InlineData(EffectKind.RangerBonusDamage, 0x08, false, 10)]
    [InlineData(EffectKind.BonusDamageVsType, 0x20, true, 13)]
    [InlineData(EffectKind.BonusDamageVsType, 0x08, true, 10)]
    [InlineData(EffectKind.BonusDamageVsType, 0x20, false, 10)]
    public void DamageBonusesNeedTheirKindOfTargetInAFight(EffectKind effect, int flags, bool inCombat, int damage)
    {
        var creature = new Subject { Target = new Subject { TypeFlags = (byte)flags } };
        var engine = Make(new Game(), inCombat);
        engine.State.CurrentDamage = 10;

        Run(engine, effect, creature);

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // CoK 2067-2074 EffDragonlance: against target flag $01 the damage is the wielder's hit points.
    [Theory]
    [InlineData(0x01, true, 17)]
    [InlineData(0x02, true, 10)]
    [InlineData(0x01, false, 10)]
    public void ADragonlanceDoesItsWieldersHitPoints(int flags, bool inCombat, int damage)
    {
        var creature = new Subject { HitPoints = 17, Target = new Subject { ImmunityFlags = (byte)flags } };
        var engine = Make(new Game(), inCombat);
        engine.State.CurrentDamage = 10;

        Run(engine, EffectKind.DamageEqualsHitPoints, creature);

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // CoK 835-856, DKK 782-803.
    [Fact]
    public void CharmTurnsAMonsterAndGivesItBack()
    {
        var game = new Game();
        var engine = Make(game);
        var creature = new Subject { Side = CombatSide.Player, Effects = [Node(EffectKind.Charm, 0x80)] };

        Run(engine, EffectKind.Charm, creature);

        // The caster's side is bit $80 of the strength; the old side goes to bit $40.
        Assert.Equal((CombatSide.Enemy, (byte)0xB3, true), (creature.Side, creature.Npc, creature.QuickFight));
        Assert.Equal(0xA0, creature.Effects[0].Strength);
        Assert.Equal(100, engine.State.MoraleValue);

        Run(engine, EffectKind.Charm, creature, removed: true);
        Assert.Equal((CombatSide.Player, (byte)0, false), (creature.Side, creature.Npc, creature.QuickFight));
    }

    // CoK 1717-1745, DKK 1486-1511; CoK 1997-2019, DKK 1717-1736.
    [Theory]
    [InlineData(EffectKind.Berserk, false)]
    [InlineData(EffectKind.Effect107, true)]
    public void ABerserkCreatureFightsTheNearestFromTheOtherSide(EffectKind effect, bool mayCast)
    {
        var game = new Game();
        var nearest = new Subject { Side = CombatSide.Player };
        game.Near.Add(nearest);
        var creature = new Subject { Side = CombatSide.Player, CanCast = true, Npc = 0x90 };

        Run(Make(game), effect, creature);

        Assert.Same(nearest, creature.Target);
        Assert.Equal((CombatSide.Enemy, (byte)0xB2, mayCast), (creature.Side, creature.Npc, creature.CanCast));
    }

    // fxengine.pas:CheckSpellResistance (DKK 311-329): d100 <= resistance + (11 - caster level) x 5, in a Byte, zeroes the damage
    // and the effect. A chance below 0 wraps, so it always resists.
    [Theory]
    [InlineData(9, 40, true)]
    [InlineData(9, 41, false)]
    [InlineData(13, 20, true)]
    [InlineData(13, 21, false)]
    [InlineData(20, 100, true)]
    public void SpellResistanceDependsOnTheCastersLevel(byte level, int roll, bool resisted)
    {
        var game = new Game { Level = level };
        var creature = new Subject { SpellResistance = 30 };
        var engine = Make(game, true, roll);
        engine.State.CurrentEffectId = 5;
        engine.State.ElementMask = 0x08;
        engine.State.CurrentDamage = 9;

        engine.CheckSpellResistance(creature);

        Assert.Equal(resisted ? (0, 0) : (9, 5), ((int)engine.State.CurrentDamage, (int)engine.State.CurrentEffectId));
    }

    // CoK 1070-1108, DKK 1000-1034.
    [Theory]
    [InlineData(10, "*runs")]
    [InlineData(60, "*confused")]
    [InlineData(80, "*berserk")]
    [InlineData(81, "*enraged")]
    public void ConfusionDoesOneOfFourThings(int roll, string first)
    {
        var game = new Game { LogsClears = true };
        var creature = new Subject { Effects = [Node(EffectKind.Confused)] };

        Run(Make(game, true, roll), EffectKind.Confused, creature);

        Assert.Equal(first, game.Log[0]);
        // The window is cleared straight after the two that only show the name's animation.
        if (roll is 60 or 81)
        {
            Assert.Equal("(clear)", game.Log[1]);
        }
        Assert.Equal(roll == 10, creature.Panicked);
        Assert.Equal(roll != 10, Has(creature, EffectKind.Confused)); // the save failed
    }

    // CoK 1599-1622, DKK 1424-1446.
    [Fact]
    public void DragonFearLeavesTheImmuneAndItsOwnSideAlone()
    {
        var game = new Game();
        var foe = new Subject { Side = CombatSide.Player };
        var immune = new Subject { Side = CombatSide.Player, Effects = [Node(EffectKind.ImmuneFear)] };
        var friend = new Subject { Side = CombatSide.Enemy };
        game.Near.AddRange([foe, immune, friend]);

        Run(Make(game), EffectKind.FrightenAdjacent, new Subject { Side = CombatSide.Enemy });

        Assert.Equal((true, false, false), (foe.Panicked, immune.Panicked, friend.Panicked));
        Assert.True(Has(foe, EffectKind.Fear));
    }

    // CoK 1412-1428, DKK 1209-1225. Decided EH-5: flag $08 stops poison.
    [Theory]
    [InlineData(0, CreatureStatus.Dead)]
    [InlineData(0x08, CreatureStatus.Okay)]
    public void PoisonKillsUnlessTheTargetIsImmune(byte immunity, CreatureStatus expected)
    {
        var target = new Subject { ImmunityFlags = immunity };

        Run(Make(new Game()), EffectKind.PoisonAttack, new Subject { Target = target });

        Assert.Equal(expected, target.Status);
    }

    // CoK 1880-1885, DKK 1572-1576.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AGhoulsTouchDoesNotParalyzeElves(bool elf, bool held)
    {
        var target = new Subject { IsElf = elf };

        Run(Make(new Game()), EffectKind.ParalyzeNonElves, new Subject { Target = target });

        Assert.Equal(held, Has(target, EffectKind.Held));
    }

    // CoK 2048-2063, DKK 1767-1782.
    [Fact]
    public void AnAttackerNextToAShockShieldTakesTwiceItsDamage()
    {
        var game = new Game();
        var engine = Make(game);
        var attacker = new Subject();
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 3;
        engine.State.ElementMask = 0x02;

        Run(engine, EffectKind.ShockAttacker, new Subject());

        Assert.Equal(4, attacker.HitPoints);
        Assert.Equal((3, 0x02), (engine.State.CurrentDamage, engine.State.ElementMask));
        Assert.Equal(["zapped", "*takes 6 magic"], game.Log);
    }

    // CoK 1973-1980, DKK 1667-1675.
    [Theory]
    [InlineData(false, 9, 0, 0)]
    [InlineData(false, 9, 1, 8)]
    [InlineData(true, 3, 0, 0)]
    [InlineData(true, 4, 0, 8)]
    public void OnlyAMagicWeaponOrAStrongMonsterHurts(bool monster, int level, int plus, int damage)
    {
        var engine = Make(new Game { Weapon = new(plus, 0) });
        engine.State.CurrentCreature = new Subject { IsMonster = monster, HighestLevel = level };
        engine.State.CurrentDamage = 8;

        Run(engine, EffectKind.NeedsMagicWeapon, new Subject());

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // CoK 1899-1905 (defenseFlags), DKK 1597-1603 (wpnClass): the game says which weapons are halved.
    [Theory]
    [InlineData(7, 4)]
    [InlineData(1, 8)]
    public void TheGameSaysWhichWeaponClassesAreHalved(byte weaponClass, int damage)
    {
        var engine = Make(new Game { Weapon = new(0, weaponClass) });
        engine.State.CurrentCreature = new Subject();
        engine.State.CurrentDamage = 8;

        Run(engine, EffectKind.HalfDamageFromWeaponClass, new Subject());

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // CoK 1206-1238, DKK 1071-1106.
    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(2, 1, false)]
    public void PlainMissilesFromAfarAreAvoided(byte apart, int plus, bool avoided)
    {
        var game = new Game { Apart = apart, Weapon = new(plus, 0) };
        var engine = Make(game, true, 100);
        engine.State.CurrentCreature = new Subject();
        engine.CurrentAttackRoll = 15;

        Run(engine, EffectKind.ProtectionFromMissiles, new Subject());

        Assert.Equal(avoided ? -1 : 15, engine.CurrentAttackRoll);
        Assert.Equal(avoided, game.Log.Contains("avoids"));
    }

    // CoK 1395-1400 and charhlp.pas 1341-1353; DKK 1192-1197 and charhlp.pas 1353-1363.
    [Theory]
    [InlineData(10, 11, "partial")]
    [InlineData(19, 20, "full")]
    public void ConstitutionRegenerationHealsAndSaysSo(byte before, byte after, string message)
    {
        var game = new Game();
        var creature = new Subject { HitPoints = before };

        Run(Make(game, false), EffectKind.ConstitutionRegeneration, creature, removed: true);

        Assert.Equal(after, creature.HitPoints);
        Assert.Equal(message, Assert.Single(game.Log));
        Assert.Equal(60, Assert.Single(creature.Effects).Duration);
    }

    // CoK 1124-1132, DKK 1050-1062.
    [Fact]
    public void HasteAgesACreatureOnlyTheFirstTime()
    {
        var engine = Make(new Game());
        var creature = new Subject { Effects = [Node(EffectKind.Hasted)] };
        engine.State.AdjustedAttackRate = 2;
        engine.State.MovementRate = 12;

        Run(engine, EffectKind.Hasted, creature);
        Run(engine, EffectKind.Hasted, creature);

        Assert.Equal(21, creature.Age);
        Assert.Equal((8, 48), (engine.State.AdjustedAttackRate, engine.State.MovementRate));
    }

    // CoK 1579-1597, DKK 1404-1422.
    [Theory]
    [InlineData(10, 15, true)]
    [InlineData(1, 7, true)]
    [InlineData(2, 7, false)]
    [InlineData(1, 8, false)]
    public void ASpellIsReflectedByItsTargetingAndTheRoll(int roll, byte targeting, bool reflected)
    {
        var engine = Make(new Game { Row = new(3, targeting) }, true, roll);
        var caster = new Subject();
        var target = new Subject();
        engine.State.CurrentCreature = caster;
        engine.State.SpellTargets.Add(target);

        Run(engine, EffectKind.ReflectSpell, target);

        Assert.Same(reflected ? caster : target, engine.State.SpellTargets[0]);
    }

    // CoK 1402-1406, DKK 1199-1203.
    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 8)]
    public void AMinorGlobeStopsSpellsBelowTheFourthLevel(int level, int damage)
    {
        var engine = Make(new Game { Row = new(level, 0) });
        engine.State.CurrentSpellIndex = 1;
        engine.State.CurrentDamage = 8;

        Run(engine, EffectKind.MinorGlobe, new Subject());

        Assert.Equal(damage, engine.State.CurrentDamage);
    }

    // CoK 937-983, DKK 874-913.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SpiritualHammerIsGivenWhenThereIsRoomAndTakenBack(bool full, bool given)
    {
        var game = new Game { HandsFull = full };
        var engine = Make(game);

        Run(engine, EffectKind.SpiritualHammer, new Subject());
        Assert.Equal(given, game.Hammer);
        Assert.Equal(given, game.Log.Contains("gains"));

        Run(engine, EffectKind.SpiritualHammer, new Subject(), removed: true);
        Assert.False(game.Hammer);
    }

    // CoK 784-807, DKK 732-754.
    [Theory]
    [InlineData(1, 11, 42)] // 1 + 5 + 3 + 2; 40 + strength 2
    [InlineData(2, 7, 42)] // 1 + 5 + 1; 40 + dexterity 17's 2
    public void AFixedDiceAttackIsStrongerCloseUp(byte apart, int damage, int thac0)
    {
        var engine = Make(new Game { Apart = apart, Weapon = new(1, 0) }, true, 5);
        var creature = new Subject();

        Run(engine, EffectKind.FixedDiceAttack, creature);

        Assert.Equal((damage, thac0), (engine.State.CurrentDamage, creature.AdjustedThac0));
    }

    // EH-4: the games differ, so the shared engine has no handler and each game registers its own.
    [Fact]
    public void DisruptionIsLeftToTheGames()
    {
        var game = new Game();
        var target = new Subject { TypeFlags = 0x02 };

        Run(Make(game), EffectKind.Disruption, new Subject { Target = target });

        Assert.Empty(game.Log);
        Assert.Equal(CreatureStatus.Okay, target.Status);
    }

    // CoK 924-935, DKK 864-872. Decided EH-11: DKK's rule in both games.
    [Theory]
    [InlineData(true, CreatureStatus.Unconscious)]
    [InlineData(false, CreatureStatus.Okay)]
    public void WhenSlowPoisonEndsAPoisonedCreatureCollapsesStillPoisoned(bool poisoned, CreatureStatus expected)
    {
        var game = new Game();
        var creature = new Subject { Effects = [new((byte)EffectKind.SlowPoisonHit, 10, 0, 1)] };
        if (poisoned)
        {
            creature.Effects = [.. creature.Effects, Node(EffectKind.Poisoned)];
        }

        Run(Make(game), EffectKind.SlowPoisonEnd, creature, removed: true);

        Assert.Equal(expected, creature.Status);
        Assert.Equal(poisoned, Has(creature, EffectKind.Poisoned));
        Assert.Equal(poisoned, game.Log.Contains("collapses"));
        Assert.False(Has(creature, EffectKind.SlowPoisonHit));
    }

    // CoK 1278-1294, DKK 1387-1402. Decided EH-12: fire damage and the burst in both games, and the line only in CoK.
    [Theory]
    [InlineData("immolates")]
    [InlineData(null)]
    public void ImmolateBurnsTheNeighborsWithFire(string? line)
    {
        var game = new Game();
        var plain = new Subject();
        var resistant = new Subject { Effects = [Node(EffectKind.ResistFire)] };
        game.Near.AddRange([plain, resistant]);
        var creature = new Subject { X = 4, Y = 7 };

        Run(Make(game, HandlerTexts with { Immolates = line }, 6, 6), EffectKind.BurstAroundSelf, creature);

        Assert.Equal((10, 4, 7), (creature.HitPoints, plain.HitPoints, resistant.HitPoints));
        string[] shown = line is null ? ["burst 4,7"] : [line, "burst 4,7"];
        Assert.Equal([.. shown, "*takes 6 fire", "*takes 3 fire"], game.Log);
    }
}
