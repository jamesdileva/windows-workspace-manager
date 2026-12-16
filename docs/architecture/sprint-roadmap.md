# Sprint Roadmap — Windows Workspace Manager

**Workflow for every sprint:** Plan + scope → Implement → Test + verify →
Commit + push (see `AGENTS.md`). A sprint starts by filling in its scope and
exit criteria here; it ends only when they are verified and logged in
`WORKLOG.md`.

Stack for all sprints: **C# / .NET 10 / WinUI 3**, tray daemon, CsWin32,
single-file self-contained `.exe` per release (ADRs 0001–0002).

---

## Sprint 0 — Bootstrap (docs, repo, decisions) ✅ Done 2026-12-15

**Scope:** architecture suite, `README`/`AGENTS`/`WORKLOG`, hygiene files,
public GitHub repo. No code.

**Exit criteria:**
- [x] Architecture suite + this roadmap committed and pushed
- [x] Public repo `jamesdileva/windows-workspace-manager` exists with MIT license
- [x] Stack/packaging/license decisions recorded as ADRs

## Sprint 1 — Core daemon & pinning MVP → first `.exe` ✅ Done 2026-12-15 (v0.1.0)

**Goal:** A tray app you can actually run: pin any window, ghost any pinned
window. Ship the first single-file exe.

