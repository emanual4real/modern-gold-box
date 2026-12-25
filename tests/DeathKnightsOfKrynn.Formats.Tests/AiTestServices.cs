using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Tests;

/// <summary>A fake of the services of the AI, each member settable by a test.</summary>
internal sealed class AiTestServices : ICombatAiServices
{
    public List<string> Log { get; } = [];
    public int UndeadCount { get; set; }
    public bool AntiMagic { get; set; }
    public bool MagicOn { get; set; }
    public byte HostileHpPercent { get; set; } = 100;
    public byte MoraleBase { get; set; } = 50;
    public int EnemyCount { get; set; } = 1;
    public bool Keystroke { get; set; }
    public bool HasTarget { get; set; } = true;
    public bool TurnUndeadTarget { get; set; }
    public byte Spell { get; set; }
    public Func<byte, byte, bool> ItemSpellAccepted { get; set; } = (_, _) => false;
    public List<(byte Spell, byte Priority)> ItemSpellsAsked { get; } = [];
    public int? UsedItem { get; private set; }

    public bool AcceptsItemSpell(RoundCreature creature, byte spell, byte minimumPriority)
    {
        ItemSpellsAsked.Add((spell, minimumPriority));
        return ItemSpellAccepted(spell, minimumPriority);
    }

    public void UseItem(RoundCreature creature, int itemIndex) => UsedItem = itemIndex;
    public byte AiPriority { get; set; }
    public bool Cast { get; set; } = true;
    public bool Helpless { get; set; }
    public bool Ranged { get; set; }
    public byte Morale { get; set; } = 0xFF; // 0xFF: leave the value alone
    public byte EnemyMovement { get; set; }
    public byte Movement { get; set; } = 24;
    public int MoveAttackTurns { get; set; } = 1;

    public int EnemyTeamCount(RoundCreature creature) => EnemyCount;

    public bool AcquireTarget(RoundCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies)
    {
        Log.Add($"acquire{(dropCurrent ? "-drop" : "")}");
        return HasTarget;
    }

    public bool CheckKeystroke(RoundCreature creature) { Log.Add("key"); return Keystroke; }
    public void ClearMessages() => Log.Add("clear");
    public void PrintPanic(RoundCreature creature) => Log.Add("panic");
    public void PrintForcedToFlee(RoundCreature creature) => Log.Add("forced");
    public void PrintGuarding() => Log.Add("guarding");
    public void CastSpell(RoundCreature creature) => Log.Add("cast-begun");
    public bool FindTurnUndeadTarget(RoundCreature creature, sbyte best) => TurnUndeadTarget;
    public void TurnUndead(RoundCreature creature) => Log.Add("turn-undead");
    public byte PickCastableSpell(RoundCreature creature) => Spell;
    public byte SpellAiPriority(byte spell) => AiPriority;
    public bool CastSpellCombat(RoundCreature creature, byte spell) { Log.Add("cast"); return Cast; }
    public void EquipWeaponAndArmor(RoundCreature creature) => Log.Add("equip");

    public bool AiMoveAttack(RoundCreature creature)
    {
        Log.Add("move-attack");
        return --MoveAttackTurns <= 0;
    }

    public bool IsHelpless(RoundCreature creature) => Helpless;
    public bool HasRangedWeapon(RoundCreature creature) => Ranged;
    public void RemoveAiEffects(RoundCreature creature) => Log.Add("remove-ai");
    public byte AdjustMorale(RoundCreature creature, byte morale) => Morale == 0xFF ? morale : Morale;
    public byte HighestEnemyMovement(RoundCreature creature) => EnemyMovement;
    public byte RecalcMovement(RoundCreature creature) => Movement;
    public void Surrender(RoundCreature creature, CreatureStatus status)
    {
        Log.Add("surrender");
        creature.Character = creature.Character.With(_w => { _w.Status = status; _w.Enabled = false; });
    }

    // The move and attack members.
    public int MapFacing { get; set; }
    public Func<RoundCreature, int, AiProbe> ProbeFunc { get; set; } = (_, _) => new AiProbe(0, 5, false, false);
    public List<int> Probed { get; } = [];
    public bool SaveResult { get; set; }
    public bool Slot2 { get; set; }
    public byte Toward { get; set; }
    public Queue<bool> Flee { get; } = new();
    public bool BandageForAi { get; set; }
    public byte Range { get; set; } = 1;
    public bool Targetable { get; set; } = true;
    public bool LineClear { get; set; } = true;
    public ushort LineDistance { get; set; } = 2;
    public int TargetCount { get; set; }
    public List<RoundCreature> Targets { get; } = [];
    public bool Throwable { get; set; }
    public byte DistanceBetween { get; set; } = 1;
    public bool Swept { get; set; }
    public bool FoundRanged { get; set; }
    public Func<RoundCreature, RoundCreature, bool, bool> Attack { get; set; } = (_, _, _) => true;
    public List<int> StepDirections { get; } = [];

    public AiProbe Probe(RoundCreature creature, int direction)
    {
        Probed.Add(direction);
        return ProbeFunc(creature, direction);
    }

    public bool RollSavingThrow(RoundCreature creature) => SaveResult;
    public void ShowMovePrompt(int steps) => Log.Add($"prompt{steps}");
    public bool HasEquipped(RoundCreature creature, int slot) => Slot2;
    public byte DirectionToward(RoundCreature creature, RoundCreature? target) => Toward;
    public bool AttemptFlee(RoundCreature creature) { Log.Add("flee"); return Flee.Count > 0 && Flee.Dequeue(); }

    public void BeginStep(RoundCreature creature, int direction, bool movementOption)
    {
        Log.Add("begin-step");
        StepDirections.Add(direction);
    }

    public void MoveCreature(RoundCreature creature) => Log.Add("move");
    public void ConsiderTerrainEffectsAfterStep(RoundCreature creature) => Log.Add("terrain-after");
    public void TriggerMonsterSpecial(RoundCreature creature) => Log.Add("special");
    public bool BandageDyingForAi() => BandageForAi;
    public byte WeaponRange(RoundCreature creature) => Range;
    public bool CanTarget(RoundCreature creature, RoundCreature target) => Targetable;

    public bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance)
    {
        distance = LineDistance;
        return LineClear;
    }

    public int CountTargets(RoundCreature creature, byte range) => TargetCount;
    public RoundCreature TargetAt(int pick) => Targets[pick - 1];
    public bool HasThrowableWeapon(RoundCreature creature) => Throwable;
    public byte Distance(RoundCreature creature, RoundCreature target) => DistanceBetween;
    public void ScrollViewToward(RoundCreature creature, RoundCreature target) => Log.Add("scroll");
    public bool SweepAttack(RoundCreature creature, RoundCreature target) => Swept;
    public void NoteAttackDirection(RoundCreature creature, RoundCreature target) => Log.Add("note");
    public bool FindDamagingRangedWeapon(RoundCreature creature) => FoundRanged;

    public bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged)
    {
        Log.Add(ranged ? "attack-ranged" : "attack");
        return Attack(creature, target, ranged);
    }
}
