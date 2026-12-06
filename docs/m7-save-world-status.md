# M7 World/Save Compatibility Status

## Scope

M7 connects original-format world state to the active native session:

- `SAVGAMx.DAT` load restores Zone 0/1/2 bytes, source map metadata, wall
  slots, interface state, party, and clock;
- a `CampSession` owns one `KrynnWorldState`;
- every exploration ECL session uses the same `GbvmMemory`, so zone mutations
  persist across script loads;
- map movement/facing and ECL writes synchronize back into world state;
- saves with active world state write original DAT plus
  `CHRDAT{slot}{n}.SAV/STF/SFX`.
- ECL `DAMAGE` applies to the shared party used by save state.
- ECL `ROB` updates the same party money and inventory before persistence.
- ECL `TREASURE` retains source money and random/fixed item state.

## Source evidence

- `saveload.pas:625-713` defines original load order and restoration;
- `saveload.pas:759-818` defines original DAT/character write order and
  `CHRDAT{slot}{n}` naming;
- `saveload.pas:793-798` updates game-delay/picture/current-disk words before
  writing Zone 0/1/2;
- `types.pas:475-481` maps clock words at save-zone byte offsets.

## Behavior covered

Focused synthetic tests cover:

- exact zone byte round-trip through `GbvmMemory`;
- sharing one memory object across ECL sessions;
- legacy reader attachment of world zones and map/wall metadata;
- original DAT + companion save writing;
- reload of the written save;
- overwrite conflict and protected-directory refusal;
- automatic `PartySaveService` routing to original format when world state is
  active.
- ECL DAMAGE whole-party, current, random, save, and no-attacker branches.
- ECL ROB retained-fraction money and weight-adjusted item removal branches.
- ECL TREASURE seven-money, fixed-block, and `$80+n` random-item branches.

All fixtures are synthetic; no decoded original save or character payload is
stored in the repository.

## Remaining

The bytes outside currently named fields remain opaque and preserved:

- semantic interpretation of full Zone 0/1/2 register sets;
- production GEO/ECL/map/resource restoration from saved IDs;
- original standalone-file deletion policy;
- ECL damage presentation/defeat messaging and broader callback families;
- treasure item naming, production ITEM block loading, and loot handoff;
- equipped-item effect callbacks for stolen equipment;
- crash-atomic multi-file durability beyond staged rollback;
- original-runtime acceptance and version/migration behavior.

No M7 status should be called **Verified** until a disposable original save is
loaded, advanced through movement/ECL/combat/camp, saved, reloaded, and compared
as normalized state.
