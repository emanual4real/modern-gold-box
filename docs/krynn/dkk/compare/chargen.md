# `chargen.pas` in Champions of Krynn and Death Knights of Krynn

The icon editor (`CustomizeIcon`, its helpers and `SetDefaultIcon`) is compared first. The sections after it cover the screens of
training, the Knight petition, creation and modification, and joining the party. The rest of `chargen.pas` is not compared here.

Sources compared:

- CoK: `origin source/champions-of-krynn/src/chargen.pas:1271-1491`, with `saveload.pas` `LoadCharIconAnim`, `menucore.pas` and `gdconsts.pas`
- DKK: `origin source/death-knights-of-krynn/src/chargen.pas:1314-1606`, with the same units

Findings come from reading those routines and the two ports. Nothing was run.

## Differences between the games

| # | Subject | CoK | DKK | Ports before sharing |
| --- | --- | --- | --- | --- |
| IC-1 | Escape in an editor menu | Acts as Exit: at the top menu it goes on to the question, in a submenu it undoes that step (`menucore.pas` returns #0 with `ext` false) | Does nothing. Escape sets `menuExtendedKey` (`menucore.pas:567-570`), so the whole `case` is skipped. Its own Escape checks inside the `case` can never run (a source defect) | Each follows its source |
| IC-2 | Highlighted answer of "Is this icon ok?" | No (`menucore.pas`, `YesNoMenu`) | Yes (`YesNoMenu(iconOkQuery, yesKey)`) | Each follows its source |
| IC-3 | Question text | "Is this icon ok? " | "is this icon ok? " | Each follows its source |
| IC-4 | Default weapon for a Paladin with no cleric or ranger level | No Paladin test, so a single-class Paladin falls through to body 5 | Body 24, as for Knights and Fighters (`chargen.pas:1323-1325`) | `CharacterIconRules` follows CoK: no Paladin test |

## Same in both

- The five menus and their order. CoK edits the menu text (Hair or Face, Small or Large) and DKK disables choices; the player sees the same words.
- The size menu offers only the other size.
- Part and color steps, wrapping (heads 0-13, bodies 0-31, colors 0-15), Keep and Exit.
- The part and color slot mapping, and the palette entries the six colors repaint (1, 2, 3, 4, 6, 7, and each plus 8).
- Color 8 of the merged icon becomes black.
- The old and new labels, their positions, and the picture offset: both `FlushView`s show the view buffer one character column in and eight scanlines down.
- No color menus on CGA.
- Called after the name at creation and from camp Alter.

## Data that differs by game

- Head and body archives, and palettes.
- The square behind each pose: animation slot 25 in CoK (COMSPR entry 25), slot 28 in DKK (COMSPR entry 15).

## Shared screen (2026-12-26)

Both games use `ModernGoldBox.Presentation.IconEditor`, DKK's former editor. Each game supplies its art (`IIconEditorArt`: `ChampionsIconArt`,
`DkkIconArt`) and draws the window frame. CoK hosts it through `IconEditorScreen`, from character creation and camp Alter. This also fixed two
CoK defects found above: the "old" picture now shows the icon as kept after answering No, and the pictures are drawn one column and eight
scanlines further on. `CharacterAppearanceSession` and its renderer are gone.

A click beside the menu words does nothing. Escape on the closing question asks again, as `YesNoMenu` does in both sources.

Remaining port differences are commented in `IconEditor.cs` (CGA) and `DkkIconArt.cs` (combat palette). Neither game's editor has been seen in a
window since the move.

## Decisions

User, 2026-12-26, for both games:

| # | Decided | Replaces |
| --- | --- | --- |
| IC-1 | Escape acts as the menu's Exit (CoK) | DKK: Escape does nothing |
| IC-2 | The closing question starts on Yes (DKK) | CoK: starts on No |
| IC-3 | "Is this icon ok? " (CoK) | DKK's lowercase wording |
| IC-4 | A Paladin starts with body 24 (DKK) | CoK: body 5 |

### Training and Knight promotion

User, 2026-12-26:

