# Standalone App Blueprint: Windows Workspace & Window Manager

**Target Replacements:** DisplayFusion + Stardock Groupy + WindowTop  
**Core Philosophy:** Deliver 90% of the daily workflow value of paywalled Windows window-management utilities with a clean, lightweight, modern UI, low background RAM usage, and zero kernel-mode drivers or fragile registry hacks.

---

## 1. High-Level Architecture & Recommended Stack

* **Recommended Tech Stack:** **C# (.NET 8/9) + WinUI 3** (or **WPF** for faster Win32 interop prototyping) using the `PInvoke` / `CsWin32` source generator for clean, type-safe Win32 API bindings. *(Alternative: Rust + Tauri/egui if prioritizing ultra-low memory footprint ~10–15 MB).*
* **Execution Model:** Runs as a lightweight **System Tray background daemon** (`NotifyIcon`), spawning UI windows (Workspace Picker, Settings, Dimming Overlays) only when triggered.
* **Core Win32 APIs (`user32.dll` & `dwmapi.dll`):**
  * `EnumWindows` & `GetWindowThreadProcessId` — Discover visible top-level windows and map them to executable paths.
  * `GetWindowRect` / `DwmGetWindowAttribute` (`DWMWA_EXTENDED_FRAME_BOUNDS`) — Read true visual window bounds (accounting for invisible Windows 10/11 drop-shadow borders).
  * `SetWindowPos` / `MoveWindow` — Reposition, resize, and toggle `HWND_TOPMOST` Z-order.
  * `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_LOCATIONCHANGE`, `EVENT_OBJECT_DESTROY`) — React to window focus changes, moves, and closures in real time without polling loops.
  * `RegisterHotKey` — System-wide keyboard shortcuts.

---

## 2. Module 1: One-Click Workspaces (Context Switcher)

### Goal
Save a snapshot of active windows (apps, arguments, monitor assignments, and exact coordinates) into a local JSON profile and restore them on demand via hotkey or tray menu.

### Implementation Details
1. **Capture Phase:**
   * Enumerate visible windows (`IsWindowVisible`, excluding tool windows `WS_EX_TOOLWINDOW` and cloaked UWP background windows via `DWMWA_CLOAKED`).
   * Resolve executable paths via `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` + `QueryFullProcessImageName`.
   * Record `DWMWA_EXTENDED_FRAME_BOUNDS` along with target monitor `DeviceName` / `HMONITOR` and relative percentages (so layouts adapt gracefully if monitor resolutions change).
2. **Restore Phase:**
   * Check if matching processes are already running before spawning duplicate instances (optional toggle: *"Reuse existing windows"* vs. *"Launch fresh"*).
   * For newly launched apps, wait for `WaitForInputIdle` and hook `EVENT_OBJECT_CREATE` / `EVENT_SYSTEM_FOREGROUND` with a timeout (e.g., 5–8 seconds) to catch the main `HWND` once initialized, then apply `SetWindowPos`.
   * **Invisible Border Compensation:** Windows 10/11 adds ~7px of invisible resize borders on left, right, and bottom edges. Calculate the delta between `GetWindowRect` and `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` and pad `SetWindowPos` coordinates so windows sit flush edge-to-edge with zero gaps.

### Pitfalls & Caveats
* **Electron / Chromium Apps (VS Code, Discord, Chrome, Spotify):** Spawning `chrome.exe` or `Code.exe` often delegates to an existing background process and exits the launcher PID immediately, or opens multiple windows under one process.
  * *Mitigation:* Match windows by a combination of **Process Name + Window Title Regex** (or command-line flags like `--new-window` / `--profile-directory`) rather than relying solely on the spawned PID.
* **UWP / Microsoft Store Apps (Calculator, Settings, Windows Terminal):** Hosted inside `ApplicationFrameHost.exe`, meaning the outer frame and inner core process have different PIDs.
  * *Mitigation:* Detect `ApplicationFrameHost.exe` and inspect its child window (`CoreWindow`) or launch via URI schemes (`ms-settings:`, `wt:`) / AppUserModelIDs (`IApplicationActivationManager`).
