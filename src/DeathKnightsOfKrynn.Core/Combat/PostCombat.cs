using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The state PostCbt reads and leaves (GDVars and the zone's flags).</summary>
public sealed class PostCombatState
{
    /// <summary>GDVars.duelFlag: the fight is a duel.</summary>
    public bool Duel { get; set; }

    /// <summary>GDVars.demoMode.</summary>
    public bool DemoMode { get; set; }

    /// <summary>zone0^.mirrorDuel: no experience is given.</summary>
    public bool MirrorDuel { get; set; }

    /// <summary>zone1^.reviveFlag: the fallen are brought back at the end.</summary>
    public bool Revive { get; set; }

    /// <summary>zone1^.noCombatItems: the monsters' items are not collected.</summary>
    public bool NoCombatItems { get; set; }

    /// <summary>zone1^.partySize.</summary>
    public int PartySize { get; set; }

    /// <summary>zone1^.combatResult: $80 lost, $81 fled.</summary>
    public byte CombatResult { get; set; }

    /// <summary>GDVars.pooledMoney[4..6]: steel, gems and jewelry the fight pooled.</summary>
    public long[] PooledMoney { get; } = new long[3];

    /// <summary>GDVars.treasureItems and prevTreasure.</summary>
    public TreasurePile Treasure { get; } = new();

    /// <summary>GDVars.monstersKilled.</summary>
    public bool MonstersKilled { get; set; }

    /// <summary>GDVars.nonAnimCount: party members out of the fight (down or animated).</summary>
    public int NonAnimCount { get; set; }

    /// <summary>GDVars.partyDefeated.</summary>
    public bool PartyDefeated { get; set; } = true;

    /// <summary>GDVars.partyFled.</summary>
    public bool PartyFled { get; set; }

    /// <summary>GDVars.combatWon.</summary>
    public bool CombatWon { get; set; }

    /// <summary>GDVars.expShare: the experience each member gets.</summary>
    public long ExperienceShare { get; set; }
}

/// <summary>
/// postcbt.pas (DKK): settling a fight: DetermineLootExp (43), AwardExperience (103) and DetermineCombatResults (140), and the treasure
/// menu's data side, LootTakeItemSelection (294, the menu itself is a screen) and LootTakeItemMenu's removal.
/// </summary>
/// <param name="engine">Removes the end-of-fight effects.</param>
/// <param name="state">The fight's results.</param>
/// <param name="creatures">Everyone in party-list order: the party and its allies first, then the monsters (notPcNpc = 1).</param>
/// <param name="isNotPcNpc">combat.notPcNpc = 1: a monster or ally the roster does not hold.</param>
/// <param name="removeCreature">CharGen.RemoveCreature(False, True): takes a creature out of the party.</param>
// Unimplemented: the summary screen, the treasure menus (View, Take, Pool, Share, Detect, Exit), the "monsters rejoice" screen, PrintItemString
// for the collected items, and PostCombatCreatureCleanup (freeing the monsters); the screens (section F) show them from what is here.
public sealed class PostCombat(
    EffectEngine engine, PostCombatState state, IReadOnlyList<RoundCreature> creatures, Func<RoundCreature, bool> isNotPcNpc,
    Action<RoundCreature> removeCreature)
{
    // gdconsts.pas:1553 clearEffects: the 19 effects a fight's end clears.
    private static readonly byte[] ClearEffects = [3, 6, 11, 13, 21, 23, 27, 30, 35, 40, 52, 53, 57, 31, 77, 107, 108, 111, 118];

    private const int Enemy = 1;

    /// <summary>Whether the effects of a creature were cleared; the party's side is 0 (C_Side.PLAYER).</summary>
    private const int Player = 0;

    private const byte NonPlayer = 0x80;

    /// <summary>
    /// postcbt.pas:DetermineLootExp: each member's share. A duel gives the current character's highest level x 100. Otherwise every
    /// downed monster (enemy side, not Okay or Running) adds its experience award plus its hit dice x its base maximum hit points, its
    /// money is pooled (when it is not on the roster) and its items join the treasure unless the zone says none; the pooled steel x 2,
    /// gems x 250, jewelry x 2200 and each new item's plus x 400 are added, and the total is divided by the party size less the members
    /// out of the fight.
    /// </summary>
    /// <param name="current">GDVars.currentCharacter, for a duel.</param>
    // SOURCE DEFECT (C# requirement): postcbt.pas:93 divides by the party size less nonAnimCount, which is 0 when every member is down or
    // animated; the Pascal stops with runtime error 200. The share is 0 here.
    // Unimplemented: CharHlp.PrintItemString (the identification side effect of listing the item).
    public long DetermineLootExp(RoundCreature current)
    {
        if (state.Duel)
        {
            return current.Character.Progression.HighestLevel * 100L;
        }

        long total = 0;
        foreach (var monster in creatures)
        {
            var character = monster.Character;
            if (character.Combat.Side == Enemy && character.Status != CreatureStatus.Okay && character.Status != CreatureStatus.Running)
            {
                state.MonstersKilled = true;
                if (isNotPcNpc(monster))
                {
                    state.PooledMoney[0] += character.Money.Steel;
                    state.PooledMoney[1] += character.Money.Gems;
                    state.PooledMoney[2] += character.Money.Jewelry;
                }

                total += character.Progression.ExperienceAward + character.HitPoints.Rolled * character.HitPoints.BaseMaximum;
                if (!state.NoCombatItems)
                {
                    foreach (var item in character.Items)
                    {
                        state.Treasure.AddAtHead(item);
                    }
                }
            }
        }

        total += state.PooledMoney[0] * 2;
        total += state.PooledMoney[1] * 250;
        total += state.PooledMoney[2] * 2200;
        foreach (var item in state.Treasure.Items)
        {
            if (ReferenceEquals(item, state.Treasure.Previous))
            {
                break;
            }

            if (item.Plus > 0)
            {
                total += item.Plus * 400;
            }
        }

        var divisor = state.PartySize - state.NonAnimCount;
        return divisor == 0 ? 0 : total / divisor;
    }

    /// <summary>
    /// postcbt.pas:AwardExperience: each member in play and not animated gets <paramref name="xp"/> (nothing after a mirror duel), then its
    /// level-up flag is set. A single-class character with a high prime requisite gets 10 percent more (Wisdom over 14 for a cleric, Strength
    /// over 15 for a fighter, Strength and Wisdom over 15 for a paladin, those and Intelligence for a ranger, Intelligence for a mage,
    /// Dexterity for a thief); a two-class character gets half, a three-class one a third.
    /// </summary>
    // Note (as the source's own comment says): the cleric's Wisdom threshold is 14 where the others' is 15; a knight has no prime requisite
    // and gets the plain share (postcbt.pas:111-127).
    public void AwardExperience(long xp)
    {
        if (state.MirrorDuel)
        {
            return;
        }

        foreach (var member in creatures)
        {
            var character = member.Character;
            if (!character.Enabled || character.Status == CreatureStatus.Animated)
            {
                continue;
            }

            var abilities = character.Abilities;
            bool Over(int ability, int limit) => abilities[ability].Current > limit;
            var bonus = xp / 10 + xp;
            var share = character.Identity.CharacterClass switch
            {
                CharacterClass.Cleric => Over(2, 14) ? bonus : xp,
                CharacterClass.Fighter => Over(0, 15) ? bonus : xp,
                CharacterClass.Paladin => Over(0, 15) && Over(2, 15) ? bonus : xp,
                CharacterClass.Ranger => Over(0, 15) && Over(1, 15) && Over(2, 15) ? bonus : xp,
                CharacterClass.Mage => Over(1, 15) ? bonus : xp,
                CharacterClass.Thief => Over(3, 15) ? bonus : xp,
                CharacterClass.ClericFighter or CharacterClass.ClericRanger or CharacterClass.ClericMage or CharacterClass.ClericThief
                    or CharacterClass.FighterMage or CharacterClass.FighterThief or CharacterClass.MageThief => xp / 2,
                CharacterClass.ClericFighterMage or CharacterClass.FighterMageThief => xp / 3,
                _ => xp,
            };
            character = character with { Progression = character.Progression with { Experience = (int)(character.Progression.Experience + share) } };
            character = character with
            {
                Progression = character.Progression with { LevelUpReady = CharacterRules.CanLevelUp(character) ? (byte)1 : (byte)0 },
            };
            member.Character = character;
        }
    }

    /// <summary>
    /// postcbt.pas:DetermineCombatResults: decides whether the party fled, won or was defeated, clears the 19 end-of-fight effects from the
    /// party and awards experience on a win. Unless defeated, a running member is Okay again; an unconscious one returns if it has hit points;
    /// unconscious and dying members return at 1 hit point when the zone revives, and a dying one otherwise becomes unconscious. After a flight
    /// every member that is not running is removed instead; a defeated party is removed whole and the party size zeroed. A duel in a demo only
    /// settles the winners' experience and statuses.
    /// </summary>
    /// <param name="current">GDVars.currentCharacter, for a duel's experience.</param>
    public void DetermineCombatResults(RoundCreature current)
    {
        state.NonAnimCount = 0;
        state.PartyDefeated = true;
        state.PartyFled = false;
        var party = creatures.TakeWhile(creature => !isNotPcNpc(creature)).ToList();
        if (party.Any(member => member.Character.Status == CreatureStatus.Running))
        {
            state.PartyFled = true;
        }

        var alive = creatures.Any(member =>
            member.Character.Enabled || member.Character.Status is CreatureStatus.Unconscious or CreatureStatus.Running or CreatureStatus.Dying);
        if (state.Duel || (state.Revive && alive))
        {
            state.PartyDefeated = false;
        }

        state.CombatWon = false;
        if (!state.Duel || !state.DemoMode)
        {
            foreach (var member in party)
            {
                var status = member.Character.Status;
                if (status is CreatureStatus.Running or CreatureStatus.Animated or CreatureStatus.Okay
                    && member.Character.Combat.Side == Player && member.Character.Identity.Npc < NonPlayer)
                {
                    state.PartyDefeated = false;
                }

                if (status is CreatureStatus.Animated or CreatureStatus.Okay)
                {
                    state.CombatWon = true;
                    state.PartyFled = false;
                }

                if (!member.Character.Enabled || status == CreatureStatus.Animated)
                {
                    state.NonAnimCount++;
                }

                foreach (var effect in ClearEffects)
                {
                    engine.RemoveEffect(member, effect);
                }
            }

            if (state.CombatWon)
            {
                state.ExperienceShare = DetermineLootExp(current);
                AwardExperience(state.ExperienceShare);
            }

            if (!state.PartyDefeated)
            {
                foreach (var member in party)
                {
                    if (!state.PartyFled)
                    {
                        Revive(member);
                    }
                    else
                    {
                        state.CombatResult = 0x81;
                        if (member.Character.Status == CreatureStatus.Running)
                        {
                            member.Character = member.Character with { Status = CreatureStatus.Okay, Enabled = true };
                        }
                        else
                        {
                            removeCreature(member);
                        }
                    }
                }
            }
            else
            {
                foreach (var member in party)
                {
                    removeCreature(member);
                }

                state.PartySize = 0;
            }
        }
        else
        {
            foreach (var member in creatures)
            {
                if (member.Character.Enabled && member.Character.Status == CreatureStatus.Okay && member.Character.Combat.Side != Enemy)
                {
                    state.CombatWon = true;
                    state.ExperienceShare = DetermineLootExp(current);
                    AwardExperience(state.ExperienceShare);
                }
            }

            foreach (var member in creatures)
            {
                if (member.Character.Status is CreatureStatus.Okay or CreatureStatus.Animated)
                {
                    member.Character = member.Character with { Enabled = true };
                }

                if (member.Character.Status == CreatureStatus.Dying)
                {
                    member.Character = member.Character with { Status = CreatureStatus.Unconscious };
                }
            }
        }
    }

    private void Revive(RoundCreature member)
    {
        var character = member.Character;
        switch (character.Status)
        {
            case CreatureStatus.Running:
                member.Character = character with { Status = CreatureStatus.Okay, Enabled = true };
                break;
            case CreatureStatus.Dying when state.Revive:
                member.Character = character with
                {
                    Status = CreatureStatus.Okay, Enabled = true, HitPoints = character.HitPoints with { Current = 1 },
                };
                break;
            case CreatureStatus.Dying:
                member.Character = character with { Status = CreatureStatus.Unconscious };
                break;
            case CreatureStatus.Unconscious when character.HitPoints.Current > 0:
                member.Character = character with { Status = CreatureStatus.Okay, Enabled = true };
                break;
            case CreatureStatus.Unconscious when state.Revive:
                member.Character = character with
                {
                    Status = CreatureStatus.Okay, Enabled = true, HitPoints = character.HitPoints with { Current = 1 },
                };
                break;
        }
    }

    /// <summary>
    /// postcbt.pas:LootTakeItemSelection (294): the treasure items the Take menu lists, in the pile's order, head first. The menu, its cursor
    /// and the copy given to a character (Shop.GiveItemCopyToCreature) belong to the screens; <see cref="TreasurePile.Take"/> removes the
    /// item once a character has its copy (LootTakeItemMenu, 345-350).
    /// </summary>
    public IReadOnlyList<Item> TakeMenuItems => state.Treasure.Items;
}
