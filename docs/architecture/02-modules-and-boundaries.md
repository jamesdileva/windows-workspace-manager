# 02 — Modules & Boundaries

## Principle

Keep the WinUI 3 layer **thin**. All Win32/DWM logic lives in plain services
with no UI dependency, so it can be unit-tested and reasoned about headlessly.
UI calls services; services never call UI (events/callbacks flow upward).

## Proposed layout (created in Sprint 1)

```
src/
  WindowsWorkspaceManager/          # WinUI 3 app shell (tray, windows) — thin
    App.xaml(.cs)  MainWindow  SettingsWindow  WorkspacePicker
    Tray/                           NotifyIcon host, context menu
    Packaging/  app.manifest (PerMonitorV2)
  WindowsWorkspaceManager.Core/     # net10.0-windows, no UI refs
    Win32/                          CsWin32 NativeMethods + PInvoke wrappers
    Windows/                        WindowEnumerator, WindowTracker (WinEventHook),
                                    WindowMover (SetWindowPos + border compensation)
    Pinning/                        PinService, GhostService
    Focus/                          DimmingService, OverlayWindow logic (non-UI part)
    Workspaces/                     Capture/Restore, matching, launch
    Hotkeys/                        RegisterHotKey service
    Monitors/                       Monitor enumeration, DPI helpers
    Config/                         Settings + profile (de)serialisation, schema
    Tabs/                           (V2) virtual tab bar controller
tests/
  WindowsWorkspaceManager.Core.Tests/
```

Single solution `WindowsWorkspaceManager.sln` at repo root from Sprint 1.

## Boundary rules

1. `.Core` must not reference WinUI/WPF types. If a service needs to inform
   the UI, it raises an event; the shell subscribes.
2. Every raw P/Invoke is wrapped once in `Win32/` — feature code never calls
   `NativeMethods.*` directly for logic that can fail (marshalling, `HWND`
   lifetime, error checks belong in the wrapper).
3. `SetWinEventHook` callbacks must be fast and non-blocking: enqueue/record
   state, do heavy work on the app thread. Hooks are installed/uninstalled in
   matching pairs (`UnhookWinEvent` on shutdown/dispose).
4. No static mutable window state scattered across files — `WindowTracker`
   owns the live window/pin/owner map and is the only source of truth.
5. Config/profile JSON (de)serialisation is isolated in `Config/` so the
   schema can evolve with `schemaVersion` migrations (see `04`).

## Dependency direction

`App shell → Core services → Win32 wrappers → user32/dwmapi/kernel32`.
Never the reverse. External NuGet surface is intentionally tiny:
Windows App SDK (WinUI 3), CsWin32 (source generator), plus test frameworks.
