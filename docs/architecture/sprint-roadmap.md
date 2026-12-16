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

## Sprint 3 — One-click Workspaces

**Goal:** Capture/restore full window layouts across monitors and DPI scales.

**In scope:**
- Capture: enumerate windows (exe path, title regex, monitor, visual bounds
  with border compensation) → `profiles.json` (`schemaVersion: 1`, `04`)
- Restore: reuse-vs-fresh toggle, launch + wait-for-HWND (5–8s timeout),
  double-`SetWindowPos` DPI handling, UWP/Electron matching, graceful UIPI
  failures with one summary warning
- Tray quick-launch list + `Ctrl+Alt+1..9` restore + capture hotkey

**Out of scope:** `closeUnlistedWindows` default-on behaviour (stays opt-in),
cloud sync, tabs.

**Exit criteria:**
- [ ] Layout restores flush (zero gaps) on single + mixed-DPI dual monitor
- [ ] Electron/UWP/elevated cases behave per `08` (R1–R5) — matrix ticked
- [ ] Profile round-trips through migrations tests; corrupted-file fallback works
- [ ] No unrelated windows closed on restore (default settings)

## Sprint 4 (V2) — Universal App Tabs

**Goal:** Group arbitrary apps under one virtual tab bar. No `SetParent`
(ADR-0003).

**In scope:**
- Modifier-drag (`Ctrl`/`Alt`) group detection; floating bar synced to the
  active window's bounds via `LOCATIONCHANGE`
- Hide/minimise inactive group windows; synchronise move/resize across group

**Exit criteria:** TBD at sprint planning — must include Chrome/Electron/UWP
grouping without focus/DPI breakage, or the feature is cut to "nice-to-have".

---

## Future / backlog (unscheduled)

- Roll-up (window shade) + quick-peek thumbnails for pinned windows
- Run-at-logon toggle; optional elevation helper for moving admin windows
- Code signing / MSIX artefact if download friction warrants it
- Auto-update (only via new ADR)
