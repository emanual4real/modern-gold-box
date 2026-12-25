using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// A small burst of flames about a creature's cell, with the fireball sound: an immolating creature burns those next to it.
/// </summary>
// DECIDED (user, 2026-12-25, EH-12): DKK's effhndlr.pas:1392-1394 (ScatterCombatIcon, radius 1, icon slot 24); CoK's EffImmolate
// (effhndlr.pas:1278-1294) shows nothing.
public sealed record CombatFireBurstEvent(CharacterId Creature) : CombatEvent;
