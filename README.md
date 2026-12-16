# Windows Workspace Manager

> **Status: v1.3.0 shipped** ([GitHub Release](https://github.com/jamesdileva/windows-workspace-manager/releases/tag/v1.3.0)): tray daemon with pinning (`Ctrl+Alt+T`), Ghost mode (`Ctrl+Alt+G`), Focus Mode (`Ctrl+Alt+F`), one-click Workspaces (`Ctrl+Alt+1..9`), Universal App Tabs (virtual tab bar), roll-up/peek (`Ctrl+Alt+R`, hover a rolled window to peek), a first-run **Help & Hotkeys** welcome window (reopenable any time), and an optional **Start with Windows** toggle (Settings). Development paused after v1.3.0 (owner-directed); remaining backlog in [docs/architecture/sprint-roadmap.md](docs/architecture/sprint-roadmap.md) and [WORKLOG.md](WORKLOG.md).

![Settings](docs/images/settings.png)

*Settings: Help button up top, pinning/ghost actions, Focus Mode scope + dim strength, tab grouping, and workspaces.*

![Help & Hotkeys](docs/images/help.png)

*Help & Hotkeys: quick start, the full hotkey table, per-feature explanations, tips, and troubleshooting. Opens once on first run; reopen via Settings → ⓘ Help & Hotkeys or the tray menu.*

![Tab bar](docs/images/tabbar.png)

*Virtual tab bar over grouped windows (no reparenting — each window stays native).*

A lightweight, open-source replacement for the paywalled parts of DisplayFusion, Stardock Groupy, and WindowTop — **no kernel drivers, no fragile registry hacks, no account, no telemetry.**

Run it from the system tray, pin windows so they always stay on top, dim everything except what you're focused on, and jump between one-click workspaces that restore your windows (app, monitor, and exact position) on demand.

## Features (planned, by sprint)

| Sprint | Feature | Status |
|---|---|---|
| 1 | System-tray daemon, global hotkeys, window pinning (`Ctrl+Alt+T`) with native Win11 border highlight, Ghost/click-through mode (`Ctrl+Alt+G`) | ✅ v0.1.0 |
| 2 | Focus Mode — monitor dimming + active-window spotlight, popup/Start-Menu aware | ✅ v0.2.0 |
| 3 | One-click Workspaces — capture/restore window layouts to `%AppData%`, invisible-border compensation, multi-monitor/DPI-safe | ✅ v0.3.0 |
| 4 (V2) | Universal App Tabs — virtual tab bar over grouped windows (no `SetParent` reparenting) | ✅ v0.4.0 |

Design decisions and the reasoning behind each feature live in [docs/architecture/](docs/architecture/README.md). The original idea document is [windows-workspace-window-manager-blueprint.md](windows-workspace-window-manager-blueprint.md).

## Requirements

- Windows 10 22H2+ / Windows 11 (64-bit)
- Final distribution: a **single-file, self-contained `.exe`** — no .NET runtime to install separately
- For building from source: [.NET 10 SDK](https://dotnet.microsoft.com/download) + Windows 11 SDK (WinUI 3 / Windows App SDK)

## Build

Requires the .NET 10 SDK on Windows. The app is **x64-only** (ADR-0001/0002):

```powershell
dotnet build WindowsWorkspaceManager.sln -c Release -p:Platform=x64
dotnet test WindowsWorkspaceManager.sln -c Release -p:Platform=x64

# Single-file, self-contained, compressed exe (~109 MB; Sprint 5 audit):
dotnet publish src/WindowsWorkspaceManager/WindowsWorkspaceManager.csproj `
  -c Release -p:Platform=x64 -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:PublishTrimmed=false `
  -o artifacts/publish
# → artifacts/publish/WindowsWorkspaceManager.exe (double-click; runs in tray)
```

Usage: focus any window → `Ctrl+Alt+T` pins it (amber border), `Ctrl+Alt+G`
ghosts it (translucent, clicks pass through), `Ctrl+Alt+F` toggles Focus
Mode (dims everything except the focused window). Arrange your desktop, then
`Ctrl+Alt+Shift+S` captures it as a workspace; `Ctrl+Alt+1..9` (or the tray
menu) restores it — windows are matched/relaunched and placed flush.
Double-click the tray icon
for Settings; **Exit** is in the tray menu. Tabs: hold `Ctrl`/`Alt` while
dragging a window onto another to group them under a floating tab bar
(or `Ctrl+Alt+Shift+T` to group with the previously focused window,
`Ctrl+Alt+Shift+G` to ungroup). `Ctrl+Alt+R` rolls the focused window up
to just its title bar — hover the strip to peek at the full window,
move the mouse away (or press `Ctrl+Alt+R` again) to roll back down.

## Repository layout

```
.
├── docs/architecture/     # architecture suite (incl. sprint-roadmap.md) + ADRs
├── src/                   # (Sprint 1) C# .NET 10 + WinUI 3 app — see architecture docs
├── tests/                 # (Sprint 1) unit + manual verification matrix
├── README.md  AGENTS.md  WORKLOG.md  CHANGELOG.md
└── windows-workspace-window-manager-blueprint.md   # original idea doc
```

## Development workflow

Every sprint follows the same loop — see [`AGENTS.md`](AGENTS.md):

1. **Plan + scope** the sprint in `docs/architecture/sprint-roadmap.md`
2. **Implement** against the exit criteria
3. **Test + verify** (automated where possible, manual matrix for Win32 behaviour)
4. **Commit + push**, update [`WORKLOG.md`](WORKLOG.md) and [`CHANGELOG.md`](CHANGELOG.md)

## License

[MIT](LICENSE) © 2026 jamesdileva

## Contributing

Issues and PRs welcome once Sprint 1 lands. Please read [`AGENTS.md`](AGENTS.md) and the [architecture suite](docs/architecture/README.md) first — in particular the Win32 pitfalls (UIPI/elevation, Electron delegation, invisible borders, `PerMonitorV2` DPI) that shape almost every design choice here.
