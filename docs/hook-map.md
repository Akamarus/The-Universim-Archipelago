# Runtime hook map

This map is based on static inspection of `Assembly-CSharp.dll` from The Universim `1.0.02.48225`. Every patch must resolve its target before gameplay integration is enabled. Missing or ambiguous targets are fatal compatibility failures.

## Prototype hooks

| Concern | Target and timing | Required invariant | Fallback / failure behavior |
|---|---|---|---|
| Location completion | `Assembly-CSharp.dll` → `Game.Research.ResearchController.CompletePerk(Game.Research.Perk, bool)` postfix | Emit only after `completedPerk.Completed == true` and `completedPerk.Config.name == "Primitive Tools"`. Wake reconciliation; never send directly from the patch. | Reconcile `ResearchController.Perks` by `Perk.Completed` and `Perk.Config.name` after load/reconnect and every two seconds while a world is active. If any accessor is missing, integration stays disabled. |
| Vanilla + AP eligibility | `Assembly-CSharp.dll` → `Game.Research.Perk.get_Enabled()` postfix | Preserve every vanilla `false`. Only after an exact save/server binding is active, change Recreation's vanilla `true` to `false` unless that bound AP world owns Recreation Knowledge. Never change `false` to `true`. | A queue-level safeguard below prevents bypass. No bound AP world preserves vanilla behavior exactly. |
| Queue bypass safeguard | `Assembly-CSharp.dll` → `Game.Research.ResearchController.AddPerkToQueue(Game.Research.Perk, bool)` prefix | Only for an exactly bound AP world, refuse Recreation before resource consumption, queue mutation, or events when capability is absent. All other perks and all unbound worlds continue unmodified. | Deny and display/log a concise reason. This is mandatory because `AddPerkToQueue` does not call `Perk.Enabled`. |
| UI refresh | Direct adapter call to `Game.UI.ResearchScreenPerkItem.UpdatePerkState()` on Recreation’s `perkUIItem`, on Unity main thread | Refresh only after authoritative item state changes. A missing/not-yet-built item is normal. | `ResearchScreen.Show()` already refreshes all visible perks; defer until the screen exists. Do not patch rendering as a source of truth. |
| World ready | `Assembly-CSharp.dll` → `Game.Services.GameInfo.InitAndRun()` postfix | Proceed only when game status is `RUNNING`, global `ResearchController` exists, a planet actor exists, and UI services exist. Increment the world epoch before starting reconciliation. | Main-thread poll observes `RUNNING` plus a changed controller identity and performs the same transition. |
| World teardown before replacement | `Assembly-CSharp.dll` → private `Game.Planet.PlanetInfo.ClearStatics()` prefix | Cancel the current epoch before research/game singletons are released. | Controller-identity polling invalidates stale work. |
| Exit-to-menu teardown | `Assembly-CSharp.dll` → `Game.Planet.PlanetInfo.OnDisable()` prefix | Cancel the current epoch and detach game callbacks idempotently. | Scene transition/controller-identity polling performs the same cancellation. |

## Why eligibility needs two hooks

The research UI and automatic selection consult `Perk.Enabled`, but `ResearchController.AddPerkToQueue` mutates the queue directly and does not revalidate that property. Patching only the UI would therefore be bypassable. The getter postfix keeps every normal game rule authoritative, while the queue prefix is a narrow final guard.

## Save/world identity seam — candidate pending runtime proof

No native stable save/world GUID was found. Planet filenames and data hashes change on save, and a randomization seed is not unique enough for cross-world safety.

The candidate extension point is the main `.tu` save envelope:

- Read identity around `Game.Services.Saves.SaveSystem.LoadGame(string, string, out SavedGameTuBinaryEntry<GameStateGlobal>, out SavedGameTuBinaryEntry<GameStatePlanet>, out SavedGamePlanetManifestEntry, out ISaveObject, out List<ISaveObject>, out uint)`.
- After `Game.Services.Saves.SaveSystem.SaveGame(SaveGameTrigger, string, string, out string, GameInfo, PlanetInfo, Texture2D, bool, string)` has closed its envelope, reopen the named main archive and write a dedicated `archipelago.json` entry containing a random world GUID and schema version.
- Carry the active GUID forward on every save because vanilla recreates the envelope and drops unknown entries.
- Treat a legacy save without metadata as unbound until the player explicitly binds it; persist the new GUID on its next save.

Vanilla reads known entry names and ignores unknown entries in static inspection, but this seam is **not approved for production yet**. A disposable-save test must prove vanilla load, mod load, repeated save, backup/restore, and corrupt/missing metadata behavior. Until that gate passes, world-scoped offline queues and location submissions remain disabled.

Automated archive tests and a disposable copy of a real local `.tu` save have proved GUID round-trip, repeated replacement without duplicate metadata, fail-closed corrupt/missing handling, and byte-for-byte preservation of all seven vanilla entries. The in-game disposable load/save portion of the gate remains pending; the Windows capture helper could not inspect The Universim's window, so no blind UI input was attempted.

## Patch safety rules

- Harmony patches contain no network I/O, disk I/O, or long-running work.
- Patch callbacks only capture immutable facts and wake the coordinator.
- All Unity/game access occurs on the main thread.
- Every async operation carries a world epoch and discards results after teardown or world replacement.
- Reconciliation is authoritative and idempotent; events are wake-up hints, not the source of truth.
