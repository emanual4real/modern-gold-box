using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The shared computer turn's services, with the reads of a DKK character answered here.</summary>
public interface ICombatAiServices : ICombatAiServices<RoundCreature>
{
    bool ICombatAiServices<RoundCreature>.HasEffect(RoundCreature creature, EffectKind kind) =>
        creature.Character.Effects.Any(effect => effect.Id == (byte)kind);

    byte ICombatAiServices<RoundCreature>.NpcByte(RoundCreature creature) => creature.Character.Identity.Npc;

    bool ICombatAiServices<RoundCreature>.IsMage(RoundCreature creature) =>
        creature.Character.Identity.CharacterClass == CharacterClass.Mage;

    int ICombatAiServices<RoundCreature>.HighestLevel(RoundCreature creature) => creature.Character.Progression.HighestLevel;

    int ICombatAiServices<RoundCreature>.Intelligence(RoundCreature creature) => creature.Character.Abilities[1].Current;

    bool ICombatAiServices<RoundCreature>.CanTurnUndead(RoundCreature creature) => TurnUndeadRules.CanTurn(creature.Character);

    IReadOnlyList<byte> ICombatAiServices<RoundCreature>.ItemSpells(RoundCreature creature) =>
        creature.Character.Items
            .Select(item => ItemRules.ItemReadable(item) || !item.Equipped || item.Special >= 0x80 ? (byte)0 : item.Effect)
            .ToArray();

    bool ICombatAiServices<RoundCreature>.HasSpells(RoundCreature creature) => creature.Character.Spells is not null;

    bool ICombatAiServices<RoundCreature>.ComputerCasts(RoundCreature creature, byte spell, IRandom random) =>
        ComputerSpells.Casts(creature, spell, SpellAiPriority(spell), random);
}

/// <summary>The shared computer turn with DKK's terrain.</summary>
public sealed class CombatAi(ICombatAiServices services, IRandom random)
    : CombatAi<RoundCreature>(services, new DeathKnightsCombatPolicy(), random);
