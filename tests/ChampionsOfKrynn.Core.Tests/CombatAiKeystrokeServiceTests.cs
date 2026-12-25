using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// combatai.pas:606-648 CheckKeystroke over every key class, quick-magic
/// state and kind of current creature.
/// </summary>
public sealed class CombatAiKeystrokeServiceTests
{
    public static TheoryData<CombatAiKey, bool, int> Domain()
    {
        var data = new TheoryData<CombatAiKey, bool, int>();
        foreach (var key in Enum.GetValues<CombatAiKey>())
        {
            foreach (var magic in new[] { false, true })
            {
                // 0: quick-fight party character, 1: quick-fight party NPC
                // (npc >= $80), 2: computer creature.
                for (var current = 0; current < 3; current++)
                {
                    data.Add(key, magic, current);
                }
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Domain))]
    public void HandlesEveryKeyAsTheSourceCaseDoes(
        CombatAiKey key,
        bool magicEnabled,
        int currentKind)
    {
        var pc = Create(1, isPartyMember: true, npc: 0x00);
        var animated = Create(2, isPartyMember: true, npc: 0x00);
        animated.Character.Status = CreatureStatus.Animated;
        var partyNpc = Create(3, isPartyMember: true, npc: 0x85);
        var enemy = Create(4, isPartyMember: false, npc: 0x85);
        // A non-party creature with a player npc byte: partyHead is the
        // whole combat list (lines 629-634).
        var enemyPc = Create(5, isPartyMember: false, npc: 0x10);
        CombatantState[] combatants = [pc, animated, partyNpc, enemy, enemyPc];
        var current = currentKind switch
        {
            0 => pc,
            1 => partyNpc,
            _ => enemy,
        };
        var initiative = current.Initiative;

        var result = CombatAiKeystrokeService.Check(
            combatants,
            current,
            key,
            magicEnabled);

        // Lines 619-626: Alt-M flips quick magic and prints its state.
        var toggled = key == CombatAiKey.ToggleMagic;
        Assert.Equal(magicEnabled ^ toggled, result.MagicEnabled);
        Assert.Equal(
            toggled ? (magicEnabled ? "Magic Off" : "Magic On") : null,
            result.BottomLine);
        // Lines 628-634: Space clears quick fight for npc < $80 and not
        // Animated, on every creature in the list.
        var space = key == CombatAiKey.ReturnToManual;
        Assert.Equal(space ? 0 : 1, pc.Character.Runtime.QuickFight);
        Assert.Equal(1, animated.Character.Runtime.QuickFight);
        Assert.Equal(1, partyNpc.Character.Runtime.QuickFight);
        Assert.Equal(1, enemy.Character.Runtime.QuickFight);
        Assert.Equal(space ? 0 : 1, enemyPc.Character.Runtime.QuickFight);
        // Lines 635-638: only the current creature back under manual
        // control finishes its turn with initiative 20.
        var tookControl = space && currentKind == 0;
        Assert.Equal(tookControl, result.TookControl);
        Assert.Equal(
            tookControl
                ? CombatSession.TurnFinishedInitiative
                : initiative,
            current.Initiative);
    }

    private static CombatantState Create(
        int id,
        bool isPartyMember,
        byte npc)
    {
        var identity = new CharacterIdentity(
            new(id),
            $"Creature {id}",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0);
        identity.SetNpc(npc);
        var character = new Character(identity, new(), new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Runtime.QuickFight = 1;
        var combatant = new CombatantState(
            character,
            isPartyMember ? CombatSide.Player : CombatSide.Enemy,
            new(id, 1),
            isPartyMember)
        {
            Initiative = 7,
        };
        return combatant;
    }
}
