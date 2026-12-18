namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclMonsterGroup(
    byte CreatureId,
    byte Count,
    byte CombatPictureId,
    // zone0^.dungeonLevel ($3E8, the difficulty) when LOAD MONSTER ran
    // (eclvm.pas:258); 0 applies no hit-point scaling.
    ushort DungeonLevel = 0);