| # | Decided | Replaces |
| --- | --- | --- |
| TR-1 | Kender Fighters and Rangers stop at DKK's racial cap, level 5 | CoK: level 6 with Strength 17, 7 with 18 (a Kender has at most 16, so nothing changes in play) |
| TR-2 | CoK keeps its own limits for every other race (the end of its experience table) | DKK's whole cap table, which would stop a CoK Mountain Dwarf Thief at 8 instead of 9 |
| TR-3 | A negative Constitution bonus shared among classes stays negative, in both games | Both sources hold it in a Byte, gaining about 127 hit points (DKK's port did the same) |
| TR-4 | DKK reads "not enough experience" | The cut-off "not enough experienc" |

The classes ready to train (`Krynn.Core.Characters.TrainingRules`), the hit points of a level (`LevelHitPoints`) and the Knight petition
and promotion (`Krynn.Core.Knights.KnightPromotionRules`) are shared. Experience tables, spell-choice conditions, new-character spells,
CoK's free training and drained-level recovery stay with each game. The new spell asked for after training is picked on
`TrainingScreen` since 2026-12-27: both sources reopen the list until a spell is chosen, keeping the cursor.

Fixed while sharing: DKK's Knight petition and promotion read the experience table one level too high (`chargen.pas:1894`, `1945`, `1964`),
so a petition needed the experience of the level above and a promotion could take a level the knight had earned.

User, 2026-12-27, for both games:

| # | Decided | Replaces |
| --- | --- | --- |
| TR-5 | A knight who is too inexperienced or does not qualify is offered Exit alone (CoK) | DKK: Change is offered whatever the petition found (`chargen.pas:1990-1998`, a source defect) |
| TR-6 | DKK's wording on both screens, with "is too inexperienced" spelled out | CoK: "Not Enough Experience", "Knight Of The Sword" and other capitals; DKK: the cut-off " is too inexperience" |
| TR-7 | A ranger above level 8 picks a spell only when the ranger level rose (DKK) | CoK: whichever class rose (`chargen.pas:1809`) |
| TR-8 | "do you wish to train? " starts on Yes (DKK) | CoK: starts on No |

## Shared screens (2026-12-27)

Both games use `ModernGoldBox.Presentation.TrainingScreen` and `Krynn.Presentation.KnightOrderScreen`, built from DKK's screens. Each game
supplies the character (`ITrainingHost`, `IKnightOrderHost`) and draws the frame. The spell picked after training stays each game's own
list. CoK no longer says "Congratulations..." on the party menu, "Training canceled.", "Promotion canceled." or "changed orders": as in
both sources, the messages show on the screen itself and declining says nothing. Neither screen has been seen in a window.

## Creating and modifying a character (2026-12-27)

`chargen.pas:CreateCharacterMenu` (CoK 258-832, DKK 259-869) and `ModifyCharacterMenu` (CoK 887-1152, DKK 895-1198) on the screens. The
rules (races, classes, rolls, starting experience and equipment, limits) differ and stay with each game.

User, 2026-12-27, for both games:

| # | Decided | Replaces |
| --- | --- | --- |
| CC-1 | "save character? " starting on Yes (DKK) | CoK: "Save NAME? " starting on No |
| CC-2 | DKK's wording, with "Pick Deity" spelled right | CoK: "Pick God", "Reroll stats? ", "Character name: "; DKK: "Pick Diety" |
| CC-3 | In Modify's name field, Escape abandons the changes and Enter moves to the next field (CoK) | DKK: both repeat the last menu choice (`chargen.pas:944-1060`) |
| CC-4 | Left and Right move the name cursor | Both sources ignore them |

Both games use `ModernGoldBox.Presentation.CharacterCreationScreen` and `CharacterModifyScreen`; `Krynn.Presentation.KrynnCreationLists`
supplies the list headings and each game the character (`ICharacterCreationHost`, `ICharacterModifyHost`).

Two port defects are fixed with the move: saving over a name already saved now asks to overwrite and, on No, for a new file name
(`saveload.pas`, CoK 383-393, DKK 360-369). CoK used to discard the new character on No, and DKK overwrote without asking. DKK's
Remove Character asks too since the party menu was shared. Neither screen has been seen in a window.

## The party menu (2026-12-27)

Both games' party menu (`chargen.pas:MainMenu`) is `ModernGoldBox.Presentation.PartyMenuScreen`, with the game behind it in
`IPartyMenuHost` (`ChampionsOfKrynn.Presentation` `PartyMenuHost.cs`, DKK `CampParty.cs`).

| # | Decided (user, 2026-12-27) | Replaces |
| --- | --- | --- |
| PM-1 | Exit, "quit anyway?" answered No: save, then quit (DKK `chargen.pas:241-246`) | CoK: save and return to the menu (`chargen.pas:230-236`) |
| PM-2 | A party emptied by Drop or Remove resets the game (DKK `chargen.pas:252-257`), in both games | CoK kept the game world |
| PM-3 | DKK's labels: "Select" alone, "Knight Change Order" | CoK: "Choose a FUNCTION ", "Knight Change Classes" |
| PM-4 | DKK's drop messages, spelled "breathes a sigh of relief" | CoK: "You dump NAME out back."; DKK: "breathe a sigh of relief" |
| PM-6 | No letter shortcuts and no F1 | CoK's port took an entry's first letter, and F1 for Create |

With the DKK wording, CoK's questions, the Add list's query and the Load question now read as DKK's ("drop NAME forever ",
"game not saved. quit anyway? ", "add a character: ", "load which game: ", "too many rangers in your party").

Kept per game: CoK's "Pick Character" words are "Select Exit" and DKK's "Select"; Escape on the list asks to exit in CoK and does
nothing in DKK; DKK's Add asks "add from where?" and its Load offers the quick save.

Still different from the source: removing a non-player character drops the member picked without asking "Pick Character" again;
turning the mouse on does not
move the pointer to the right edge; the 'J' free-training switch is not ported.

Initialize Mouse/Joystick turns the mouse on and off in both games (CoK since 2026-12-27; it was deferred by operator decision on
2026-12-20). The joystick row is left out (D7), and each game keeps the choice in its own settings file (`cok-settings.json`,
`dkk-settings.json`). Both games draw the original arrow (`ArrowCursor`, the same mask in both sources).

## Joining the party (2026-12-26)

`Krynn.Core.Characters.PartyAdditionRules` is used by both games' Add Character, and by DKK's party import.

| Difference | CoK | DKK source | Decision |
| --- | --- | --- | --- |
| A Paladin and an evil character in one party | Refused, with a message | Allowed | Both refuse (user, 2026-12-26) |

Importing a party applies neither refusal to anyone (user, 2026-12-26): its members were already travelling together.
The other limits still apply, and the Add Character menu applies all of them.

An evil NPC is outside both refusals in both games (user, 2026-12-26): it does not keep a Paladin out, and a Paladin
does not keep it out.

CoK creates no Paladins, so its refusals need one brought in from outside. Neither Krynn game lets a player create an
evil character.
