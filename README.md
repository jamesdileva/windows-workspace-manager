# Windows Workspace Manager

> **Status: Sprint 0 — documentation & repo setup.** No code yet. First working `.exe` lands at the end of Sprint 1 (tray daemon + pinning MVP). Track progress in [docs/architecture/sprint-roadmap.md](docs/architecture/sprint-roadmap.md) and [WORKLOG.md](WORKLOG.md).

A lightweight, open-source replacement for the paywalled parts of DisplayFusion, Stardock Groupy, and WindowTop — **no kernel drivers, no fragile registry hacks, no account, no telemetry.**

Run it from the system tray, pin windows so they always stay on top, dim everything except what you're focused on, and jump between one-click workspaces that restore your windows (app, monitor, and exact position) on demand.

## Features (planned, by sprint)

| Sprint | Feature | Status |
|---|---|---|
| 1 | System-tray daemon, global hotkeys, window pinning (`Ctrl+Alt+T`) with native Win11 border highlight, Ghost/click-through mode (`Ctrl+Alt+G`) | 🔲 Planned |
| 2 | Focus Mode — monitor dimming + active-window spotlight, popup/Start-Menu aware | 🔲 Planned |
| 3 | One-click Workspaces — capture/restore window layouts to `%AppData%`, invisible-border compensation, multi-monitor/DPI-safe | 🔲 Planned |
| 4 (V2) | Universal App Tabs — virtual tab bar over grouped windows (no `SetParent` reparenting) | 🔲 Float |

Design decisions and the reasoning behind each feature live in [docs/architecture/](docs/architecture/README.md). The original idea document is [windows-workspace-window-manager-blueprint.md](windows-workspace-window-manager-blueprint.md).

## Requirements

- Windows 10 22H2+ / Windows 11 (64-bit)
- Final distribution: a **single-file, self-contained `.exe`** — no .NET runtime to install separately
- For building from source: [.NET 10 SDK](https://dotnet.microsoft.com/download) + Windows 11 SDK (WinUI 3 / Windows App SDK)

## Build (from Sprint 1 onward)

```powershell
dotnet build -c Release
dotnet publish src/WindowsWorkspaceManager/WindowsWorkspaceManager.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
# → .exe in publish/
```

> Sprint 0 has no solution/project yet — this is the agreed target shape, kept here so the first build command is never a guess.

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
