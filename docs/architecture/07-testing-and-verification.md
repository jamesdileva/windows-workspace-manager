# 07 — Testing & Verification

Win32 window behaviour cannot be fully unit-tested — so the sprint gate is
**automated tests + the manual matrix below**. Neither alone is sufficient.

## Sprint loop gate (from `AGENTS.md`)

Plan+scope → Implement → **Test+verify** → Commit+push.
A sprint item is done only when its roadmap exit criteria have evidence:
command output and/or matrix rows ticked in `WORKLOG.md`.

## Automated (must stay green in CI)

| Layer | What it covers |
|---|---|
| Unit tests (`tests/*.Core.Tests`, xUnit) | Border-compensation math, bounds↔percent/monitor mapping, profile/settings (de)serialisation + `schemaVersion` migrations on golden JSON, window-matching (process name + title regex) logic, hotkey-chord parsing |
| Build warnings-as-errors + `.editorconfig` | Treats drift as failure |
| CI (GitHub Actions, `windows-latest`) | `dotnet build -c Release` + `dotnet test` on push/PR |

Pure logic is extracted into `.Core` precisely so it is testable headlessly
(see `02`). Anything touching a real `HWND` is *not* unit-tested — it goes to
the manual matrix.

## Manual verification matrix (run per sprint, record results)

Hardware/OS dimensions to cover across sprints (tick what was actually run;
never claim unrun rows):

- [ ] Windows 11 single monitor, 100% scaling
- [ ] Windows 11 dual monitor, mixed DPI (e.g. 100% 1080p + 150% 4K)
- [ ] Windows 10 22H2 (border-colour fallback path)
- [ ] Electron apps: VS Code, Chrome (existing-instance delegation)
- [ ] UWP/Store apps: Calculator, Windows Terminal, Settings (`ApplicationFrameHost`)
- [ ] Elevated window (Admin Terminal): move fails gracefully, rest still work
- [ ] Popup/dialog flow: VS Code/Chrome dropdowns & save dialogs stay un-dimmed
- [ ] Start Menu / Alt-Tab / taskbar while Focus Mode is on
- [ ] Fullscreen-exclusive app present (topmost-war behaviour)
- [ ] Reboot/logoff → relaunch: hooks re-register, no orphan overlays

## Per-feature acceptance (examples)

- **Pinning:** `Ctrl+Alt+T` highlights + pins; survives focus loss; unpin
  restores default border; pinned window regains topmost after another
  topmost app activates.
- **Ghost:** `Ctrl+Alt+G` → ~50% opacity, clicks pass through to app behind.
- **Focus:** switching foreground fades dim within ~120ms; popups lit; Start
  Menu usable and un-dimmed.
- **Workspace restore:** windows land flush (zero gaps) edge-to-edge on the
  correct monitors at mixed DPI; already-running apps are reused (default)
  instead of duplicated; missing apps launch and get placed within timeout.
