using ModernGoldBox.Scripting;
using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclEncounterState
{
    private readonly List<EclMonsterGroup> monsters = [];

    public const int MaximumCreatures = MonsterGroupRules.MaximumMonsters;

    public IReadOnlyList<EclMonsterGroup> Monsters => monsters;
    public int CreatureCount { get; private set; }
    public byte MonsterPicture { get; private set; }
    public byte SetupPicture { get; private set; }
    public byte RequestedDistance { get; private set; }
    public byte Distance { get; private set; }
    public byte PartySurpriseModifier { get; private set; }
    public byte EnemySurpriseModifier { get; private set; }
    public byte SurpriseMask { get; private set; }
    // DECIDED (user, 2026-12-25, CS-5; DUEL CODE, a candidate for removal): Champions of Krynn never sets GDVars.duelFlag
    // nonzero. gameinit.pas:166,276 and eclvm.pas:994 only clear it; combatst.pas:777, postcbt.pas:57,177,181,290-319 and
    // eclvm.pas:920 only read it. Every duel branch is unreachable in the original, so duels are not a game feature. The
    // flag and its branches are kept, settable only by tests, and may be removed later with DKK's
    // (docs/dev/krynn/dkk/compare/combatst.md, "Duel code").
    public bool Duel { get; private set; }

    public void LoadMonster(
        byte creatureId,
        byte requestedCount,
        byte combatPictureId,
        ushort dungeonLevel = 0)
    {
        var count = (byte)MonsterGroupRules.Size(requestedCount, CreatureCount);
        if (count == 0)
        {
            return;
        }

        // eclvm.pas:258-265: the hit-point scaling reads dungeonLevel at load
        // time; EclCombatEncounterFactory applies it to each copy.
        monsters.Add(new(
            creatureId,
            count,
            combatPictureId,
            dungeonLevel));
        CreatureCount += count;
    }

    public void SetupMonster(
        byte monsterPicture,
        byte requestedDistance,
        byte setupPicture,
        ExplorationMapState? mapState,
        bool view3d)
    {
        MonsterPicture = monsterPicture;
        RequestedDistance = requestedDistance;
        SetupPicture = setupPicture;
        var maximum = view3d
            ? mapState?.MaximumOpenDistance() ??
                throw new ArgumentNullException(
                    nameof(mapState),
                    "A 3D encounter setup requires map state.")
            : 2;
        Distance = (byte)Math.Min(requestedDistance, maximum);
    }

    /// <summary>
    /// ENCOUNTER MENU's setup (eclvm.pas:EclEncounter, lines 1262 and
    /// 1269-1271): the requested distance, capped by the open distance
    /// ahead.
    /// </summary>
    public void BeginMenu(
        byte spriteId,
        ushort requestedDistance,
        byte pictureId,
        byte maximumOpenDistance)
    {
        // Lines 1261 and 1263: approachA and approachB, which a later
        // APPROACH redraws with (line 333).
        MonsterPicture = spriteId;
        SetupPicture = pictureId;
        // PORT DEFECT: distReq is a zone-1 Word (line 1262); this state
        // keeps a Byte. The register written by EclEncounterEventHandler
        // keeps the word, and the distance itself is at most 2.
        RequestedDistance = unchecked((byte)requestedDistance);
        Distance = (byte)EncounterMenu.StartingDistance(
            requestedDistance,
            maximumOpenDistance);
    }

    /// <summary>
    /// One step nearer (eclvm.pas:EclApproach, lines 330-332).
    /// </summary>
    /// <returns>True when the distance fell, so the monster is redrawn.</returns>
    public bool Approach()
    {
        if (Distance > 0)
        {
            Distance--;
            return true;
        }
        return false;
    }

    public void SetSurpriseModifiers(
        byte partyModifier,
        byte enemyModifier)
    {
        PartySurpriseModifier = partyModifier;
        EnemySurpriseModifier = enemyModifier;
    }

    public void SetSurpriseMask(byte surpriseMask) =>
        SurpriseMask = surpriseMask;

    public void SetDistance(byte distance) => Distance = distance;

    public void SetDuel(bool duel) => Duel = duel;

    public void Restore(
        byte distance,
        byte surpriseMask)
    {
        RequestedDistance = distance;
        Distance = distance;
        SurpriseMask = surpriseMask;
    }

    /// <summary>After a fight: the loaded creatures are gone.</summary>
    public void Clear()
    {
        monsters.Clear();
        ClearCounts();
    }

    /// <summary>
    /// eclvm.pas:EclClearMonsters, lines 693-715: only the counts are zeroed. Creatures already loaded stay linked
    /// after the party, so the next fight includes them.
    /// </summary>
    public void ClearCounts()
    {
        CreatureCount = 0;
        // Distance is zone1^.monsterDist, which clearing the monsters
        // leaves alone (eclvm.pas:EclClearMonsters, lines 693-710).
        MonsterPicture = 0;
        SetupPicture = 0;
        RequestedDistance = 0;
        PartySurpriseModifier = 0;
        EnemySurpriseModifier = 0;
        SurpriseMask = 0;
    }
}
