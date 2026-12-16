# 01 — System Overview

## Purpose

Deliver ~90% of the daily workflow value of paywalled Windows utilities
(DisplayFusion, Stardock Groupy, WindowTop) with a clean, lightweight,
modern app: low background RAM, instant hotkeys, zero kernel drivers, zero
fragile registry hacks, zero telemetry.

## Goals

1. **Pinning that feels native** — always-on-top windows with a native Win11
   border highlight, ghost/click-through mode, quick-peek roll-up.
2. **Focus Mode** — dim everything except the active window/monitor, without
   ever intercepting clicks or dimming popups/menus.
3. **One-click Workspaces** — capture and restore window layouts (app,
   arguments, monitor, exact bounds) across monitors and DPI scales.
4. **V2: Universal App Tabs** — group arbitrary apps under a virtual tab bar.

## Non-goals (explicit)

- No shell replacement, no Start-menu/taskbar replacement, no virtual-desktop
  replacement (Windows already does these well).
- No keyboard remapping, macros, or input simulation beyond hotkeys.
- No cloud sync, accounts, or telemetry — profiles are local JSON only.
- No `SetParent` reparenting of other processes' windows (see ADR-0003).
- No admin/elevation requirement for the app to function (optional, later).

## Runtime model

A **system-tray background daemon** (`NotifyIcon`): idle cost is near zero
(event-driven, no polling). UI surfaces (Settings, Workspace Picker, dimming
overlays, tab bar) are created on demand and destroyed when dismissed.

```
Tray daemon ── RegisterHotKey ──────────► HotkeyService ──► actions (pin/ghost/focus/workspace)
     │                                        │
     ├── SetWinEventHook (fg/move/destroy) ──► WindowTracker ──► pin state, focus dimming, tab sync
     ├── WindowEnumerator (on capture) ──────► WorkspaceService ──► profiles.json (%AppData%)
     └── UI windows (WinUI 3, on demand) ◄─── Settings / Picker
```

## Platform targets

- Windows 10 22H2 / Windows 11, x64. Win11-only features (native border
  colour) degrade gracefully on Win10 (click-through overlay fallback).
- `net10.0-windows`, `win-x64`, `PerMonitorV2` DPI awareness.
- Distributed as one self-contained single-file `.exe` (see ADR-0002).

## Success criteria (product)

- Idle RAM target: keep daemon as lean as achievable for WinUI 3 (no polling,
  no persistent overlay windows when idle); measure in Sprint 1 and record in
  `WORKLOG.md`. It will not beat Rust/Tauri (~10–15 MB) — if .NET idle RAM is
  judged unacceptable at the Sprint 1 gate, revisit ADR-0001 before Sprint 2.
- No feature requires elevation, drivers, or registry writes.
