# Temple (`temple.pas`)

## Changes decided 2026-12-26

From DKK's temple: the Heal menu shows the character's name and hit points, and Escape on the main menu exits. The
shared cure rules are `Krynn.Core.Temple.TempleCureRules`. See [temple.md](../dkk/compare/temple.md).

## Changes decided 2026-12-27

The temple is on the shared `ModernGoldBox.Presentation.ShopTempleScreen`, with DKK's wording and appraisal labels. The
priest's notice (now DKK's) stays on screen with the leave question, which fixes the source defect below.

## Open

### Partially implemented

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Prices and payment | `TempleService` | Partial | `temple.pas:49-78`; `TempleServiceTests` covers all ten prices, character-first payment, pool fallback, no combining, and confirmation order |
| Disease cure | `TempleService` | Partial | `temple.pas:102-130`, `gdconsts.pas:73-77`; removes the six listed effects and recalculates Strength, but general effect handlers remain |
| Wound healing and Heal | `TempleService` | Partial | `temple.pas:135-183`, `fxengine.pas:167-175`; source dice, prices, byte-overflow HP restoration, and disease removal callbacks are tested. Damage condition dispatch and other removal callbacks remain incomplete |
| Remove Curse | `TempleService` / `RemoveCurseService` | Partial | `temple.pas:298-327`, `magic.pas:1707-1727`; curse effect and first cursed-item unequipping are ported. Supported special-item callbacks and ability recalculation are connected; unsupported callback kinds and presentation remain |
| Headless temple composition | `TempleSession` | Partial | Repeated service calls, shared payment/pool updates, and pool/share state are covered by `TempleSessionTests` |
| Heal menu and prompts | `ShopTempleScreen`, `ShopScreenSession` | Partial | `temple.pas:36-79, 355-409`; `ShopScreenSessionTempleTests`. `temple.HealMenu` is Partial in the mapping |
| Temple main menu | `ShopScreenSession.ForTemple`, `MonoGameShop.StartTemple` | Partial | `temple.pas:411-470`; `ShopScreenSessionTempleTests` |

### Deferred or partial behavior

- `TempleMainMenu`: messages use an intentional minimum pause
  (`ShopScreenSession.MinimumMessageSeconds`).
- `PrimeTemple`: DOS overlay priming has no current .NET equivalent.

The headless prerequisite slice is complete for every source temple command:
payment, repeated-service composition, cure/raise/poison/curse/stone-to-flesh
requests, and shared pool state are owned and tested. Remaining rule gaps are
the broader effect-removal/ability-recalculation prerequisite; remaining
original interaction work is presentation.

## Done

### Implemented behavior

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Blindness cure | `TempleService` | Implemented | `temple.pas:82-98`; effect present/absent cases |
| Raise Dead | `TempleService` | Implemented | `temple.pas:193-258`; tests cover valid raise, Constitution/max-HP loss, and the restricted-elf confirmation/payment no-op |
| Neutralize Poison | `TempleService` | Implemented | `temple.pas:264-291`; poison removal and revival state are tested |
| Stone to Flesh | `TempleService` | Implemented | `temple.pas:330-352`; status, in-play, and HP restoration are tested |
| ECL COMBAT temple route | `ExplorationSession.TempleRequested/BeginTemple/CompleteTemple`, `KrynnGame` | Implemented | `eclvm.pas:920, 937-952, 995-1000`; `ExplorationTempleTests` |

## Notes and source defects

### Scope

This covers `origin source/champions-of-krynn/src/temple.pas`. The service
rules live in `ChampionsOfKrynn.Core/Temple`. The temple menus are in
`ModernGoldBox.Presentation.ShopTempleScreen`, hosted by
`ShopScreenSession.ForTemple`. `MonoGameShop` draws
the frames. The source runs shop and temple under the one `SHOP_TEMPLE` interface
state, with the same money.pas Take/Pool/Share/Appraise menus, View with Sell
and Id, and one treasure-money pool, so the two share one screen session.
Overlay loading is not applicable.

`TempleService.Execute` receives payment and unnecessary-cure decisions from
its caller. This preserves the source ordering without embedding unported
prompt or menu behavior. Payment uses the character's steel value if it covers
the whole fee; otherwise it uses the pool if the pool covers the whole fee.
The two balances are not combined.

The source's RestoreHitPoints behavior adds into a byte before capping at
maximum HP. The C# port preserves that wrap, covered by a synthetic boundary
test. The source also charges for an accepted cure that has no applicable
condition; those calls return `NoEffect` after payment.

### Preserved and labeled source defects

- `HealMenu`, lines 362 and 386: `selectionIndex` goes to `MenuVertical`
  uninitialized, so the first highlight depends on stack contents. The port
  starts on the first service. This is a documented deviation because the
  source value cannot be reproduced.
- `ConfirmCureCost`, lines 74-77: "is cured." is shown for every paid cure,
  including one accepted "anyway" that changes nothing.
- A declined or unaffordable price stays in the message window. The source
  clears the window only after a payment.
- `CureDisease`: Strength is recalculated after the six removal attempts,
  including when an unnecessary cure is accepted. `effhndlr.pas:726-732`
  suppresses disease effects 43/44 while the source lock is set, but the
  general C# callback lifecycle and other removal handlers remain incomplete.
  An unsupported equipped item variant is rejected before payment or removal.
- Heal calls removal without the disease lock. Effects 34, 43 and 44 therefore
  renew and apply their Strength/HP effects before the original node is
  removed; newly appended effects can survive the subsequent first-match
  removals. The simplified damage path honors damage-canceling effect 59 but
  does not dispatch other source damage conditions or combat interruption,
  and other removal callbacks remain incomplete. Intelligence/Wisdom
  recalculations are also unported.
- Item-based Remove Curse unequips the first cursed item and uses the shared
  item-effect removal callback path, followed by all six ability
  recalculations. Unknown item variants fail explicitly; callback-bearing
  handlers outside the implemented effect registry remain unported.
- Appraisal, treasure/menu state, and character-navigation behavior are not
  owned by `TempleService`.

### Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~TempleServiceTests|FullyQualifiedName~TempleSessionTests"
dotnet test tests/ChampionsOfKrynn.Presentation.Tests/ChampionsOfKrynn.Presentation.Tests.csproj --filter "FullyQualifiedName~Temple"
```

Static evidence for the outpost route: in a disposable copy of
`GAME/COK/ECL1.DAX`, entry 17 at `$87AF` decodes as `1C` (CLEAR MONSTERS),
`09 00 01 01 E2 7E` (SAVE 1 to `$7EE2`, zone1 byte `$5C4` = `enterTemple`)
and `24` (COMBAT). Entry 16 at `$8A97` has the same sequence. This is a static
match only; the original runtime has not been traced.

No reference-game comparison has been performed; this slice is not **Verified**.
