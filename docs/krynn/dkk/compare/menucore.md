# `menucore.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/menucore.pas` (787 lines)
- DKK: `origin source/death-knights-of-krynn/src/menucore.pas` (1,039 lines)

Findings come from reading both units, `tools/pascal_routine_compare.py menucore`, and the CoK port's current menu code
(`ChampionsOfKrynn.Presentation/MainMenu/MenuHorizontalInput.cs`, `HorizontalMenuSession`, `VerticalMenuSession`,
`ChampionsOfKrynn.MonoGame/MonoGameMainMenu.cs`). Nothing was run.

This is the comparison for slice 1 of the shared screens (`docs/PLAN.md`, decision of 2026-12-24): DKK's menus are the
shared ones, and CoK moves onto them once the decisions below are made.

## Where the shared menus are

Moved 2026-12-24 from DKK to `src/ModernGoldBox.Presentation/Menus/` (namespace `ModernGoldBox.Presentation.Menus`), with no
change in behavior: `HorizontalMenu`, `HorizontalMenuView`, `VerticalMenuList`, `VerticalMenuView`, `MenuClickRules` (with
`MenuClickContext` and `InterfaceState`) and `PointerRules`. Their tests moved to `tests/ModernGoldBox.Presentation.Tests/Menus/`.
DKK uses them; CoK does not yet.

## Summary

| Routine | CoK lines | DKK lines | Result |
| --- | --- | --- | --- |
| `FindListMember` / `MenuRowAt`, `ListCount` / `MenuRowCount` | 100-132 | 85-117 | Same (renamed) |
| `EnableChoices`, `AppendChoice` | none | 119-132 | DKK only: a menu offers only the enabled words, and answers with the word's ordinal |
| `MenuHorizontal` | 134-435 | 134-652 | Different (56% of the shape): see below |
| `ClearBottomLine` | 437-440 | 654-657 | Same |
| `MenuVertical` | 442-740 | 659-993 | Same rules; Next, Prev and Exit are answered by ordinal in DKK |
| `YesNoMenu` | 742-752 | 995-1005 | DKK's caller picks the default; CoK always starts on No |
| `AllocStringList`, `FreeStringList` | 754-784 | 1007-1037 | Same (renamed); not applicable in C# |
| `PrimeMenuCore` | 94-98 | none | Overlay priming; not applicable |

## `MenuHorizontal`

The same in both: the words and their hotkeys (a digit or capital starts a word), Left and Right and 4 and 6 move the highlight
with wrap, a hotkey picks its word, Enter takes the highlighted word, any other extended key ends the menu with its scan code, the
digits 1-9 and `\` stand for keypad keys when the caller asks (`reinterpret` in CoK, `allowExit` in DKK), the timeout answer, the
portrait animation, and the click rules for the party list, the combat arena, the 3D view, the overland map, the bottom row and the
modify screen.

The differences:

| | CoK | DKK |
| --- | --- | --- |
| What a menu answers | The word's hotkey character | The word's ordinal among the caller's words (`EnableChoices`, `MapMenuKey`) |
| Disabled words | The caller builds the string without them | The caller passes all words and enables some; the others are dropped (`NormalizeMenu`) |
| Two-line menus (`@`) | None | Rows 23-24; Up and Down (and 2 and 8) move between the lines |
| Space | Ends the menu and answers `' '` (402) | Does nothing (not a hotkey) |
| `4` or `6` when it is also a word's hotkey | Always moves the highlight when there are several words (368-397) | The hotkey wins; the key moves only when no word has it (616-624) |
| `4` or `6` with one word and no `reinterpret` | Ends the menu and answers the digit | Does nothing |
| Escape | Answers `#0`, not extended | Answers Escape (27), extended |
| Colors | Passed by each call (`qCol`, `mCol`, `hlCol`) | Globals (`menuLabelColor`, `menuItemColor`, `menuHighlightColor`); the shared view has settable colors |
| A click on the party list on the member already current | Makes it current again and answers Up (279-301) | Takes the highlighted word (`HandlePartyClick`, 242-266) |
| A click on a list row (with a vertical menu up) | Answers Enter; `MenuVertical` moves the highlight to the row, and never picks by click (715-728) | The first click moves the highlight; a click on the highlighted row picks it (`HandleHotspotClick`, `MenuVertical` 966-985) |
| A click elsewhere in combat (rows 0-22) | Nothing | `T` on a two-line menu, `M` at the aim prompt (588-597) |
| Portrait animation | Loops | Stops at a frame whose duration is 99 (542-543) |

