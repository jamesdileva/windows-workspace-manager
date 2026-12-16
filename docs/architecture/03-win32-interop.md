# 03 — Win32 Interop

## Approach

**CsWin32 source generator** + a hand-written `NativeMethods.txt` allowlist:
type-safe, trimming/single-file friendly bindings generated at build time.
Hand-written P/Invokes only where CsWin32 cannot express the shape (e.g.
certain callbacks), each with a comment explaining why.

## Core APIs

| API | Use |
|---|---|
| `EnumWindows`, `GetWindowThreadProcessId`, `QueryFullProcessImageName` | Discover visible top-level windows → exe path |
| `IsWindowVisible`, `GetWindowLong(GWL_EXSTYLE)` | Filter tool windows (`WS_EX_TOOLWINDOW`), check `WS_EX_TOPMOST` |
| `DwmGetWindowAttribute(DWMWA_CLOAKED)` | Exclude cloaked UWP/background windows |
| `GetWindowRect` + `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` | True visual bounds; delta = invisible-border compensation (~7px L/R/B on Win10/11) |
| `SetWindowPos` (`HWND_TOPMOST`, `SWP_*`) | Pin/move/resize; pad by border delta so windows sit flush |
| `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_CREATE/DESTROY/LOCATIONCHANGE`) | Reactive tracking — **no polling** |
| `RegisterHotKey` / `WM_HOTKEY` | Global shortcuts (`Ctrl+Alt+T/G`, workspace switch) |
| `DwmSetWindowAttribute(DWMWA_BORDER_COLOR=34)` | Win11 native pin highlight (reset to `DWMWA_COLOR_DEFAULT`) |
| `SetLayeredWindowAttributes`, `WS_EX_TRANSPARENT` | Ghost mode + dimming overlays (click-through) |
| `GetAncestor(GA_ROOTOWNER)`, `GetWindow(GW_OWNER)` | Keep dim layer behind root owner so popups/menus stay lit |
| `MonitorFromWindow`, `EnumDisplayMonitors`, `GetMonitorInfo` | Monitor identity (`\\.\DISPLAYn`), work area, DPI |
| `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` | Exe paths without elevation |

## Hard-won rules (verified against the blueprint's pitfalls)

1. **Bounds:** never trust `GetWindowRect` alone. Visual rect = extended
   frame bounds; compensation = `GetWindowRect − extendedFrameBounds`.
2. **DPI:** app manifest declares `PerMonitorV2`
   (`dpiAwareness`/`<dpiAware>`). Crossing monitors mid-restore → two
   `SetWindowPos` calls (move first, exact size second) so the target
   monitor's DPI applies before final sizing.
3. **Launch-then-place:** after spawning, wait for `WaitForInputIdle`, then
   hook `EVENT_OBJECT_CREATE`/`EVENT_SYSTEM_FOREGROUND` with a 5–8s timeout
   to catch the real main `HWND` before `SetWindowPos`.
4. **Matching:** identify windows by *process name + title regex* (+ launch
   args), never the launcher PID. Electron/Chromium delegates to a running
   instance and the launcher exits immediately; UWP lives inside
   `ApplicationFrameHost.exe` (inspect the `CoreWindow` child, or launch via
   URI/AppUserModelID with `IApplicationActivationManager`).
5. **UIPI:** elevated targets reject moves with `ACCESS_DENIED`. Catch it,
   warn subtly (tray toast), continue with remaining windows.
6. **Topmost wars:** some apps re-assert `HWND_TOPMOST`. Re-assert pins when
   `EVENT_…` tracking shows a pinned window lost `WS_EX_TOPMOST` — tracked
   state, not a timer loop.

## Threading & lifetime

- `SetWinEventHook` requires a message loop on the installing thread (the
  WinUI 3 dispatcher thread qualifies). Register once; unhook on exit.
- Callbacks marshal minimal data and return fast; no UI calls from the hook
  thread. `HWND`s can die between events — validate with `IsWindow` before
  use and evict on `EVENT_OBJECT_DESTROY`.
