# 08 — Risks & Mitigations

Every item below comes from the blueprint's pitfall analysis. If a bug smells
like one of these, read this file before adding sleeps/retries.

| # | Risk | Impact | Mitigation (where) |
|---|---|---|---|
| R1 | Electron apps delegate to existing process; launcher PID exits instantly | Restore spawns duplicates or never places windows | Match by process name + title regex; optional `--new-window`/`--profile-directory` args (`03` rule 4) |
| R2 | UWP apps hosted in `ApplicationFrameHost.exe`, PID differs from core | Window not found / wrong HWND | Detect frame host, use `CoreWindow` child; launch via URI/AppUserModelID (`IApplicationActivationManager`) |
| R3 | UIPI: elevated windows reject `SetWindowPos` (`ACCESS_DENIED`) | Move silently does nothing | Catch, one subtle warning per restore, continue; optional "run as admin" helper is a later, explicit opt-in |
| R4 | Mixed-DPI multi-monitor rescales windows mid-move | Wrong size/position after restore | `PerMonitorV2` manifest + double `SetWindowPos` across monitors (`03` rule 2) |
| R5 | ~7px invisible resize borders cause gaps | Layouts look broken/flush-fail | Extended-frame-bounds delta compensation on every placement (`03` rule 1) |
| R6 | Topmost wars (Task Manager, games, dialogs re-assert) | Pinned window sinks | Event-driven re-assert from tracked pinned set (`03` rule 6) |
| R7 | Owned popups render behind dim overlay | Menus/dialogs invisible in Focus Mode | Dim behind `GA_ROOTOWNER`; exclude `Shell_TrayWnd`/Alt-Tab (`05`) |
| R8 | `SetParent` reparenting breaks focus/DPI/hit-testing (Chrome/Electron/UWP/Office) | V2 tabs corrupt host apps | Virtual tab bar, no reparenting — ADR-0003 |
| R9 | WinUI 3 idle RAM/size far above Rust/Tauri (~10–15MB) | "Lightweight" promise missed | Measure at Sprint 1 gate (see `01`); revisit ADR-0001 before Sprint 2 if unacceptable; ReadyToRun/trim experiments only behind manual matrix |
| R10 | Single-file unsigned exe triggers SmartScreen | Users/distrust at download | Publish SHA-256 per release; signing decision post-MVP (`06`) |
| R11 | Hotkey collisions (`RegisterHotKey` fails silently) | Feature appears dead | Detect failure, surface in Settings, suggest rebind (`05`) |
| R12 | `HWND` dies between hook event and use | Crashes/handled-to-quickly races | `IsWindow` validation + evict on `EVENT_OBJECT_DESTROY` (`03`) |

## Open questions to resolve in-flight

- Run-at-logon mechanism + update-check policy (Sprint 3+; no auto-update
  before v1.0 without an explicit ADR).
- Whether "close unlisted windows" ever defaults on (currently: never).
- Secondary exe artefact (MSIX/framework-dependent) — only if size/install
  feedback demands it (`06`).
