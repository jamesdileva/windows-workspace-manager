# Changelog

All notable changes to Windows Workspace Manager are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Planned
- Sprint 2: Focus Mode dimming.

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