* **Elevated (Admin) Target Windows:** Due to Windows **UIPI (User Interface Privilege Isolation)**, a standard-privilege app cannot move or resize a window running as Administrator (e.g., an Admin Terminal or Task Manager).
  * *Mitigation:* Fail gracefully and show a subtle toast warning if a target window rejects `SetWindowPos` with `ACCESS_DENIED`, or offer an optional *"Run as Administrator"* scheduled task toggle.
* **Multi-Monitor DPI Scaling Mismatches:** Moving a window from a 100% 1080p monitor to a 150% 4K monitor causes Windows to rescale the window mid-move.
  * *Mitigation:* Mark your app `PerMonitorV2` DPI-aware in `app.manifest` and call `SetWindowPos` **twice** when crossing monitors (first to move onto the target monitor so Windows applies the new DPI, second to lock in the exact width/height).

---

## 3. Module 2: Window Pinning & Focus Mode (Making It Feel Native)

A naive implementation of pinning (`HWND_TOPMOST`) or focus dimming often feels janky because borders lag behind dragged windows or overlays intercept mouse clicks. Here is how to make both feel rock-solid.

### A. Making Window Pinning Feel Good
1. **The Visual Indicator (Non-Intrusive Border / Badge):**
   * Simply calling `SetWindowPos(hwnd, HWND_TOPMOST, ...)` works, but users forget which window is pinned.
   * **Best Approach (Windows 11 Native Border Color):** On Windows 11 (Build 22000+), call `DwmSetWindowAttribute` with `DWMWA_BORDER_COLOR` (`34`) to tint the window's native 1px DWM border (e.g., bright amber or cyan) and reset it to `DWMWA_COLOR_DEFAULT` (`0xFFFFFFFF`) on unpin. Zero overlay lag, zero CPU overhead!
   * **Fallback / Extra Clarity (Click-Through Overlay):** If drawing a thicker border or small corner pin icon (or supporting Windows 10), create a transparent, borderless layered window with `WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` so clicks pass straight through it. Sync its position using `SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE)` for that specific `hwnd` rather than a timer.
2. **Preventing "Topmost Wars":**
   * Some apps (Task Manager, fullscreen games, pop-up dialogs) aggressively re-assert `HWND_TOPMOST`. Keep a lightweight list of user-pinned `HWND`s and re-apply `HWND_TOPMOST` if a pinned window loses its topmost flag (`GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST`).
3. **Quality-of-Life Additions:**
   * **Quick Peek / Roll-Up (Window Shade):** Double-clicking or pressing a hotkey collapses a pinned window down to just its title bar height (or a compact floating thumbnail via `DwmRegisterThumbnail`) so it doesn't block code or text underneath.
   * **Click-Through / Ghost Mode (`Ctrl + Alt + G`):** Toggle `WS_EX_TRANSPARENT | WS_EX_LAYERED` with 50% opacity (`SetLayeredWindowAttributes`) on a pinned reference video or notes window so you can literally click *through* it onto the app behind it.

