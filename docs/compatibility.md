# Game compatibility contract

The first supported target is the Steam build installed and inspected on 2026-08-23. The client must fail closed on an unknown build: it may connect for diagnostics, but it must not patch research or submit checks until the local contract passes.

## Supported build

| Property | Expected value |
|---|---|
| Game version | `1.0.02.48225` |
| Steam AppID | `352720` |
| Steam build ID | `16850856` |
| Depot / manifest | `352721` / `8075038928788057442` |
| Unity executable version | `2019.4.31.12409535` |
| Runtime | Unity Mono |
| Architecture | Windows x64 (`PE32+`, machine `0x8664`) |
| Game JSON ABI | Newtonsoft.Json `12.0.301` (`12.0.0.0`) |
| Loader installation | BepInEx `5.4.23.5` Windows x64; first-launch smoke test passed |

The installed loader came from the official `BepInEx_win_x64_5.4.23.5.zip` release asset. Its archive SHA-256 is `82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4`; the installed `BepInEx.dll` reports file version `5.4.23.5` and SHA-256 `8255B28902886085C578B9E427D3073C97002DB85176D2090CDEDA90EF14CE70`.

The 2026-08-23 smoke run passed with the unmodified release proxy and configuration. `LogOutput.log` reported the expected Unity and CLR versions, `Preloader finished`, `Chainloader started`, `0 plugins to load`, and `Chainloader startup complete`, with no loader warnings or errors.

A later live plugin startup passed with `1 plugin to load`, `Loading [The Universim Archipelago 0.1.0]`, the exact game fingerprint, `contract compatible`, and `Chainloader startup complete`. The client keeps the patched Newtonsoft.Json 13 development dependency but emits only calls present in the game's Newtonsoft.Json 12 ABI; a Mono.Cecil contract test compares every emitted client call against the installed game assembly.

### Steam environment troubleshooting

If BepInEx creates no folders or log even though the local `winhttp.dll` is loaded, restart Steam before changing loader files. During investigation, a Steam process started on 2026-08-19 was found to carry stale `DOORSTOP_DISABLE=TRUE` and `DOORSTOP_INITIALIZED=TRUE` environment variables; every game it launched inherited them. An official verbose UnityDoorstop build confirmed both early-exit branches. A clean Steam restart removed both variables and the untouched BepInEx release then passed immediately.

The machine-readable assembly hashes are in [`contracts/the-universim-1.0.02.48225.json`](../contracts/the-universim-1.0.02.48225.json). They were computed from the installed game and deliberately exclude all game binaries from this repository.

Run the read-only check with:

```powershell
pwsh -File tools/verify_game_contract.ps1 `
  -ManagedPath $env:UNIVERSIM_MANAGED_DIR
```

The command exits non-zero when an expected assembly is missing or changed. Executable hook-symbol validation is added with the plugin scaffold; this first contract pins the byte-identical evidence set used for the hook map.

## Stable prototype identifiers

The prototype uses the inherited Unity `Object.name` on `Game.Configs.PerkConfig`, persisted by the game as `Perk._perkConfigName`:

| Purpose | Exact identifier |
|---|---|
| Prototype location | `Primitive Tools` |
| Prototype capability item | `Recreation` |

The second name means “Recreation Knowledge” in Archipelago-facing text. Receiving it permits research; it never completes the research automatically.

## Compatibility policy

- Hash mismatch or missing hook: enter unsupported-build mode and do not mutate game state.
- A new game patch requires a new contract, a renewed hook review, and load/save/reconnect regression tests.
- No game DLL, asset bundle, save, or other copyrighted game data may be committed.
- BepInEx and third-party dependencies are distributed by reference or package tooling, not vendored without an explicit license review.
