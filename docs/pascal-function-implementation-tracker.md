# Pascal Source Routine Implementation Tracker

This file is generated from Pascal declarations and exact C# symbol matches.
Do not treat a no-match result as proof that a routine is intentionally absent:
it may have been split, renamed, folded into a service, or left for a later slice.

## Summary

- Pascal units: 51
- Pascal routine declarations: 908
- Exact C# symbol matches: 38
- Exact-match implementation percentage: 4.2%

Regenerate:

```sh
python3 tools/pascal_source_inventory.py
```

The exact-name status is intentionally conservative.
Status meanings:

- **Implemented**: the same normalized Pascal routine name appears in C#.
- **Not started**: no exact C# name match was found.

## Unit summary

| Pascal unit | Routines | Exact C# matches | Exact-match % |
|---|---:|---:|---:|
| `blit.pas` | 28 | 0 | 0.0% |
| `border.pas` | 9 | 1 | 11.1% |
| `camp.pas` | 33 | 5 | 15.2% |
| `cbtacts.pas` | 36 | 4 | 11.1% |
| `cbtmap.pas` | 23 | 0 | 0.0% |
| `chargen.pas` | 24 | 0 | 0.0% |
| `charhlp.pas` | 53 | 5 | 9.4% |
| `classcal.pas` | 10 | 2 | 20.0% |
| `combat.pas` | 14 | 1 | 7.1% |
| `combatai.pas` | 15 | 0 | 0.0% |
| `combatst.pas` | 24 | 0 | 0.0% |
| `copyprot.pas` | 3 | 1 | 33.3% |
| `daxio.pas` | 17 | 1 | 5.9% |
| `debug.pas` | 3 | 0 | 0.0% |
| `eclmenu.pas` | 32 | 0 | 0.0% |
| `eclvm.pas` | 60 | 2 | 3.3% |
| `effhndlr.pas` | 111 | 0 | 0.0% |
| `emptyc.pas` | 0 | 0 | 0.0% |
| `explore.pas` | 14 | 4 | 28.6% |
| `fixmain.pas` | 0 | 0 | 0.0% |
| `fxengine.pas` | 32 | 3 | 9.4% |
| `gameboot.pas` | 1 | 0 | 0.0% |
| `gameinit.pas` | 3 | 0 | 0.0% |
| `gameio.pas` | 9 | 0 | 0.0% |
| `gametime.pas` | 17 | 1 | 5.9% |
| `gdconsts.pas` | 0 | 0 | 0.0% |
| `gdvars.pas` | 0 | 0 | 0.0% |
| `heaperr.pas` | 1 | 0 | 0.0% |
| `intro.pas` | 4 | 0 | 0.0% |
| `joystick.pas` | 6 | 0 | 0.0% |
| `magic.pas` | 115 | 1 | 0.9% |
| `mapcurs.pas` | 3 | 0 | 0.0% |
| `maptiles.pas` | 6 | 0 | 0.0% |
| `mapview.pas` | 5 | 0 | 0.0% |
| `menucore.pas` | 20 | 0 | 0.0% |
| `modeinit.pas` | 0 | 0 | 0.0% |
| `money.pas` | 22 | 0 | 0.0% |
| `mouse.pas` | 8 | 0 | 0.0% |
| `pathing.pas` | 8 | 1 | 12.5% |
| `portrait.pas` | 11 | 0 | 0.0% |
| `postcbt.pas` | 13 | 2 | 15.4% |
| `saveload.pas` | 16 | 0 | 0.0% |
| `shop.pas` | 5 | 0 | 0.0% |
| `sndload.pas` | 8 | 0 | 0.0% |
| `sounddrv.pas` | 8 | 0 | 0.0% |
| `sym8x8.pas` | 3 | 0 | 0.0% |
| `temple.pas` | 12 | 0 | 0.0% |
| `textrend.pas` | 22 | 1 | 4.5% |
| `types.pas` | 0 | 0 | 0.0% |
| `view3d.pas` | 12 | 3 | 25.0% |
| `viewchar.pas` | 29 | 0 | 0.0% |

## Routine tracker