### B. Making Focus Mode (Dimming) Feel Good
1. **Monitor Dimming vs. Active-Window Spotlight:**
   * **Monitor Dimming (Easiest & Cleanest):** Spawn one borderless black click-through window (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE`) covering each *inactive* monitor at 40–60% opacity (`SetLayeredWindowAttributes`). When the user clicks a window on a dimmed monitor (`EVENT_SYSTEM_FOREGROUND`), immediately hide that monitor's overlay and dim the previously active monitor.
   * **Single-Monitor Spotlight (Dim Everything Behind Active Window):** Spawn a single full-screen click-through black overlay across the virtual desktop (`SM_XVIRTUALSCREEN`, `SM_YVIRTUALSCREEN`, `SM_CXVIRTUALSCREEN`, `SM_CYVIRTUALSCREEN`) and place it directly **behind** the active foreground window in Z-order (`SetWindowPos(overlayHwnd, activeHwnd, ..., SWP_NOACTIVATE)`).
     * *Why Z-order sandwiching beats cutout regions:* Placing the dimming layer immediately below `activeHwnd` in the Z-order requires **zero** expensive `SetWindowRgn` geometry recalculations when dragging or resizing the active window!
2. **Pitfalls & Caveats for Focus Mode:**
   * **Owned Popups & Dialogs (Dropdowns, Save Dialogs, Context Menus):** If VS Code or Chrome opens a child dialog or right-click menu, `EVENT_SYSTEM_FOREGROUND` may shift to the popup, or the popup might render *behind* your Z-order dimming layer if not handled.
     * *Mitigation:* Inspect `GetWindow(hwnd, GW_OWNER)` and `GetAncestor(hwnd, GA_ROOTOWNER)`. Keep the dimming overlay directly behind the **root owner** window so all child dialogs, tooltips, and dropdowns naturally stay above the dim layer.
   * **Alt-Tab & Start Menu / Taskbar:** When the user opens the Start Menu (`Shell_TrayWnd`), Alt-Tab switcher, or System Tray, temporarily suspend/fade out the dimming overlay so system UI isn't obscured.
   * **Smooth Transitions:** Fade overlay alpha smoothly over ~120ms (`SetLayeredWindowAttributes` steps) rather than jarring instant black flashes when switching windows.

---

## 4. Module 3: Universal App Tabs (V2 Stretch Goal)

### Goal
Allow users to drag one window onto another (while holding a modifier key like `Ctrl` or `Alt`) to group arbitrary Windows apps (e.g., Explorer + Terminal + PDF Reader) into a single tabbed frame.

### How It Works & Major Pitfalls
* **Two Architectural Approaches:**
  1. **True Reparenting (`SetParent`):** Strip `WS_CAPTION` / `WS_THICKFRAME` from child windows and embed them inside a host container window.
     * *Warning:* Many modern apps (Chrome, Electron, UWP, Office) break keyboard focus, DPI scaling, or custom title-bar hit testing when reparented into another process's window.
  2. **Virtual Tab Bar / Synchronized Bounds (Recommended for V2):** Instead of `SetParent`, attach a slim floating tab-bar window directly above the active window (`DWMWA_EXTENDED_FRAME_BOUNDS.Top - 32px`), hide the inactive grouped windows (`ShowWindow(SW_HIDE)` or minimize off-screen), and synchronize resize/move events across the group.
     * *Why this wins:* Zero broken input focus, works with Chrome/Electron/Admin windows cleanly, and never corrupts child window rendering.

---

## 5. Suggested Phased Roadmap

### Phase 1: Core Daemon & Window Pinning (Weekend MVP)
* System tray icon + global hotkey registration (`RegisterHotKey`).
* `Ctrl + Alt + T` to toggle `HWND_TOPMOST` + Windows 11 native `DWMWA_BORDER_COLOR` highlight.
* `Ctrl + Alt + G` for translucent click-through "Ghost Mode."

### Phase 2: Focus Mode Dimming
* Monitor-level and Z-order active-window dimming using `WS_EX_TRANSPARENT | WS_EX_LAYERED` overlays.
* `GA_ROOTOWNER` tracking so popups/menus stay un-dimmed + Start Menu/Taskbar exclusions.

### Phase 3: One-Click Workspaces
* Capture active windows (with invisible border offset math and `PerMonitorV2` DPI handling) to `%AppData%\WorkspaceManager\profiles.json`.
* Restore launcher with process reuse matching and tray quick-launch list.

### Phase 4 (V2): Virtual Universal App Tabs
* Modifier-key drag-to-group detection + floating synchronized tab bar header.

---

## 6. Minimal JSON Schema Example for Workspaces

```json
{
  "workspaceName": "Coding & Docs",
  "hotkey": "Ctrl+Alt+1",
  "closeUnlistedWindows": false,
  "windows": [
    {
      "appName": "Visual Studio Code",
      "executablePath": "C:\Users\Dev\AppData\Local\Programs\Microsoft VS Code\Code.exe",
      "launchArgs": "--new-window",
      "titleMatchRegex": ".*Visual Studio Code.*",
      "monitorId": "\\.\DISPLAY1",
      "bounds": { "x": 0, "y": 0, "width": 1280, "height": 1400 },
      "isPinned": false
    },
    {
      "appName": "Windows Terminal",
      "executablePath": "wt.exe",
      "launchArgs": "",
      "titleMatchRegex": ".*",
      "monitorId": "\\.\DISPLAY1",
      "bounds": { "x": 1280, "y": 0, "width": 640, "height": 1400 },
      "isPinned": true
    }
  ]
}
```
