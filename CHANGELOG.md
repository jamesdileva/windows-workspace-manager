# Changelog

All notable changes to Windows Workspace Manager are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed
- Roll-up could never unroll in apps that enforce a minimum window height
  (File Explorer clamps the 34px roll target to ~236px, VS Code/Electron
  to ~271px): the clamp was misread as a manual resize and the rolled
  state was forgotten, so `Ctrl+Alt+R` kept re-rolling. The actual
  post-roll height is now remembered, and peek expansions are flagged
  before placement so they can't be misread either.
- `Ctrl+Alt+R` was missing from the Help & Hotkeys table (and had no
  Roll-up & Peek section) and from the Settings hotkey hints — the
  Settings Roll/unroll button and hotkey themselves always worked.
- Firefox/Gecko settles *asynchronously* after a roll (653px → ~121px a
  beat after placement, its chrome minimum): that settle was likewise
  misread as a manual resize, so the next press re-rolled from the
  clamped height and overwrote the remembered original — unrolling
  afterwards restored the ~121px clamp instead of the real size. Any
  settled height at/below the original now keeps the rolled state (and
  is learned as the actual rolled height); only manual growth *past*
  the original height counts as an explicit unroll.

### Planned
- Paused after v1.3.0 (owner-directed). Backlog: code signing,
  command-line capture for relaunch fidelity, elevation helper, MSIX,
  auto-update (see sprint-roadmap.md).

## [1.3.0] - 2026-12-16

Roll-Up + Peek (Sprint 8), then paused.

### Added
- `Ctrl+Alt+R` roll-up: collapses the focused window to its title bar
  (DPI-scaled), remembering its full rect — dragging a rolled window
  keeps the remembered rect in sync, manual resize counts as unroll,
  maximized windows restore-then-roll, minimized windows are skipped.
- **Peek:** hovering a rolled window's title strip temporarily expands
  it; moving the mouse away re-collapses. (Gated 100ms cursor sampling
  that only runs while a window is rolled — no WinEvent exists for hover.)
- Settings Roll/unroll button; exit restores every rolled window.
  103 unit tests.

## [1.2.0] - 2026-12-16

Run-at-Logon toggle (Sprint 7).

