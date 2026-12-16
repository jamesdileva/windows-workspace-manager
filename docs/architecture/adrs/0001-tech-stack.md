# ADR-0001 — Tech stack: C# / .NET 10 / WinUI 3 (not Rust/Tauri)

- **Status:** Accepted (2026-12-15, Sprint 0)
- **Deciders:** project owner + agent, per blueprint §1

## Context

The app is fundamentally a Win32/DWM automation tool: `SetWinEventHook`,
`RegisterHotKey`, `DwmGet/SetWindowAttribute`, layered click-through
overlays, per-monitor DPI. The blueprint recommends C# + WinUI 3 (or WPF),
with *Rust + Tauri/egui* as the alternative if ultra-low memory (~10–15 MB)
is the top priority. The installed SDK here is .NET 10.

## Decision

**C# / .NET 10 / WinUI 3** with CsWin32 source-generated bindings, tray-daemon
execution model, logic isolated in a UI-free `.Core` layer.

## Alternatives considered

| Option | Upside | Downside |
|---|---|---|
| **Rust + Tauri** | Idle RAM ~10–15 MB; exe ~3–10 MB (WebView2 shared); tiny footprint serves the "lightweight" goal literally | Every Win32 feature (hooks, DWM border colour, DPI dance, overlays, tray) is far more verbose/unsafe via the `windows` crate; much slower iteration on the riskiest parts of this app; Tauri's web UI is a poor fit for native-feeling overlays/tab bars |
| C# + WPF | Fastest to a robust tray app; mature interop; smaller exe than WinUI 3 | Dated UI toolkit; new work should be WinUI 3 |
| **C# + WinUI 3 (chosen)** | Fastest safe Win32 interop (CsWin32/PInvoke); native Fluent UI; `NotifyIcon`/hotkeys trivial; single-file publish story | Idle RAM higher than Rust (expect tens–low-hundreds MB — *measure at Sprint 1*); WinUI 3 packaging quirks (mitigated: unpackaged app, thin UI layer) |

## Consequences

- Win32 iteration speed wins over footprint for MVP correctness. The
  "lightweight" claim is honoured via: no polling, no persistent overlays,
  on-demand UI windows (`01`).
- **Revisit trigger:** if Sprint 1 idle RAM is judged unacceptable *before*
  Sprint 2 investment, this ADR gets superseded — that is the cheap moment
  to switch, not after Workspaces exist.
- WPF remains the fallback UI shell if WinUI 3 blocks Sprint 1; `.Core`
  isolation makes that swap cheap by design.