| Pascal unit | Routine | Status |
|---|---|---|
| `blit.pas` | `ComputeMask` | Not started |
| `blit.pas` | `SrcNibble` | Not started |
| `blit.pas` | `SetVideoMode` | Not started |
| `blit.pas` | `RestoreVideoMode` | Not started |
| `blit.pas` | `LoadPic` | Not started |
| `blit.pas` | `ExpandPicFrames` | Not started |
| `blit.pas` | `BlitTileCell` | Not started |
| `blit.pas` | `BlitTileClipped` | Not started |
| `blit.pas` | `MirrorBits` | Not started |
| `blit.pas` | `MirrorPairs` | Not started |
| `blit.pas` | `MirrorNibbles` | Not started |
| `blit.pas` | `MirrorPic` | Not started |
| `blit.pas` | `GrabPic` | Not started |
| `blit.pas` | `ShowPic` | Not started |
| `blit.pas` | `FlushView` | Not started |
| `blit.pas` | `RemapPic` | Not started |
| `blit.pas` | `AllocPic` | Not started |
| `blit.pas` | `FreePic` | Not started |
| `blit.pas` | `FillPicRect` | Not started |
| `blit.pas` | `BlitCellCga` | Not started |
| `blit.pas` | `BlitCellCgaMasked` | Not started |
| `blit.pas` | `BlitClippedCga` | Not started |
| `blit.pas` | `BlitCellEga` | Not started |
| `blit.pas` | `BlitCellEgaMasked` | Not started |
| `blit.pas` | `BlitClippedEga` | Not started |
| `blit.pas` | `BlitCellTandy` | Not started |
| `blit.pas` | `BlitCellTandyMasked` | Not started |
| `blit.pas` | `BlitClippedTandy` | Not started |
| `border.pas` | `DrawWindowFrame` | Not started |
| `border.pas` | `DrawCreditsFrame` | Not started |
| `border.pas` | `DrawViewFrame` | Not started |
| `border.pas` | `DrawRowDivider` | Not started |
| `border.pas` | `DrawMemorizeFrame` | Not started |
| `border.pas` | `DrawCombatFrame` | Not started |
| `border.pas` | `DrawCharSheetFrame` | Not started |
| `border.pas` | `DrawTitleInset` | Not started |
| `border.pas` | `ClearBox` | Implemented |
| `camp.pas` | `CampMainMenu` | Not started |
| `camp.pas` | `NoncombatCastMenu` | Not started |
| `camp.pas` | `PrimeCamp` | Not started |
| `camp.pas` | `CampSpellPrepTime` | Not started |
| `camp.pas` | `RuleBookCheck` | Not started |
| `camp.pas` | `DecodeAnswer` | Not started |
| `camp.pas` | `ResetMemorize` | Implemented |
| `camp.pas` | `ResetScribe` | Implemented |
| `camp.pas` | `ResetPartySpellActivities` | Not started |
| `camp.pas` | `SpellSlotsRemaining` | Not started |
| `camp.pas` | `CanDoSpellActivity` | Not started |
| `camp.pas` | `DisplaySpellSlots` | Not started |
| `camp.pas` | `RestForSpellPrep` | Not started |
| `camp.pas` | `SortMemorizedSpells` | Not started |
| `camp.pas` | `CampMemorizeMenu` | Not started |
| `camp.pas` | `CampScribeMenu` | Not started |
| `camp.pas` | `CampDisplayMenu` | Not started |
| `camp.pas` | `AddToList` | Not started |
| `camp.pas` | `CampMagicMenu` | Not started |
| `camp.pas` | `OrderMoveUp` | Not started |
| `camp.pas` | `OrderMoveDown` | Not started |
| `camp.pas` | `PartyOrderMenu` | Not started |
| `camp.pas` | `CampDropMenu` | Not started |
| `camp.pas` | `CampDifficultyMenu` | Not started |
| `camp.pas` | `CampSpeedMenu` | Not started |
| `camp.pas` | `CampAlterMenu` | Not started |
| `camp.pas` | `CampFixMenu` | Not started |
| `camp.pas` | `CanCast` | Implemented |
| `camp.pas` | `RollMemorizedCures` | Implemented |
| `camp.pas` | `RollCureSlots` | Implemented |
| `camp.pas` | `PartyHitPointsMissing` | Not started |
| `camp.pas` | `ComputeFixTime` | Not started |
| `camp.pas` | `HealParty` | Not started |
| `cbtacts.pas` | `BeginRound` | Implemented |
| `cbtacts.pas` | `CalcCreatureMovement` | Not started |
| `cbtacts.pas` | `CombatMoveCreature` | Not started |
| `cbtacts.pas` | `AttacksOfOpportunity` | Not started |
| `cbtacts.pas` | `AttemptFlee` | Not started |
| `cbtacts.pas` | `RecalcAttacksLeft` | Not started |
| `cbtacts.pas` | `SweepAttack` | Not started |
| `cbtacts.pas` | `CanTarget` | Implemented |
| `cbtacts.pas` | `CombatTurnUndead` | Not started |
| `cbtacts.pas` | `FindTurnUndeadTarget` | Not started |
| `cbtacts.pas` | `NoteAttackDirection` | Not started |
| `cbtacts.pas` | `MakeAttack` | Not started |
| `cbtacts.pas` | `FindCureTarget` | Not started |
| `cbtacts.pas` | `SelectCombatTargets` | Not started |
| `cbtacts.pas` | `CastSpellCombat` | Not started |
| `cbtacts.pas` | `CheckAttackAlly` | Not started |
| `cbtacts.pas` | `CombatAimMenu` | Not started |
| `cbtacts.pas` | `UpdateHostileHpPercent` | Not started |
| `cbtacts.pas` | `HighestEnemyMovement` | Not started |
| `cbtacts.pas` | `AcquireTarget` | Not started |
| `cbtacts.pas` | `VictoryCheat` | Not started |
| `cbtacts.pas` | `PrimeCbtActs` | Not started |
| `cbtacts.pas` | `AttacksFromRate` | Implemented |
| `cbtacts.pas` | `IsBackstab` | Implemented |
| `cbtacts.pas` | `ApplyRangePenalty` | Not started |
| `cbtacts.pas` | `AnimateMissile` | Not started |
| `cbtacts.pas` | `CalcWeaponDamage` | Not started |
| `cbtacts.pas` | `ProcessAttackResult` | Not started |
| `cbtacts.pas` | `GuardersAttack` | Not started |
| `cbtacts.pas` | `RollAttacks` | Not started |
| `cbtacts.pas` | `SelectSpellTarget` | Not started |
| `cbtacts.pas` | `AimTargetMenu` | Not started |
| `cbtacts.pas` | `ConfirmAttackTarget` | Not started |
| `cbtacts.pas` | `ManualAimCursor` | Not started |
| `cbtacts.pas` | `BuildAimTargets` | Not started |
| `cbtacts.pas` | `AdvanceAimTarget` | Not started |
| `cbtmap.pas` | `GetIconTileDelta` | Not started |
| `cbtmap.pas` | `SetCombatPalette` | Not started |
| `cbtmap.pas` | `SetNoncombatPalette` | Not started |
| `cbtmap.pas` | `RedrawArenaCell` | Not started |
| `cbtmap.pas` | `BuildArenaArrays` | Not started |
| `cbtmap.pas` | `GetArenaContents` | Not started |
| `cbtmap.pas` | `UpdateCombatMapTile` | Not started |
| `cbtmap.pas` | `ViewCoordsValid` | Not started |
| `cbtmap.pas` | `CombatIconVisible` | Not started |
| `cbtmap.pas` | `ScrollView` | Not started |
| `cbtmap.pas` | `SetCreatureFacing` | Not started |
| `cbtmap.pas` | `CombatCellX` | Not started |
| `cbtmap.pas` | `CombatCellY` | Not started |
| `cbtmap.pas` | `GetIconSize` | Not started |
| `cbtmap.pas` | `CombatSlot` | Not started |
| `cbtmap.pas` | `ProbeDirection` | Not started |
| `cbtmap.pas` | `CreatureDowned` | Not started |
| `cbtmap.pas` | `IsValidCreatureLoc` | Not started |
| `cbtmap.pas` | `DisplayMapViewCentered` | Not started |
| `cbtmap.pas` | `PrimeCbtMap` | Not started |
| `cbtmap.pas` | `CalcGridDeltas` | Not started |
| `cbtmap.pas` | `DrawCursorCell` | Not started |
| `cbtmap.pas` | `BuildViewBuffer` | Not started |
| `chargen.pas` | `MainMenu` | Not started |
| `chargen.pas` | `RemoveCreature` | Not started |
| `chargen.pas` | `CustomizeIcon` | Not started |
| `chargen.pas` | `PrimeCharGen` | Not started |
| `chargen.pas` | `FreeCreature` | Not started |
| `chargen.pas` | `CreateCharacterMenu` | Not started |
| `chargen.pas` | `ConHpBonus` | Not started |
| `chargen.pas` | `DropCharacterMenu` | Not started |
| `chargen.pas` | `ModifyCharacterMenu` | Not started |
| `chargen.pas` | `AddCharacterMenu` | Not started |
| `chargen.pas` | `RollFirstLevelHp` | Not started |
| `chargen.pas` | `TrainingMenu` | Not started |
| `chargen.pas` | `InitStartingMoney` | Not started |
| `chargen.pas` | `AdvanceKnightOrder` | Not started |
| `chargen.pas` | `KnightPromotionMenu` | Not started |
| `chargen.pas` | `InitMouseJoystick` | Not started |
| `chargen.pas` | `CalibrateJoystickInWindow` | Not started |
| `chargen.pas` | `HpMinimum` | Not started |
| `chargen.pas` | `HpMaximum` | Not started |
| `chargen.pas` | `SetDefaultIcon` | Not started |
| `chargen.pas` | `DisplayModifyField` | Not started |
| `chargen.pas` | `ShowIconFrames` | Not started |
| `chargen.pas` | `CopyIconPics` | Not started |
| `chargen.pas` | `ClassConHpBonus` | Not started |
| `charhlp.pas` | `PrintItemString` | Not started |
| `charhlp.pas` | `DisplayParty` | Not started |
| `charhlp.pas` | `PrintHitPoints` | Not started |
| `charhlp.pas` | `PrintArmorClass` | Not started |
| `charhlp.pas` | `CombatPrintCreatureInfo` | Not started |
| `charhlp.pas` | `IsHelpless` | Implemented |
| `charhlp.pas` | `RecalcStats` | Not started |
| `charhlp.pas` | `Int32Str` | Not started |
| `charhlp.pas` | `Uint16Str` | Not started |
| `charhlp.pas` | `Uint8Str` | Not started |
| `charhlp.pas` | `DexMissileAdjust` | Not started |
| `charhlp.pas` | `StrToHitAdjust` | Not started |
| `charhlp.pas` | `StrDamageAdjust` | Not started |
| `charhlp.pas` | `WeightAllowance` | Not started |
| `charhlp.pas` | `RemoveSpell` | Not started |
| `charhlp.pas` | `RemoveItem` | Implemented |
| `charhlp.pas` | `AddItemCopy` | Not started |
| `charhlp.pas` | `PrintBottomLine` | Not started |
| `charhlp.pas` | `PrintCreatureMessage` | Not started |
| `charhlp.pas` | `ClearMessageWindow` | Not started |
| `charhlp.pas` | `DisplayCreatureName` | Not started |
| `charhlp.pas` | `CopyIconFacing` | Not started |
| `charhlp.pas` | `BuildIconFacings` | Not started |
| `charhlp.pas` | `CombatAnimateMovingIcon` | Not started |
| `charhlp.pas` | `PrintNameStringAnim` | Not started |
| `charhlp.pas` | `HasEffect` | Implemented |
| `charhlp.pas` | `InflictDamage` | Not started |
| `charhlp.pas` | `AnnounceHealStatus` | Not started |
| `charhlp.pas` | `EnemyTeam` | Not started |
| `charhlp.pas` | `CountTeams` | Not started |
| `charhlp.pas` | `CountTargets` | Not started |
| `charhlp.pas` | `CalcDistance` | Not started |
| `charhlp.pas` | `EndActions` | Implemented |
| `charhlp.pas` | `Guard` | Implemented |
| `charhlp.pas` | `GetCasterLevel` | Not started |
| `charhlp.pas` | `SelectChar` | Not started |
| `charhlp.pas` | `DisplayNoncombatInterface` | Not started |
| `charhlp.pas` | `PrintPositionAndTime` | Not started |
| `charhlp.pas` | `DisplayCombatInterface` | Not started |
| `charhlp.pas` | `HasRangedWeapon` | Not started |
| `charhlp.pas` | `HasThrowableWeapon` | Not started |
| `charhlp.pas` | `FindDamagingRangedWeapon` | Not started |
| `charhlp.pas` | `HasReadiedHoopak` | Not started |
| `charhlp.pas` | `PrimeCharHlp` | Not started |
| `charhlp.pas` | `BandageDying` | Not started |
| `charhlp.pas` | `ClassSuborderIndex` | Not started |
| `charhlp.pas` | `DirTowardTarget` | Not started |
| `charhlp.pas` | `TranslatedStrength` | Not started |
| `charhlp.pas` | `DexterityArmorAdjustment` | Not started |
| `charhlp.pas` | `WeaponAdjust` | Not started |
| `charhlp.pas` | `ArmorMoveAdjust` | Not started |
| `charhlp.pas` | `AddItemArmorAdjust` | Not started |
| `charhlp.pas` | `EncumbranceAdjust` | Not started |
| `classcal.pas` | `RecalcClassStats` | Not started |
| `classcal.pas` | `RecalcClericSlots` | Not started |
| `classcal.pas` | `RecalcSaves` | Not started |
| `classcal.pas` | `RecalcThiefSkills` | Not started |
| `classcal.pas` | `FirstEarlierClass` | Not started |
| `classcal.pas` | `FirstCurrentClass` | Not started |
| `classcal.pas` | `CurrentDualClassLevel` | Implemented |
| `classcal.pas` | `EarlierClassActive` | Implemented |
| `classcal.pas` | `PrimeClassCal` | Not started |
| `classcal.pas` | `RecalcSpellSlots` | Not started |
| `combat.pas` | `CombatMain` | Not started |
| `combat.pas` | `PrimeCombat` | Not started |
| `combat.pas` | `OrderCreatures` | Not started |
| `combat.pas` | `CreatureAction` | Not started |
| `combat.pas` | `ManualControl` | Not started |
| `combat.pas` | `CombatMenu` | Not started |
| `combat.pas` | `EndOfRound` | Not started |
| `combat.pas` | `MoveMenu` | Not started |
| `combat.pas` | `MeleeAttack` | Implemented |
| `combat.pas` | `DoneMenu` | Not started |
| `combat.pas` | `SpeedMenu` | Not started |
| `combat.pas` | `TurnOnAuto` | Not started |
| `combat.pas` | `CombatDoneCleanup` | Not started |
| `combat.pas` | `UndoMove` | Not started |
| `combatai.pas` | `CombatAiControl` | Not started |
| `combatai.pas` | `PrimeCombatAi` | Not started |
| `combatai.pas` | `TurnUndeadAi` | Not started |
| `combatai.pas` | `DecideCastSpell` | Not started |
| `combatai.pas` | `SelectItemToUse` | Not started |
| `combatai.pas` | `SelectSpellToCast` | Not started |
| `combatai.pas` | `AiCanStep` | Not started |
| `combatai.pas` | `AiMoveStep` | Not started |
| `combatai.pas` | `AiMoveAttack` | Not started |
| `combatai.pas` | `FinishRound` | Not started |
| `combatai.pas` | `CheckKeystroke` | Not started |
| `combatai.pas` | `CheckMorale` | Not started |
| `combatai.pas` | `CalcWeaponPriority` | Not started |
| `combatai.pas` | `EquipWeaponAndArmor` | Not started |
| `combatai.pas` | `AreaHitsNonEnemy` | Not started |
| `combatst.pas` | `CombatStart` | Not started |
| `combatst.pas` | `PrimeCombatSt` | Not started |
| `combatst.pas` | `PlotCell` | Not started |
| `combatst.pas` | `DecorateCell` | Not started |
| `combatst.pas` | `WallBetween` | Not started |
| `combatst.pas` | `GetWallKind` | Not started |
| `combatst.pas` | `BuildDungeonArena` | Not started |
| `combatst.pas` | `DrawFloorWestWall` | Not started |
| `combatst.pas` | `DrawNorthWall` | Not started |
| `combatst.pas` | `FillCornerNorthWest` | Not started |
| `combatst.pas` | `FillCornerNorthEast` | Not started |
| `combatst.pas` | `TerrainClassOf` | Not started |
| `combatst.pas` | `PlaceRiver` | Not started |
| `combatst.pas` | `PlotFord` | Not started |
| `combatst.pas` | `PlaceTrees` | Not started |
| `combatst.pas` | `ScatterFeatures` | Not started |
| `combatst.pas` | `ScatterOneCell` | Not started |
| `combatst.pas` | `BuildWildernessArena` | Not started |
| `combatst.pas` | `LoadCombatTileSet` | Not started |
| `combatst.pas` | `InitCreatureCombatData` | Not started |
| `combatst.pas` | `QuadFullyOff` | Not started |
| `combatst.pas` | `TryPlaceAt` | Not started |
| `combatst.pas` | `FindPlacement` | Not started |
| `combatst.pas` | `PlaceAllCreatures` | Not started |
| `copyprot.pas` | `CopyProtection` | Not started |
| `copyprot.pas` | `PrimeCopyProt` | Not started |
| `copyprot.pas` | `Decode` | Implemented |
| `daxio.pas` | `WriteChar` | Not started |
| `daxio.pas` | `WriteString` | Implemented |
| `daxio.pas` | `WriteBlock` | Not started |
| `daxio.pas` | `PromptBox` | Not started |
| `daxio.pas` | `DeleteIfPresent` | Not started |
| `daxio.pas` | `OverlayPrompt` | Not started |
| `daxio.pas` | `GetVolumeLabel` | Not started |
| `daxio.pas` | `OpenWithRetry` | Not started |
| `daxio.pas` | `FileExists` | Not started |
| `daxio.pas` | `SanitizeString` | Not started |
| `daxio.pas` | `SanitizeFileName` | Not started |
| `daxio.pas` | `DecompressDax` | Not started |
| `daxio.pas` | `OpenDax` | Not started |
| `daxio.pas` | `CloseDax` | Not started |
| `daxio.pas` | `LoadDax` | Not started |
| `daxio.pas` | `PushState` | Not started |
| `daxio.pas` | `PopState` | Not started |
| `debug.pas` | `PrintDebug` | Not started |
| `debug.pas` | `PrimeDebug` | Not started |
| `debug.pas` | `OpcodeName` | Not started |
| `eclmenu.pas` | `GetEclVar` | Not started |
| `eclmenu.pas` | `LoadEclVars` | Not started |
| `eclmenu.pas` | `EclInit` | Not started |
| `eclmenu.pas` | `LoadEclScript` | Not started |
| `eclmenu.pas` | `InitCreature` | Not started |
| `eclmenu.pas` | `MaxMonsterDist` | Not started |
| `eclmenu.pas` | `DisplayPortrait` | Not started |
| `eclmenu.pas` | `DisplayMonster` | Not started |
| `eclmenu.pas` | `CombineBytesToWord` | Not started |
| `eclmenu.pas` | `WriteGbvm` | Not started |
| `eclmenu.pas` | `ReadGbvm` | Not started |
| `eclmenu.pas` | `WriteGbvmString` | Not started |
| `eclmenu.pas` | `MenuHorizontalCharacterSelect` | Not started |
| `eclmenu.pas` | `EclVerticalMenu` | Not started |
| `eclmenu.pas` | `EclCompareStr` | Not started |
| `eclmenu.pas` | `EclCompareInt` | Not started |
| `eclmenu.pas` | `EclGosub` | Not started |
| `eclmenu.pas` | `EclMoveForward` | Not started |
| `eclmenu.pas` | `RobMoney` | Not started |
| `eclmenu.pas` | `RobItems` | Not started |
| `eclmenu.pas` | `SkipEclCmd` | Not started |
| `eclmenu.pas` | `MoveExtremes` | Not started |
| `eclmenu.pas` | `EclInflictDamage` | Not started |
| `eclmenu.pas` | `PrimeEclMenu` | Not started |
| `eclmenu.pas` | `ConvGbString` | Not started |
| `eclmenu.pas` | `DerefGbString` | Not started |
| `eclmenu.pas` | `DecodeGameCharacter` | Not started |
| `eclmenu.pas` | `GbvmZone` | Not started |
| `eclmenu.pas` | `FindCurCharIdx` | Not started |
| `eclmenu.pas` | `SpecialReadZ1` | Not started |
| `eclmenu.pas` | `SpecialWriteZ1` | Not started |
| `eclmenu.pas` | `MenuToOptions` | Not started |
| `eclvm.pas` | `GameLoop` | Implemented |
| `eclvm.pas` | `PrimeEclVm` | Not started |
| `eclvm.pas` | `EnterCamp` | Implemented |
| `eclvm.pas` | `CallEclScript` | Not started |
| `eclvm.pas` | `NewEclDone` | Not started |
| `eclvm.pas` | `DispatchEclCommand` | Not started |
| `eclvm.pas` | `EclExit` | Not started |
| `eclvm.pas` | `EclGoto` | Not started |
| `eclvm.pas` | `EclGosubCmd` | Not started |
| `eclvm.pas` | `EclCompare` | Not started |
| `eclvm.pas` | `EclArithmetic` | Not started |
| `eclvm.pas` | `EclRandom` | Not started |
| `eclvm.pas` | `EclSave` | Not started |
| `eclvm.pas` | `EclLoadCharacter` | Not started |
| `eclvm.pas` | `EclSetupMonster` | Not started |
| `eclvm.pas` | `EclLoadMonster` | Not started |
| `eclvm.pas` | `EclApproach` | Not started |
| `eclvm.pas` | `EclPicture` | Not started |
| `eclvm.pas` | `EclInputNumber` | Not started |
| `eclvm.pas` | `EclInputString` | Not started |
| `eclvm.pas` | `EclPrint` | Not started |
| `eclvm.pas` | `EclReturn` | Not started |
| `eclvm.pas` | `EclCompareAnd` | Not started |
| `eclvm.pas` | `EclIf` | Not started |
| `eclvm.pas` | `EclNewEcl` | Not started |
| `eclvm.pas` | `EclLoadFiles` | Not started |
| `eclvm.pas` | `EclAndOr` | Not started |
| `eclvm.pas` | `EclGetTable` | Not started |
| `eclvm.pas` | `EclSaveTable` | Not started |
| `eclvm.pas` | `EclVMenu` | Not started |
| `eclvm.pas` | `EclHMenu` | Not started |
| `eclvm.pas` | `EclClearMonsters` | Not started |
| `eclvm.pas` | `EclPartyStrength` | Not started |
| `eclvm.pas` | `EclCheckParty` | Not started |
| `eclvm.pas` | `Write4Gbvm` | Not started |
| `eclvm.pas` | `EclPartySurprise` | Not started |
| `eclvm.pas` | `EclSurprise` | Not started |
| `eclvm.pas` | `EclCombat` | Not started |
| `eclvm.pas` | `EclOnGoto` | Not started |
| `eclvm.pas` | `EclTreasure` | Not started |
| `eclvm.pas` | `EclRob` | Not started |
| `eclvm.pas` | `EclEncounter` | Not started |
| `eclvm.pas` | `EclParlay` | Not started |
| `eclvm.pas` | `EclFindItem` | Not started |
| `eclvm.pas` | `EclDelay` | Not started |
| `eclvm.pas` | `EclDamage` | Not started |
| `eclvm.pas` | `EclSpriteOff` | Not started |
| `eclvm.pas` | `EclClock` | Not started |
| `eclvm.pas` | `EclPrintReturn` | Not started |
| `eclvm.pas` | `EclClearBox` | Not started |
| `eclvm.pas` | `EclWho` | Not started |
| `eclvm.pas` | `EclAddNpc` | Not started |
| `eclvm.pas` | `EclSpell` | Not started |
| `eclvm.pas` | `EclCall` | Not started |
| `eclvm.pas` | `EclProgram` | Not started |
| `eclvm.pas` | `EclProtection` | Not started |
| `eclvm.pas` | `EclDump` | Not started |
| `eclvm.pas` | `EclFindSpecial` | Not started |
| `eclvm.pas` | `EclDestroyItems` | Not started |
| `eclvm.pas` | `EclAwardExperience` | Not started |
| `effhndlr.pas` | `InitEffectHandlers` | Not started |
| `effhndlr.pas` | `PrimeEffHndlr` | Not started |
| `effhndlr.pas` | `EffHelpless` | Not started |
| `effhndlr.pas` | `EffBless` | Not started |
| `effhndlr.pas` | `EffCurse` | Not started |
| `effhndlr.pas` | `EffSticksToSnakes` | Not started |
| `effhndlr.pas` | `EffSetAttackDamage` | Not started |
| `effhndlr.pas` | `EffProtEvil` | Not started |
| `effhndlr.pas` | `EffProtGood` | Not started |
| `effhndlr.pas` | `EffResistCold` | Not started |
| `effhndlr.pas` | `EffCharm` | Not started |
| `effhndlr.pas` | `EffStrengthBonus` | Not started |
| `effhndlr.pas` | `EffReviveAsMad` | Not started |
| `effhndlr.pas` | `EffFriends` | Not started |
| `effhndlr.pas` | `EffSlowPoisonHit` | Not started |
| `effhndlr.pas` | `EffReadMagic` | Not started |
| `effhndlr.pas` | `EffShield` | Not started |
| `effhndlr.pas` | `EffHalfElfResistance` | Not started |
| `effhndlr.pas` | `EffResistFire` | Not started |
| `effhndlr.pas` | `EffSilence` | Not started |
| `effhndlr.pas` | `EffSlowPoisonEnd` | Not started |
| `effhndlr.pas` | `EffSpiritualHammer` | Not started |
| `effhndlr.pas` | `EffInvisible` | Not started |
| `effhndlr.pas` | `EffDwarfHitBonus` | Not started |
| `effhndlr.pas` | `EffMirrorImage` | Not started |
| `effhndlr.pas` | `EffEnfeeble` | Not started |
| `effhndlr.pas` | `EffCoughing` | Not started |
| `effhndlr.pas` | `EffTransformOnDeath` | Not started |
| `effhndlr.pas` | `EffBlind` | Not started |
| `effhndlr.pas` | `EffDiseased` | Not started |
| `effhndlr.pas` | `EffConfusion` | Not started |
| `effhndlr.pas` | `EffBestowCurse` | Not started |
| `effhndlr.pas` | `EffBlinking` | Not started |
| `effhndlr.pas` | `EffHasted` | Not started |
| `effhndlr.pas` | `EffClearStinkingCloud` | Not started |
| `effhndlr.pas` | `EffProtNormalMissiles` | Not started |
| `effhndlr.pas` | `EffSlow` | Not started |
| `effhndlr.pas` | `EffDiseaseStrength` | Not started |
| `effhndlr.pas` | `EffDiseaseHitPoints` | Not started |
| `effhndlr.pas` | `EffDwarfGiantDefense` | Not started |
| `effhndlr.pas` | `EffImmolate` | Not started |
| `effhndlr.pas` | `EffPrayer` | Not started |
| `effhndlr.pas` | `EffFireVulnerable` | Not started |
| `effhndlr.pas` | `EffColdVulnerable` | Not started |
| `effhndlr.pas` | `EffPoisoned` | Not started |
| `effhndlr.pas` | `EffRenewInvisibility` | Not started |
| `effhndlr.pas` | `EffCombatBonus` | Not started |
| `effhndlr.pas` | `EffEndTransformation` | Not started |
| `effhndlr.pas` | `EffCancelDamage` | Not started |
| `effhndlr.pas` | `EffExplodeOnRemoval` | Not started |
| `effhndlr.pas` | `EffRingFireRes` | Not started |
| `effhndlr.pas` | `EffConRegeneration` | Not started |
| `effhndlr.pas` | `EffMinorGlobe` | Not started |
| `effhndlr.pas` | `EffPoisonAttack` | Not started |
| `effhndlr.pas` | `EffWeakPoisonAttack` | Not started |
| `effhndlr.pas` | `EffZapNearbyEnemy` | Not started |
| `effhndlr.pas` | `EffDisarmAttacker` | Not started |
| `effhndlr.pas` | `EffQueueExplosion` | Not started |
| `effhndlr.pas` | `EffParalyzingHit` | Not started |
| `effhndlr.pas` | `EffCreateAcidPool` | Not started |
| `effhndlr.pas` | `EffReflectSpell` | Not started |
| `effhndlr.pas` | `EffDragonFear` | Not started |
| `effhndlr.pas` | `EffImmuneBreath` | Not started |
| `effhndlr.pas` | `EffRandomDispelMagic` | Not started |
| `effhndlr.pas` | `EffDragonSlayer` | Not started |
| `effhndlr.pas` | `EffGateInDeadAllies` | Not started |
| `effhndlr.pas` | `EffBerserk` | Not started |
| `effhndlr.pas` | `EffEvilStench` | Not started |
| `effhndlr.pas` | `EffRemoveAcidPool` | Not started |
| `effhndlr.pas` | `EffParalyzingStrike` | Not started |
| `effhndlr.pas` | `EffFrightenAllEnemies` | Not started |
| `effhndlr.pas` | `EffStrongPoisonAttack` | Not started |
| `effhndlr.pas` | `EffSlightPoisonAttack` | Not started |
| `effhndlr.pas` | `EffGhoulPara` | Not started |
| `effhndlr.pas` | `EffDisplaced` | Not started |
| `effhndlr.pas` | `EffTaunted` | Not started |
| `effhndlr.pas` | `EffHalfPierceBash` | Not started |
| `effhndlr.pas` | `EffConSpellSave` | Not started |
| `effhndlr.pas` | `EffElfResistance` | Not started |
| `effhndlr.pas` | `EffImmuneSleepCharm` | Not started |
| `effhndlr.pas` | `EffImmuneParalysis` | Not started |
| `effhndlr.pas` | `EffImmuneCold` | Not started |
| `effhndlr.pas` | `EffImmuneParalysisPoison` | Not started |
| `effhndlr.pas` | `EffHalfSlashPierce` | Not started |
| `effhndlr.pas` | `EffHolyWater` | Not started |
| `effhndlr.pas` | `EffNoneB` | Not started |
| `effhndlr.pas` | `EffNeedMagicWeapon` | Not started |
| `effhndlr.pas` | `EffRangerDamageBonus` | Not started |
| `effhndlr.pas` | `EffEndActions` | Not started |
| `effhndlr.pas` | `EffConfusedBerserk` | Not started |
| `effhndlr.pas` | `EffLastingInvisibility` | Not started |
| `effhndlr.pas` | `EffNoneC` | Not started |
| `effhndlr.pas` | `EffRecalcLevelBucket` | Not started |
| `effhndlr.pas` | `EffFear` | Not started |
| `effhndlr.pas` | `EffZapAttacker` | Not started |
| `effhndlr.pas` | `EffGiantStrength` | Not started |
| `effhndlr.pas` | `EffDragonlance` | Not started |
| `effhndlr.pas` | `EffTypeDamageBonus` | Not started |
| `effhndlr.pas` | `EffPoisonResistance` | Not started |
| `effhndlr.pas` | `EffDisruption` | Not started |
| `effhndlr.pas` | `EffAttackPenaltyTwo` | Not started |
| `effhndlr.pas` | `EffAttackPenaltyOne` | Not started |
| `effhndlr.pas` | `EffNone` | Not started |
| `effhndlr.pas` | `EffGrantItemEffect` | Not started |
| `effhndlr.pas` | `ParalyzeTarget` | Not started |
| `effhndlr.pas` | `NullifyAttack` | Not started |
| `effhndlr.pas` | `AddEffectIfNoLock` | Not started |
| `effhndlr.pas` | `AddRollBonus` | Not started |
| `effhndlr.pas` | `AvoidMissile` | Not started |
| `effhndlr.pas` | `FindDamagingWeapon` | Not started |
| `effhndlr.pas` | `PoisonTarget` | Not started |
| `explore.pas` | `ResolveMovement` | Not started |
| `explore.pas` | `MapMainMenu` | Not started |
| `explore.pas` | `PrimeExplore` | Not started |
| `explore.pas` | `ChangeBarrierImpassable` | Not started |
| `explore.pas` | `ChangeBarrierPassable` | Not started |
| `explore.pas` | `PartyHasClass` | Not started |
| `explore.pas` | `BashDoor` | Implemented |
| `explore.pas` | `PickLock` | Implemented |
| `explore.pas` | `FindMemorizedSpell` | Implemented |
| `explore.pas` | `FindCharWithSpell` | Not started |
| `explore.pas` | `PartyCastsKnock` | Not started |
| `explore.pas` | `MoveForward` | Implemented |
| `explore.pas` | `MovePartyForward3D` | Not started |
| `explore.pas` | `MovePartyWilderness` | Not started |
| `fxengine.pas` | `KillCreature` | Not started |
| `fxengine.pas` | `CallEffectHandler` | Not started |
| `fxengine.pas` | `RemoveEffect` | Implemented |
| `fxengine.pas` | `TriggerEffectsWithCondition` | Not started |
| `fxengine.pas` | `ConsiderTerrainEffects` | Not started |
| `fxengine.pas` | `AttackRollNoAttacker` | Not started |
| `fxengine.pas` | `AttackRoll` | Implemented |
| `fxengine.pas` | `RollSavingThrow` | Not started |
| `fxengine.pas` | `RollDice` | Not started |
| `fxengine.pas` | `RollDamageDice` | Not started |
| `fxengine.pas` | `AddEffect` | Implemented |
| `fxengine.pas` | `PutOutOfPlayWithStatus` | Not started |
| `fxengine.pas` | `RemoveInvisibility` | Not started |
| `fxengine.pas` | `RemoveEffectsHp0` | Not started |
| `fxengine.pas` | `RemoveAiEffects` | Not started |
| `fxengine.pas` | `RemoveEffectWithMessage` | Not started |
| `fxengine.pas` | `AdjustForNewStrength` | Not started |
| `fxengine.pas` | `InflictNonWeaponDamage` | Not started |
| `fxengine.pas` | `AddEffectWithMessage` | Not started |
| `fxengine.pas` | `RestoreHitPoints` | Not started |
| `fxengine.pas` | `ReviveDeadCreature` | Not started |
| `fxengine.pas` | `RecalcAbility` | Not started |
| `fxengine.pas` | `YellTaunt` | Not started |
| `fxengine.pas` | `PrimeFxEngine` | Not started |
| `fxengine.pas` | `ProcessExplodingCreatures` | Not started |
| `fxengine.pas` | `TriggerEffect` | Not started |
| `fxengine.pas` | `CheckSpellResistance` | Not started |
| `fxengine.pas` | `FindCreatureAtCell` | Not started |
| `fxengine.pas` | `StrengthModifier` | Not started |
| `fxengine.pas` | `StrengthEffectToStrength` | Not started |
| `fxengine.pas` | `StrClamp` | Not started |
| `fxengine.pas` | `StatBonus` | Not started |
| `gameboot.pas` | `ReadDigit` | Not started |
| `gameinit.pas` | `InitializeGame` | Not started |
| `gameinit.pas` | `ResetGameState` | Not started |
| `gameinit.pas` | `PrimeGameInit` | Not started |
| `gameio.pas` | `ExitGame` | Not started |
| `gameio.pas` | `ReadGameKey` | Not started |
| `gameio.pas` | `InputPending` | Not started |
| `gameio.pas` | `FlushKeys` | Not started |
| `gameio.pas` | `DiscardPendingKeys` | Not started |
| `gameio.pas` | `OverlayReadWithBeep` | Not started |
| `gameio.pas` | `DumpSpells` | Not started |
| `gameio.pas` | `TranslateJoystick` | Not started |
| `gameio.pas` | `TranslateMouse` | Not started |
| `gametime.pas` | `AdvanceTime` | Implemented |
| `gametime.pas` | `CampRest` | Not started |
| `gametime.pas` | `PrimeGameTime` | Not started |
| `gametime.pas` | `ClockDisplay` | Not started |
| `gametime.pas` | `AdvanceTopJunction` | Not started |
| `gametime.pas` | `TimeOutEffects` | Not started |
| `gametime.pas` | `ValidateClock` | Not started |
| `gametime.pas` | `ValidateRestTime` | Not started |
| `gametime.pas` | `DecrementRestTime` | Not started |
| `gametime.pas` | `TwoDigitStr` | Not started |
| `gametime.pas` | `DisplayRestTime` | Not started |
| `gametime.pas` | `CampRestMenu` | Not started |
| `gametime.pas` | `CheckRestingHeal` | Not started |
| `gametime.pas` | `CheckMemorizeDone` | Not started |
| `gametime.pas` | `CheckScribeDone` | Not started |
| `gametime.pas` | `AdvanceSpellPrep` | Not started |
| `gametime.pas` | `AdvanceSpellPrepBase` | Not started |
| `heaperr.pas` | `HeapErrorHandler` | Not started |
| `intro.pas` | `Introduction` | Not started |
| `intro.pas` | `DelayOrKey` | Not started |
| `intro.pas` | `FinishIntroduction` | Not started |
| `intro.pas` | `Credits` | Not started |
| `joystick.pas` | `ProbeJoystick` | Not started |
| `joystick.pas` | `JoyZone` | Not started |
| `joystick.pas` | `JoyButton` | Not started |
| `joystick.pas` | `GetJoystick` | Not started |
| `joystick.pas` | `CalibrateJoystick` | Not started |
| `joystick.pas` | `ReadJoystick` | Not started |
| `magic.pas` | `SpellSelection` | Not started |
| `magic.pas` | `GenerateSpellList` | Not started |
| `magic.pas` | `CalcSpellRange` | Not started |
| `magic.pas` | `NoncombatCastTargetMenu` | Not started |
| `magic.pas` | `CastSpell` | Implemented |
| `magic.pas` | `ItemReadable` | Not started |
| `magic.pas` | `RemoveSpellFromScroll` | Not started |
| `magic.pas` | `PrintCastSpellMsg` | Not started |
| `magic.pas` | `SpellRemoveCurse` | Not started |
| `magic.pas` | `InitSpellFns` | Not started |
| `magic.pas` | `PrimeMagic` | Not started |
| `magic.pas` | `SpellBless` | Not started |
| `magic.pas` | `SpellCurse` | Not started |
| `magic.pas` | `SpellCureLightWounds` | Not started |
| `magic.pas` | `SpellCauseLightWounds` | Not started |
| `magic.pas` | `SpellDetection` | Not started |
| `magic.pas` | `SpellProtection` | Not started |
| `magic.pas` | `SpellResistCold` | Not started |
| `magic.pas` | `SpellBurningHands` | Not started |
| `magic.pas` | `SpellCharmPerson` | Not started |
| `magic.pas` | `SpellEnlarge` | Not started |
| `magic.pas` | `SpellReduce` | Not started |
| `magic.pas` | `SpellFriends` | Not started |
| `magic.pas` | `SpellMagicMissile` | Not started |
| `magic.pas` | `SpellShield` | Not started |
| `magic.pas` | `SpellShockingGrasp` | Not started |
| `magic.pas` | `SpellSleep` | Not started |
| `magic.pas` | `SpellHold` | Not started |
| `magic.pas` | `SpellResistFire` | Not started |
| `magic.pas` | `SpellSilence` | Not started |
| `magic.pas` | `SpellSlowPoison` | Not started |
| `magic.pas` | `SpellSnakeCharm` | Not started |
| `magic.pas` | `SpellSpiritualHammer` | Not started |
| `magic.pas` | `SpellInvisibility` | Not started |
| `magic.pas` | `SpellKnock` | Not started |
| `magic.pas` | `SpellMirrorImage` | Not started |
| `magic.pas` | `SpellRayOfEnfeeblement` | Not started |
| `magic.pas` | `SpellStinkingCloud` | Not started |
| `magic.pas` | `SpellStrength` | Not started |
| `magic.pas` | `SpellAnimateDead` | Not started |
| `magic.pas` | `SpellCureBlindness` | Not started |
| `magic.pas` | `SpellCauseBlindness` | Not started |
| `magic.pas` | `SpellCureDisease` | Not started |
| `magic.pas` | `SpellCauseDisease` | Not started |
| `magic.pas` | `SpellDispelMagic` | Not started |
| `magic.pas` | `SpellPrayer` | Not started |
| `magic.pas` | `SpellBestowCurse` | Not started |
| `magic.pas` | `SpellBlink` | Not started |
| `magic.pas` | `SpellFireball` | Not started |
| `magic.pas` | `SpellHaste` | Not started |
| `magic.pas` | `SpellLightningBolt` | Not started |
| `magic.pas` | `SpellSlow` | Not started |
| `magic.pas` | `SpellRestoration` | Not started |
| `magic.pas` | `SpellPotionOfSpeed` | Not started |
| `magic.pas` | `SpellCureSeriousWounds` | Not started |
| `magic.pas` | `SpellGiantStrength` | Not started |
| `magic.pas` | `SpellJavelinOfLightning` | Not started |
| `magic.pas` | `SpellWandOfParalyzation` | Not started |
| `magic.pas` | `SpellPotionOfHealing` | Not started |
| `magic.pas` | `SpellDustOfDisappearance` | Not started |
| `magic.pas` | `SpellWandOfMagicMissiles` | Not started |
| `magic.pas` | `SpellCauseSeriousWounds` | Not started |
| `magic.pas` | `SpellNeutralizePoison` | Not started |
| `magic.pas` | `SpellPoison` | Not started |
| `magic.pas` | `SpellSticksToSnakes` | Not started |
| `magic.pas` | `SpellCureCriticalWounds` | Not started |
| `magic.pas` | `SpellCauseCriticalWounds` | Not started |
| `magic.pas` | `SpellDispelEvil` | Not started |
| `magic.pas` | `SpellFlameStrike` | Not started |
| `magic.pas` | `SpellRaiseDead` | Not started |
| `magic.pas` | `SpellSlayLiving` | Not started |
| `magic.pas` | `SpellEntangle` | Not started |
| `magic.pas` | `SpellFaerieFire` | Not started |
| `magic.pas` | `SpellInvisibilityToAnimals` | Not started |
| `magic.pas` | `SpellCharmMonsters` | Not started |
| `magic.pas` | `SpellConfusion` | Not started |
| `magic.pas` | `SpellDimensionDoor` | Not started |
| `magic.pas` | `SpellFear` | Not started |
| `magic.pas` | `SpellFireShield` | Not started |
| `magic.pas` | `SpellFumble` | Not started |
| `magic.pas` | `SpellIceStorm` | Not started |
| `magic.pas` | `SpellMinorGlobeOfInvulnerability` | Not started |
| `magic.pas` | `SpellCloudkill` | Not started |
| `magic.pas` | `SpellConeOfCold` | Not started |
| `magic.pas` | `SpellFeeblemind` | Not started |
| `magic.pas` | `SpellImmuneBreath` | Not started |
| `magic.pas` | `SpellImmuneParalysis` | Not started |
| `magic.pas` | `SpellTurnInvisible` | Not started |
| `magic.pas` | `SpellConeBlast` | Not started |
| `magic.pas` | `SpellHealSelf` | Not started |
| `magic.pas` | `EffBlindBreathEnergyBolt` | Not started |
| `magic.pas` | `EffThrowFireball` | Not started |
| `magic.pas` | `EffBreathePoison` | Not started |
| `magic.pas` | `EffBreatheLightning` | Not started |
| `magic.pas` | `EffBreatheAcid` | Not started |
| `magic.pas` | `EffDragonBreath` | Not started |
| `magic.pas` | `SpellKnown` | Not started |
| `magic.pas` | `ClassCanCastSpell` | Not started |
| `magic.pas` | `AddScrollSpellLine` | Not started |
| `magic.pas` | `AddSpellToList` | Not started |
| `magic.pas` | `AddScrollSpells` | Not started |
| `magic.pas` | `AddAllScrollSpells` | Not started |
| `magic.pas` | `CalcSpellDuration` | Not started |
| `magic.pas` | `ResolveSpell` | Not started |
| `magic.pas` | `CollectConeTargets` | Not started |
| `magic.pas` | `ApplyEffectToTargets` | Not started |
| `magic.pas` | `CastOneSide` | Not started |
| `magic.pas` | `RemoveDiseaseEffects` | Not started |
| `magic.pas` | `SetLine` | Not started |
| `magic.pas` | `ClampCell` | Not started |
| `magic.pas` | `CollectAlong` | Not started |
| `magic.pas` | `CloudDispelled` | Not started |
| `magic.pas` | `HasteSlowLogic` | Not started |
| `magic.pas` | `LightningAttackAt` | Not started |
| `magic.pas` | `LightningPath` | Not started |
| `mapcurs.pas` | `DrawCursor` | Not started |
| `mapcurs.pas` | `RestoreCursorBackground` | Not started |
| `mapcurs.pas` | `PrimeMapCurs` | Not started |
| `maptiles.pas` | `Load24x24Set` | Not started |
| `maptiles.pas` | `Copy2DTile` | Not started |
| `maptiles.pas` | `FreeIconAnim` | Not started |
| `maptiles.pas` | `LoadIconAnim` | Not started |
| `maptiles.pas` | `DrawIconAnimSprite` | Not started |
| `maptiles.pas` | `PrimeMapTiles` | Not started |
| `mapview.pas` | `DisplayMapView` | Not started |
| `mapview.pas` | `PrimeMapView` | Not started |
| `mapview.pas` | `HorizonUpperColorOf` | Not started |
| `mapview.pas` | `HorizonLowerColorOf` | Not started |
| `mapview.pas` | `FloorColorOf` | Not started |
| `menucore.pas` | `FindListMember` | Not started |
| `menucore.pas` | `MenuHorizontal` | Not started |
| `menucore.pas` | `ClearBottomLine` | Not started |
| `menucore.pas` | `MenuVertical` | Not started |
| `menucore.pas` | `YesNoMenu` | Not started |
| `menucore.pas` | `AllocStringList` | Not started |
| `menucore.pas` | `FreeStringList` | Not started |
| `menucore.pas` | `PrimeMenuCore` | Not started |
| `menucore.pas` | `ListCount` | Not started |
| `menucore.pas` | `ParseMenu` | Not started |
| `menucore.pas` | `DisplayOption` | Not started |
| `menucore.pas` | `LastLabelBefore` | Not started |
| `menucore.pas` | `DrawPage` | Not started |
| `menucore.pas` | `FirstNonBlank` | Not started |
| `menucore.pas` | `LastNonBlank` | Not started |
| `menucore.pas` | `HighlightLine` | Not started |
| `menucore.pas` | `UnhighlightLine` | Not started |
| `menucore.pas` | `SkipLabels` | Not started |
| `menucore.pas` | `MovePage` | Not started |
| `menucore.pas` | `MoveLine` | Not started |
| `money.pas` | `CheckOverload` | Not started |
| `money.pas` | `PoolMoney` | Not started |
| `money.pas` | `ShareMoney` | Not started |
| `money.pas` | `TakeMoneyMenu` | Not started |
| `money.pas` | `ParseMoneyType` | Not started |
| `money.pas` | `InputNumberMax` | Not started |
| `money.pas` | `TradeMoney` | Not started |
| `money.pas` | `DropMoney` | Not started |
| `money.pas` | `DetermineTreasure` | Not started |
| `money.pas` | `SetCreatureCoinsInSteel` | Not started |
| `money.pas` | `SetTreasureCoinsInSteel` | Not started |
| `money.pas` | `CoinValueInSteel` | Not started |
| `money.pas` | `GenerateRandomItem` | Not started |
| `money.pas` | `AppraiseMenu` | Not started |
| `money.pas` | `PrimeMoney` | Not started |
| `money.pas` | `CarryingCapacity` | Not started |
| `money.pas` | `RemoveWeight` | Not started |
| `money.pas` | `AddWeight` | Not started |
| `money.pas` | `GiveSteel` | Not started |
| `money.pas` | `CountPoolers` | Not started |
| `money.pas` | `TakeMoney` | Not started |
| `money.pas` | `RandomBonus` | Not started |
| `mouse.pas` | `InitMouse` | Not started |
| `mouse.pas` | `ShowMouse` | Not started |
| `mouse.pas` | `HideMouse` | Not started |
| `mouse.pas` | `GetMouse` | Not started |
| `mouse.pas` | `SetMouse` | Not started |
| `mouse.pas` | `SetMouseCursor` | Not started |
| `mouse.pas` | `ResetMouse` | Not started |
| `mouse.pas` | `MouseDirection` | Not started |
| `pathing.pas` | `SignOf` | Not started |
| `pathing.pas` | `PathFind` | Not started |
| `pathing.pas` | `NextPathStep` | Not started |
| `pathing.pas` | `IsDirToward` | Not started |
| `pathing.pas` | `WalkLine` | Implemented |
| `pathing.pas` | `BuildTargetList` | Not started |
| `pathing.pas` | `PrimePathing` | Not started |
| `pathing.pas` | `SortTargets` | Not started |
| `portrait.pas` | `DisplayImageBuf` | Not started |
| `portrait.pas` | `LoadAnimation` | Not started |
| `portrait.pas` | `FreeAnimation` | Not started |
| `portrait.pas` | `DisplayPortraitBufs` | Not started |
| `portrait.pas` | `LoadPortraitBufs` | Not started |
| `portrait.pas` | `Show3DSprite` | Not started |
| `portrait.pas` | `LoadBigPic` | Not started |
| `portrait.pas` | `DisplayBigPic` | Not started |
| `portrait.pas` | `PrimePortrait` | Not started |
| `portrait.pas` | `DisplayPortraitHead` | Not started |
| `portrait.pas` | `DisplayPortraitBody` | Not started |
| `postcbt.pas` | `PostCombat` | Implemented |
| `postcbt.pas` | `PrimePostCbt` | Not started |
| `postcbt.pas` | `DetermineLootExp` | Not started |
| `postcbt.pas` | `AwardExperience` | Implemented |
| `postcbt.pas` | `DetermineCombatResults` | Not started |
| `postcbt.pas` | `PostCombatSummary` | Not started |
| `postcbt.pas` | `LootTakeItemSelection` | Not started |
| `postcbt.pas` | `LootTakeItemMenu` | Not started |
| `postcbt.pas` | `LootTakeMenu` | Not started |
| `postcbt.pas` | `LootMenu` | Not started |
| `postcbt.pas` | `PostCombatCreatureCleanup` | Not started |
| `postcbt.pas` | `NpcTreasureShare` | Not started |
| `postcbt.pas` | `BankPoolClone` | Not started |
| `saveload.pas` | `LoadCharlist` | Not started |
| `saveload.pas` | `LoadCharIconAnim` | Not started |
| `saveload.pas` | `DeleteCharacterFiles` | Not started |
| `saveload.pas` | `SaveChar` | Not started |
| `saveload.pas` | `LoadChar` | Not started |
| `saveload.pas` | `LoadCreatureData` | Not started |
| `saveload.pas` | `AddCreatureToParty` | Not started |
| `saveload.pas` | `LoadGame` | Not started |
| `saveload.pas` | `SaveGame` | Not started |
| `saveload.pas` | `AddCharToParty` | Not started |
| `saveload.pas` | `PrimeSaveLoad` | Not started |
| `saveload.pas` | `CheckSaveDir` | Not started |
| `saveload.pas` | `CStrToStr` | Not started |
| `saveload.pas` | `ScanSaveFiles` | Not started |
| `saveload.pas` | `MergeIcon` | Not started |
| `saveload.pas` | `ComputePartySaveSize` | Not started |
| `shop.pas` | `ShopMainMenu` | Not started |
| `shop.pas` | `GiveItemCopyToCreature` | Not started |
| `shop.pas` | `PrimeShop` | Not started |
| `shop.pas` | `ShopBuyItemSelection` | Not started |
| `shop.pas` | `ShopBuyMenu` | Not started |
| `sndload.pas` | `LoadMidiDriver` | Not started |
| `sndload.pas` | `ShutdownSound` | Not started |
| `sndload.pas` | `LoadSound` | Not started |
| `sndload.pas` | `PlaySound` | Not started |
| `sndload.pas` | `InstallTimer` | Not started |
| `sndload.pas` | `UninstallTimer` | Not started |
| `sndload.pas` | `DriverDispatch` | Not started |
| `sndload.pas` | `DriverCommand` | Not started |
| `sounddrv.pas` | `SoundCommand` | Not started |
| `sounddrv.pas` | `StartSound` | Not started |
| `sounddrv.pas` | `InstallSoundTimer` | Not started |
| `sounddrv.pas` | `UninstallSoundTimer` | Not started |
| `sounddrv.pas` | `ProgramSpeakerVoices` | Not started |
| `sounddrv.pas` | `ProgramTandyVoices` | Not started |
| `sounddrv.pas` | `SetVoiceByte` | Not started |
| `sounddrv.pas` | `DriverData` | Not started |
| `sym8x8.pas` | `Load8x8Set` | Not started |
| `sym8x8.pas` | `Put8x8Sym` | Not started |
| `sym8x8.pas` | `PrimeSym8x8` | Not started |
| `temple.pas` | `TempleMainMenu` | Not started |
| `temple.pas` | `PrimeTemple` | Not started |
| `temple.pas` | `ConfirmCureAnyway` | Not started |
| `temple.pas` | `ConfirmCureCost` | Not started |
| `temple.pas` | `CureBlindness` | Not started |
| `temple.pas` | `CureDisease` | Not started |
| `temple.pas` | `CureWounds` | Not started |
| `temple.pas` | `RaiseDead` | Not started |
| `temple.pas` | `NeutralizePoison` | Not started |
| `temple.pas` | `RemoveCurse` | Not started |
| `temple.pas` | `StoneToFlesh` | Not started |
| `temple.pas` | `HealMenu` | Not started |
| `textrend.pas` | `ResetEgaGc` | Not started |
| `textrend.pas` | `SetupEgaCurrentPage` | Not started |
| `textrend.pas` | `SetupEgaOtherPage` | Not started |
| `textrend.pas` | `FillRectEga` | Not started |
| `textrend.pas` | `LoadGameFont` | Not started |
| `textrend.pas` | `RenderChar` | Not started |
| `textrend.pas` | `PrintSpaces` | Not started |
| `textrend.pas` | `DisplayString` | Not started |
| `textrend.pas` | `DisplayMessageWindow` | Not started |
| `textrend.pas` | `ReadString` | Implemented |
| `textrend.pas` | `ReadNumber` | Not started |
| `textrend.pas` | `DisplayAndPause` | Not started |
| `textrend.pas` | `GetTicks` | Not started |
| `textrend.pas` | `ClearScreen` | Not started |
| `textrend.pas` | `PrintAndPause` | Not started |
| `textrend.pas` | `PauseOnly` | Not started |
| `textrend.pas` | `ClearRect` | Not started |
| `textrend.pas` | `RenderCharCga` | Not started |
| `textrend.pas` | `RenderCharEga` | Not started |
| `textrend.pas` | `RenderCharTandy` | Not started |
| `textrend.pas` | `PrintCharInWindow` | Not started |
| `textrend.pas` | `FindNewIndex` | Not started |
| `view3d.pas` | `SetView3DColors` | Not started |
| `view3d.pas` | `GetWallType` | Implemented |
| `view3d.pas` | `GetBarrierType` | Implemented |
| `view3d.pas` | `GetMapEvent` | Not started |
| `view3d.pas` | `Display3DMapView` | Not started |
| `view3d.pas` | `LoadWallSet` | Implemented |
| `view3d.pas` | `Load3DMap` | Not started |
| `view3d.pas` | `PrimeView3D` | Not started |
| `view3d.pas` | `DrawAutoMap` | Not started |
| `view3d.pas` | `DrawBackdrop` | Not started |
| `view3d.pas` | `DrawWallSlice` | Not started |
| `view3d.pas` | `Valid3DCoords` | Not started |
| `viewchar.pas` | `DisplayChar` | Not started |
| `viewchar.pas` | `PrintCombatStats` | Not started |
| `viewchar.pas` | `PrintStat` | Not started |
| `viewchar.pas` | `PrintMoney` | Not started |
| `viewchar.pas` | `ViewCharMenu` | Not started |
| `viewchar.pas` | `UseItemMenu` | Not started |
| `viewchar.pas` | `ToggleReadyItem` | Not started |
| `viewchar.pas` | `UseItem` | Not started |
| `viewchar.pas` | `CannotCarryItem` | Not started |
| `viewchar.pas` | `SelectPrevNextChar` | Not started |
| `viewchar.pas` | `CreatureCoinValueInSteel` | Not started |
| `viewchar.pas` | `SpellMenu` | Not started |
| `viewchar.pas` | `PrimeViewChar` | Not started |
| `viewchar.pas` | `PickCharacter` | Not started |
| `viewchar.pas` | `ItemTradeMenu` | Not started |
| `viewchar.pas` | `HalveItem` | Not started |
| `viewchar.pas` | `JoinItem` | Not started |
| `viewchar.pas` | `SellItem` | Not started |
| `viewchar.pas` | `IdentifyItem` | Not started |
| `viewchar.pas` | `TradeTreasureMenu` | Not started |
| `viewchar.pas` | `DropMoneyMenu` | Not started |
| `viewchar.pas` | `CanHeal` | Not started |
| `viewchar.pas` | `CanCure` | Not started |
| `viewchar.pas` | `PaladinLayOnHands` | Not started |
| `viewchar.pas` | `PaladinCureDisease` | Not started |
| `viewchar.pas` | `RightAlignField` | Not started |
| `viewchar.pas` | `CheckItemAvail` | Not started |
| `viewchar.pas` | `ViewItemDetail` | Not started |
| `viewchar.pas` | `ToggleItemEffect` | Not started |