### Added
- **Start with Windows** toggle in Settings: creates a shortcut in the
  per-user Startup folder pointing at the current exe (visible in Task
  Manager → Startup apps). Persisted in settings.json; if the portable
  exe is moved, launch-time reconciliation re-points the shortcut.
  (Scheduled-task registration was tried first — standard users get
  Access Denied on this machine's task-folder ACLs, hence the shortcut.)

## [1.1.0] - 2026-12-16

Help & onboarding (Sprint 6).

### Added
- **Help & Hotkeys** window: quick start, full hotkey table, per-feature
  explanations (pinning/ghost, focus scopes, workspaces, tabs), tips and
  troubleshooting. Shown once on first run (persisted `hasSeenWelcome`);
  reopen any time via Settings → ⓘ Help & Hotkeys or the tray menu.
- Pinned-windows empty-state hint in Settings.

### Fixed
- Settings window height (520 → 660) so the new Help row no longer
  collapses the Pinned/Tabs section.

## [1.0.0] - 2026-12-16

Polish Pass + Audit release (Sprint 5). No new features; hardening,
size reduction, and a full regression re-run over Sprints 1–4.

### Fixed (audit findings)
- Workspace restore: `Process` handle leaked on the fast path; synchronous
  `WaitForInputIdle` could freeze the UI thread (now off-thread);
  `ConfigureAwait(false)` could mutate pin/ghost state off the UI thread
  (now UI-context continuations); overlapping restores could race
  (in-progress guard added).
- Shell/transient windows (taskbar flyouts, Start/Search, desktop) can no
  longer be pinned.
- Restore launch timeouts are now logged.

### Changed
- Exe size 339 MB → ~109 MB: single-file compression + Windows App SDK
  sub-package references (drops unused AI/ML/Widgets/Search/WebView2).
- First run shows a tray balloon explaining the hotkeys.

### Verified
- Live regression: pin/ghost, Firefox, focus spotlight adjacency,
  workspace capture/restore incl. UWP Calculator relaunch, tab
  group/switch/ungroup, Task Manager UIPI restore-place failure.
  Deferred manual rows (explicit): Chrome (not installed), multi-monitor
  mixed-DPI (single-display machine), direct hotkey-on-elevated-window
  (synthetic input is UIPI-blocked; restore path verified instead).

## [0.4.0] - 2026-12-16

Universal App Tabs (virtual tab bar), on top of v0.3.0.

### Added
- Group any windows under a floating tab bar glued above the active window:
  modifier-drag (`Ctrl`/`Alt` held while dragging onto another window),
  `Ctrl+Alt+Shift+T` (group with previously focused window),
  `Ctrl+Alt+Shift+G` (ungroup), click tab to switch, ✕ to ungroup one.
  Inactive members are hidden — never reparented (ADR-0003).
- Bar follows the active member's moves/resizes; groups dissolve cleanly
  when members close. 80 unit tests total.

### Known limitations
- UWP/multi-monitor-DPI grouping rows pending Sprint 5 audit hardware tests.

## [0.3.0] - 2026-12-16

One-click Workspaces plus persisted settings, on top of v0.2.0.

### Added
- Capture/restore workspaces (`profiles.json`, schema v1): enumerate
  windows (exe path, title regex, monitor, visual bounds, pin/ghost state),
  restore with title-evidence matching, Electron `--new-window` hints, UWP
  URI launch targets, event-driven launch wait (8s), border-compensated
  placement with cross-monitor double-`SetWindowPos`, reuse-vs-fresh toggle,
  opt-in close-unlisted (default off).
- Hotkeys `Ctrl+Alt+1..9` restore, `Ctrl+Alt+Shift+S` quick-capture; tray
  workspace quick-launch menu; Settings workspace section.
- Persisted `settings.json` (focus scope/opacity, reuse toggle) with atomic
  writes and corrupt-file recovery (`.bak` backup + defaults).
- 72 unit tests (stores, matcher, launch hints, bounds).

### Known limitations
- Relaunched apps open with default documents (command lines aren't
  captured); minimized windows are skipped at capture.
- Multi-monitor/mixed-DPI and elevated-window rows pending hardware/manual
  verification (see WORKLOG Sprint 3).

## [0.2.0] - 2026-12-16

Focus Mode dimming on top of the v0.1.0 pinning MVP.

### Added
- `Ctrl+Alt+F` Focus Mode: Spotlight scope (virtual-screen click-through
  overlay sandwiched directly behind the active window's root owner) and
  Per-monitor scope (one overlay per inactive monitor), ~120ms fades,
  20–80% dim opacity via Settings steppers, tray check-item.
- Shell suspension: dimming hides while Start/Search/taskbar/Alt-Tab/island
  windows are foreground (`ForegroundClassifier` in Core).
- Core: monitor enumeration (`MonitorQueries`), pure focus geometry/fade
  helpers; 45 unit tests total.

### Known limitations
- Per-monitor live behaviour unverified on multi-monitor hardware (test
  machine has one display; selection logic is unit-tested).
- Focus settings are in-memory only until Sprint 3 config persistence.

## [0.1.0] - 2026-12-15

First runnable build: tray daemon with window pinning and Ghost mode,
shipped as a single-file self-contained `.exe` (GitHub Release).

### Added
- WinUI 3 tray daemon (`src/WindowsWorkspaceManager`): hidden Settings
  window hosting global hotkeys, tray icon/menu, single-instance guard,
  local file logging under `%AppData%\WindowsWorkspaceManager\logs\`.
- `Ctrl+Alt+T` pin/unpin: `HWND_TOPMOST` + Windows 11 native amber border
  tint (`DWMWA_BORDER_COLOR`), click-through overlay fallback, topmost-war
  re-assertion; `Ctrl+Alt+G` Ghost mode (layered, translucent, click-through).
- Core library (`src/WindowsWorkspaceManager.Core`): CsWin32-generated
  bindings, `SetWinEventHook` window tracking (no polling), invisible-border
  compensation math, hotkey chord parsing/registration.
- 22 xUnit tests (border math, hotkey parsing); CI builds/tests x64 on Windows.
- Sprint 0 (earlier): architecture suite, root docs, MIT license, public repo.

### Known limitations
- Elevated (admin) windows can't be pinned (UIPI) — warning shown, others unaffected.
- Native amber border does not render on frameless/custom-titlebar windows
  (e.g. VS Code); pinning itself still works there.
- Exe is ~339 MB and idle RAM ~154 MB working set — optimisation backlog.