Most of these change nothing the player sees: the ordinals, disabled words, Escape's code and the colors are how the caller and
the menu talk to each other, and CoK's callers can be written against DKK's form with the same result. The rows marked in the
Decisions table below are the ones a CoK player could notice.

### What the CoK port did when this was written

The CoK classes named here (`MenuHorizontalInput`, `HorizontalMenuSession`) were deleted on 2026-12-27, after CoK moved onto the
shared menus.

The CoK port follows CoK's keyboard rules (`MenuHorizontalInput.Route`, from menucore.pas:247-421) and has almost no mouse: only the
Play / Demo prompt and the main menu list take a click (`MonoGameMainMenu.Update`), and one click on a main menu row picks it at once
(a port addition: the CoK source only moves the highlight). The CoK host also adds keys of its own on some screens, such as Up and
Down on the Play / Demo prompt and Space to accept it. Moving CoK onto the shared menus replaces these with the shared rules.

## `MenuVertical`

The list rules are the same: the page top kept between calls, the cursor wrapping within the page and skipping headings, Page Up
and Page Down, P and N, Escape and E, and the window drawing. The differences:

| | CoK | DKK |
| --- | --- | --- |
| Next, Prev, Exit | Hotkeys N, P, E on the bottom line, tested before the caller's words, so a caller's word starting with N, P or E pages or exits instead | Answered by ordinal after the caller's words; a caller's word with the same hotkey wins (`MapMenuKey` finds the first slot) |
| Prev offered | When the page top is past the leading headings (689) | The same in the source (926); the port offers it whenever the page top is past 0 (DECIDED, user, 2026-12-23, `VerticalMenuList.HasPrevious`) |
| A heading redrawn after the highlight | In the label color | In the item color (`UnhighlightLine`, both branches); the cursor never rests on a heading, so this is not seen |

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided. DKK's behavior is the proposed default (CLAUDE.md,
"Multiple games and overrides"). All eight rows were decided on 2026-12-24 (DKK's behavior for each, and the MC-7 fix for both games). They take effect for CoK as each CoK menu moves onto the shared menus; until then CoK keeps its own menu code.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| MC-1 | Space in a menu | Ends the menu (the caller sees a space) | Does nothing | DKK (user, 2026-12-24): Space does nothing; applies to CoK when it moves onto the shared menus |
| MC-2 | `4` or `6` when a word's hotkey is that digit | Moves the highlight | Picks the word | DKK (user, 2026-12-24): the hotkey picks the word; applies to CoK when it moves onto the shared menus |
| MC-3 | `4` or `6` in a one-word menu | Ends the menu with the digit | Does nothing | DKK (user, 2026-12-24): the key does nothing; applies to CoK when it moves onto the shared menus |
| MC-4 | Mouse in every menu (party list, arena, 3D view, overland, bottom row, list rows, modify screen) | None in the port except the main menu and Play / Demo (TODO of 2026-12-23) | DKK's click rules | DKK (user, 2026-12-24): DKK's click rules on every CoK menu; closes the TODO of 2026-12-23 |
| MC-5 | Clicking a list row | Port: one click picks the main menu row; source: a click only moves the highlight | First click highlights, a click on the highlighted row picks | DKK (user, 2026-12-24): first click highlights, a click on the highlighted row picks; CoK's main menu changes from one click to two |
| MC-6 | A caller's word whose hotkey is N, P or E in a vertical menu | Pages or exits | Picks the word | DKK (user, 2026-12-24): the caller's word wins; Next, Prev and Exit stay reachable by Page keys, Escape or a click |
| MC-7 | Prev on a page just below a single heading | Not offered (the source's defect) | Offered (fixed by the user for DKK, 2026-12-23) | Fix (user, 2026-12-24): Prev is offered whenever the page top is past 0, in both games; CoK's menucore.pas:689 defect is fixed when CoK moves onto the shared menus |
| MC-8 | CoK host keys that the source does not have (Up, Down and Space on Play / Demo; Escape quits) | Kept | Dropped: the menu takes only the source's keys | DKK (user, 2026-12-24): only the source's keys. Correction of the same day: in the source an extended key other than Left and Right (Up, Down, Escape) does not do nothing; it ends the menu and the game goes on as Play (menucore.pas CoK 253-266, DKK 562-572). The port's Escape-quits-to-DOS on this prompt goes too. Done for the Play / Demo prompt |

Changed 2026-12-27 (user): on the Play / Demo prompt, Escape and the extended keys other than Left and Right now do nothing in CoK as
well, as in DKK (2026-12-23). This replaces the MC-8 correction's "the game goes on as Play".

### Exploration map menu (`explore.pas:MapMainMenu`)

Both games use `Krynn.Presentation.ExplorationMenus` (2026-12-27); CoK's `MapMainMenuSession` adapts it to CoK's session.
MC-1 to MC-4 apply to CoK's map menu from that date, including mouse clicks on the words, the 3D view and the overland map.

| ID | Difference | CoK (before) | DKK | Decision |
| --- | --- | --- | --- | --- |
| MM-1 | Escape on the 3D `Exit` menu | Does nothing | Leaves the menu | DKK (user, 2026-12-27) |
| MM-2 | Escape on the overland `Exit` menu | Does nothing | Leaves the menu and also steps (source defect) | Leave without a step, both games (user, 2026-12-27) |
| MM-3 | Home, End and Page keys on the main map menu | Choose the first party member | Do nothing | DKK (user, 2026-12-27); Up and Down change member in both |
| MM-4 | The highlighted word | One highlight for every bottom-row menu, first word after Cast, View and Encamp | The map menu remembers its own | DKK (user, 2026-12-27). CoK's locked-door and script menus still start from the shared highlight |

CoK's locked-door menu (no DKK counterpart) is on the shared horizontal menu from 2026-12-27, with MC-1 to MC-4.

Not built in either game: a click on the party panel to choose a member.

### Script menus and the party member prompt

Both games use `Krynn.Presentation.ScriptMenuSelect` (2026-12-27) for script horizontal menus (with CoK's encounter and parlay
menus, which DKK does not have), DKK's continue prompt and WHO.

| ID | Difference | CoK (before) | DKK | Decision |
| --- | --- | --- | --- | --- |
| SM-1 | Color of a one-word menu | White | Light green | DKK (user, 2026-12-27). Neither game lets Escape pass it |
| SM-2 | When Up and Down change the current member | Always | Only off the overland with `wildOn` 1 (`eclmenu.pas:775-781`), which is hardly ever; the DKK port did not do it | CoK, both games (user, 2026-12-27) |
| SM-3 | Home, End, Page keys, and Left or Right on a one-word menu | Choose the first member | Do nothing | DKK (user, 2026-12-27) |
| SM-4 | Escape in the party member prompt | Does nothing | Ends the prompt on the current member (`charhlp.pas:1674`) | CoK, both games (user, 2026-12-27) |

### Script lists and typed input

From 2026-12-27 CoK's VERTICAL MENU is on the shared `VerticalMenuView` (MC-4 to MC-7 apply), and its INPUT STRING and INPUT
NUMBER on the shared `StringPrompt` and `NumberPrompt`. Both games' sources behave the same here, so no decision was needed.
This ends CoK port differences: a list that scrolled with no Next, Prev or Escape, replies not put in capitals, and a number that
was refused instead of asked for again.

## Implications for sharing

- The keyboard and click rules are DKK's, and they are shared already. CoK moves onto them caller by caller, writing each menu in
  DKK's form (all words, some enabled, answers by ordinal).
- The colors are per menu in CoK, so each CoK caller sets the view's colors.
- Drawing: the shared views draw into `IndexedCanvas`. CoK's screens draw through its own text grid, so CoK needs to host an
  `IndexedCanvas` for the menu rows before its first menu moves (the 2026-12-23 decision of one VGA-style canvas for every game
  already points that way).
