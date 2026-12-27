namespace ChampionsOfKrynn.Core.Combat;

/// <summary>The zone's attack modifiers, ShortInts as fxengine.pas:565 reads them.</summary>
public readonly record struct ZoneThac0Modifiers(sbyte Party, sbyte Monsters)
{
    /// <summary>From the zone's words, whose low byte the source keeps.</summary>
    public static ZoneThac0Modifiers FromWords(ushort party, ushort monsters) =>
        new(unchecked((sbyte)party), unchecked((sbyte)monsters));
}