**Scope refinements (set at sprint planning):**
- WinUI 3 shell is a *tray daemon*: no main window shown at startup; a hidden
  Settings window hosts `RegisterHotKey` + shows pinned-window state.
  Tray via WinForms `NotifyIcon` (inside the WinUI process); single-instance
  mutex; local file log under `%AppData%\WindowsWorkspaceManager\logs\`.
- Packaging properties live in the app `.csproj`
  (`WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`,
  `PublishTrimmed=false`) — required for a runnable single-file exe with
  Windows App SDK 2.7 (verified with a template probe app).
- Win10 pin-indicator fallback: click-through overlay window synced on
  `LOCATIONCHANGE`; native `DWMWA_BORDER_COLOR` is the primary path (Win11).

**In scope:**
- Solution + WinUI 3 shell: tray icon/menu, Settings stub, `app.manifest`
  (`PerMonitorV2`), exit cleanly unhooks everything
- CsWin32 `NativeMethods.txt`; `WindowTracker` via `SetWinEventHook`
- `RegisterHotKey`: `Ctrl+Alt+T` pin toggle — `HWND_TOPMOST` +
  `DWMWA_BORDER_COLOR` highlight (Win10 overlay fallback), topmost-war
  re-assert; `Ctrl+Alt+G` Ghost (layered, `WS_EX_TRANSPARENT`, ~50% opacity)
- `dotnet publish` single-file self-contained exe; CI build+test on Windows
- Unit tests for border-compensation math + hotkey parsing

**Out of scope:** Focus Mode, workspaces, roll-up/peeks, run-at-logon.

**Exit criteria:** (evidence in `WORKLOG.md` Sprint 1 entry)
- [x] `Ctrl+Alt+T/G` work on VS Code, Explorer, Windows Terminal, Notepad (manual matrix; Chrome not installed on the test machine — row pending)
- [x] Pinned window stays topmost; unpin restores border/default Z-order (screenshot-verified: amber RGB(255,176,0) perimeter while pinned, gone after unpin)
- [x] Ghost clicks pass through to the window behind (two overlapping windows test)
- [x] Idle RAM + exe size measured: ~154 MB working set / ~87 MB private idle; exe 338,809,548 bytes. ADR-0001 gate evaluated — proceed with .NET/WinUI 3; size/RAM optimisation is backlog
- [x] Single-file exe published as GitHub Release v0.1.0, smoke-run from clean `%AppData%` profile
- [x] `dotnet test` green locally (22 tests) and in CI

## Sprint 2 — Focus Mode dimming ✅ Done 2026-12-16 (v0.2.0)

**Goal:** Dim everything except what you're working on — monitor-level first,
spotlight second.

**Scope refinements (set at sprint planning):**
- Both scopes ship: **Spotlight** (single virtual-screen overlay placed
  directly behind the active window's root owner — no geometry chasing) and
  **Per-monitor** (one overlay per inactive monitor). Default: Spotlight.
- Logic split: pure decisions in Core (`MonitorQueries`, `FocusGeometry`,
  `ForegroundClassifier` — unit-tested); overlay windows + ~120ms fades in
  the App (`FocusController`). Shell/own windows suspend dimming.
- Toggle: `Ctrl+Alt+F`, tray menu check-item, Settings buttons + opacity
  steppers (20–80%, in-memory for Sprint 2; persisted settings land Sprint 3).
  Stepper buttons replace the planned slider: `RangeBase` assignment from the
  embedded PRI throws in unpackaged single-file mode (found live, see WORKLOG).

**In scope:**
- Click-through layered overlays (`WS_EX_TRANSPARENT|WS_EX_LAYERED|WS_EX_NOACTIVATE`)
- `EVENT_SYSTEM_FOREGROUND` switching with ~120ms fade; `GA_ROOTOWNER`
  tracking so popups/menus stay lit; Start Menu/Alt-Tab/taskbar suspension
- Settings: opacity, scope (per-monitor vs spotlight), toggle hotkey

**Out of scope:** Workspaces, tabs.

**Exit criteria:** (evidence in `WORKLOG.md` Sprint 2 entry)
- [x] Dim follows foreground (spotlight re-seats directly below each new active window — enum z-order adjacency verified both switches; per-monitor selection logic unit-tested, single-monitor machine here)
- [x] Popups/dialogs never dimmed (owned-popup z-order + root-owner sandwich verified live)
- [x] Start Menu/Alt-Tab usable & un-dimmed (Search/Start host foreground suspends dimming — `CoreWindow` exclusion, verified via Win-key test; Alt-Tab island class also excluded in classifier tests)
- [x] No click interception (click through spotlight overlay activates window behind ✅)
- [x] Manual matrix rows for popups + shell UI ticked in `WORKLOG.md`; 45 unit tests + CI green

## Sprint 3 — One-click Workspaces ✅ Done 2026-12-16 (v0.3.0)

**Goal:** Capture/restore full window layouts across monitors and DPI scales.

**Scope refinements (set at sprint planning):**
- Also lands persisted **settings.json** (Sprint 2 follow-up): focus
  scope/opacity + reuse-existing toggle survive restarts; corrupt files fall
  back to defaults with a `.bak` backup (docs/architecture/04).
- `profiles.json` is an envelope `{ schemaVersion, workspaces: [...] }`
  wrapping the per-workspace shape in `04`.
- Restore waits for launched windows via tracker `EVENT_OBJECT_CREATE`
  (8s timeout), places with border compensation + double-`SetWindowPos`
  on cross-monitor moves; one summary warning for failed placements.

**In scope:**
- Capture: enumerate windows (exe path, title regex, monitor, visual bounds
  with border compensation) → `profiles.json` (`schemaVersion: 1`, `04`)
- Restore: reuse-vs-fresh toggle, launch + wait-for-HWND (5–8s timeout),
  double-`SetWindowPos` DPI handling, UWP/Electron matching, graceful UIPI
  failures with one summary warning
- Tray quick-launch list + `Ctrl+Alt+1..9` restore + capture hotkey

**Out of scope:** `closeUnlistedWindows` default-on behaviour (stays opt-in),
cloud sync, tabs.

**Exit criteria:** (evidence in `WORKLOG.md` Sprint 3 entry)
- [x] Layout restores flush on single monitor (extended-frame bounds exact ±0px); mixed-DPI dual-monitor row pending hardware (double-`SetWindowPos` implemented, logic covered by border-compensation tests)
- [x] Electron (VS Code ×5 windows matched/placed live), UWP (matcher unit-tested incl. ApplicationFrameHost title matching; live UWP launch row pending), elevated row pending manual UAC test — per `08` R1–R5
- [x] Profile/settings round-trip + corrupt fallback (`.bak` + defaults) unit- and live-tested; relaunch of a closed app places it flush (1 newly launched)
- [x] No unrelated windows closed/moved on restore (default settings, unrelated window untouched bit-exact)

## Sprint 4 (V2) — Universal App Tabs ✅ Done 2026-12-16 (v0.4.0)

**Goal:** Group arbitrary apps under one virtual tab bar. No `SetParent`
(ADR-0003).

**Scope refinements (set at sprint planning):**
- Virtual tab bar (ADR-0003): slim bar glued above the active member,
  inactive members hidden with `ShowWindow(SW_HIDE)` — never reparented.
- Triggers: `Ctrl+Alt+Shift+T` groups the foreground window with the
  previously focused external window; modifier-drag (`Ctrl`/`Alt` held
  while dragging a window onto another) groups on drop (debounced
  location-change detection, no idle polling). `Ctrl+Alt+Shift+G` ungroups.
- Bar is interactive (click tab to switch, ✕ to ungroup one member);
  moves/resizes of the active member reposition it via tracker events.

**In scope:**
- Modifier-drag (`Ctrl`/`Alt`) group detection; floating bar synced to the
  active window's bounds via `LOCATIONCHANGE`
- Hide/minimise inactive group windows; synchronise move/resize across group

**Exit criteria:** (set at sprint planning; evidence in `WORKLOG.md` Sprint 4)
- [x] Group/switch/ungroup works live (hotkey + UIA tab click + ✕/hotkey ungroup); inactive members hidden, never reparented
- [x] Modifier-drag grouping works live (topmost-at-drop target selection); bar glued above active member and follows its moves
- [x] Electron window as group member verified (VS Code grouped via drag evaluation); standard-frame apps verified; UWP/multi-monitor-DPI rows pending Sprint 5 audit (grouping is HWND-generic, no `SetParent` anywhere)

## Sprint 5 — Polish Pass + Audit (final sprint, before v1.0) ✅ Done 2026-12-16 (v1.0.0)

**Plan:** systematic code audit (handle/delegate lifetimes, hook cleanup,
thread affinity, error paths) with fixes landed same-sprint; package-size
experiments (single-file compression, WASDK package surface); full live
regression matrix on the final build incl. previously pending rows
(Firefox as browser row, elevated-target UIPI via Task Manager, UWP via
Calculator); UX polish (first-run tray balloon, README screenshots);
docs audit; ship **v1.0.0**.

**Goal:** Hardening sweep over everything shipped in Sprints 1–4 — no new
features. (Requested by owner 2026-12-16; runs last, after Sprint 4.)

**In scope (draft, refined at sprint planning):**
- Full manual matrix re-run (docs/architecture/07): multi-monitor/mixed-DPI,
  Chrome, elevated/UIPI, UWP, Electron — including rows still pending
- Code audit: Win32 handle/delegate lifetimes, hook cleanup paths, thread
  affinity of every service, error paths (hotkey conflicts, corrupt config)
- Performance/size pass: exe size (WASDK package surface), idle RAM;
  ReadyToRun/trimming experiments behind the matrix
- UX polish: first-run experience, Settings completeness (persisted
  hotkey rebinding if small), tray menu clarity, README screenshots/GIF
- Docs audit: architecture suite vs reality, CHANGELOG, versioning → v1.0.0

**Exit criteria:** (evidence + audit summary in `WORKLOG.md` Sprint 5 entry)
- [x] Written audit summary in WORKLOG: every finding fixed same-sprint or explicitly deferred with rationale
- [x] Full regression matrix re-run live on the final build (pin/ghost, Firefox, focus, workspace incl. UWP Calculator relaunch, tabs, TaskMgr UIPI restore-place)
- [x] Exe size reduced 339 MB → ~109 MB (compression + WASDK sub-packages), smoke-verified
- [x] Docs audit applied (README version/screenshots, 02/05/06 architecture updates, CHANGELOG 1.0.0)
- [x] Shipped as v1.0.0 (single-file exe, CI green)

## Sprint 6 — Help & Onboarding (usability) ✅ Done 2026-12-16 (v1.1.0)

**Goal:** Make every feature and hotkey discoverable without external docs.

**Scope refinements (owner-directed):**
- A dedicated **Help & Hotkeys window** (quick start, hotkey table,
  per-feature sections, tips, troubleshooting) — reopenable any time via
  the Settings **ⓘ Help & Hotkeys** button and the tray menu (owner:
  "repeatable if possible").
- **First-run welcome:** Help auto-opens once on first launch
  (`HasSeenWelcome` in settings.json), then never auto-opens again;
  the button/tray entry remains the permanent way back.
- Settings polish: pinned-list empty-state hint.

## Sprint 7 — Run-at-Logon Toggle ✅ Done 2026-12-16 (v1.2.0)

**Goal:** Optional "start with Windows" — tray daemon ready at sign-in.

**Scope refinements (set at sprint planning):**
- Mechanism: **Startup-folder shortcut** (`%APPDATA%\...\Startup\
  WindowsWorkspaceManager.lnk`, via `WScript.Shell`) created/removed only
  when the user toggles — user-writable by design, visible in Task
  Manager → Startup apps, no registry writes, no elevation. (Scheduled
  tasks were tried first: `schtasks /Create` returns Access Denied for
  standard users on the test machine — root task-folder ACLs.)
- Persisted as `startWithWindows` in settings.json; on each launch the
  registration is reconciled against the current exe path (a moved
  portable exe re-registers instead of silently pointing nowhere).

## Sprint 8 — Roll-Up + Peek ✅ Done 2026-12-16 (v1.3.0) — then paused (owner-directed)

**Goal:** Collapse a window to just its title bar ("window shade");
hover-peek to temporarily expand it.

**Scope refinements (set at sprint planning):**
- `Ctrl+Alt+R` toggles roll-up on the focused window: resize to DPI-scaled
  title-bar height via the existing border-compensated mover; original
  rect remembered (and kept in sync if the rolled window is dragged).
  Maximized windows are restored to normal first; minimized windows are
  skipped.
- **Peek:** while ≥1 window is rolled, a 100ms cursor check expands the
  rolled window under the pointer and re-collapses on leave. This is the
  one deliberate, gated exception to "no polling" — there is no WinEvent
  for hover, and the timer only runs while rolled windows exist.
- After this sprint the project **pauses** (owner-directed).

---

## Future / backlog (unscheduled)

- Optional elevation helper for moving admin windows
- Code signing / MSIX artefact if download friction warrants it
- Auto-update (only via new ADR)
