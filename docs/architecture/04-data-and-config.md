# 04 — Data & Configuration

## Storage

All user state lives in **`%AppData%\WindowsWorkspaceManager\`**:

```
%AppData%\WindowsWorkspaceManager\
  profiles.json     # named workspaces (Sprint 3)
  settings.json     # hotkeys, toggles, dim opacity, reuse-vs-fresh, …
  logs\             # rolling local log (never uploaded)
```

Nothing user-specific is ever committed to the repo (enforced by `.gitignore`).
The app must create the folder on first run and work read-only-degraded
(defaults in memory) if `%AppData%` is unavailable.

## Workspace profile schema (v1 target)

Evolved from the blueprint §6 example, with `schemaVersion` from day one:

```json
{
  "schemaVersion": 1,
  "workspaceName": "Coding & Docs",
  "hotkey": "Ctrl+Alt+1",
  "closeUnlistedWindows": false,
  "windows": [
    {
      "appName": "Visual Studio Code",
      "executablePath": "C:\\Users\\Dev\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe",
      "launchArgs": "--new-window",
      "titleMatchRegex": ".*Visual Studio Code.*",
      "monitorId": "\\\\.\\DISPLAY1",
      "bounds": { "x": 0, "y": 0, "width": 1280, "height": 1400 },
      "isPinned": false
    }
  ]
}
```

Rules:

- `bounds` are **visual** bounds (`DWMWA_EXTENDED_FRAME_BOUNDS`), stored raw
  plus the monitor id so layouts map proportionally if resolution/DPI changes.
  Restore re-applies border compensation + double-`SetWindowPos` DPI dance
  (see `03`).
- `titleMatchRegex` + process name are the matching identity (see `03` rule 4).
- `closeUnlistedWindows` defaults `false` — restoring a workspace must never
  close the user's unrelated windows by surprise.

## Settings (v1 target)

Global hotkeys, pin border colour, ghost opacity, dim opacity + fade duration
(~120ms), focus-mode scope (per-monitor vs spotlight), *reuse existing
windows* vs *launch fresh* on restore, run-at-logon toggle (later sprint).

## Versioning & migration

- `schemaVersion` on every persisted file. Unknown/newer fields are tolerated
  on load (forward-compatible); missing fields take defaults.
- Migrations are pure `v(n) → v(n+1)` transforms in `Config/`, unit-tested with
  golden JSON fixtures. A failed migration falls back to defaults after
  backing up the original file as `*.bak` beside it — never silently wipe.
- Writes are atomic: write temp file in same folder, then replace.
