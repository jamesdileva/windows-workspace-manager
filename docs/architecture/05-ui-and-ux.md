# 05 — UI & UX

## Surfaces (all on-demand; daemon is otherwise invisible)

| Surface | Trigger | Notes |
|---|---|---|
| Tray icon + menu | always resident | Open Settings, workspace quick-launch list, toggle Focus, Exit. Icon communicates state (pinned/focus active). |
| Settings window | tray menu / hotkey | Hotkeys, opacities, behaviour toggles (see `04`). Fluent/WinUI 3, follows light/dark. |
| Workspace Picker | hotkey / tray | One-click restore; saved layouts listed with monitor summary. |
| Help & Hotkeys | first run (once), Settings ⓘ button, tray menu | Quick start, hotkey table, per-feature explanations, tips/troubleshooting. Auto-opens once on first run (`hasSeenWelcome`), reopenable any time (Sprint 6). |
| Pin indicator | pin/unpin | Win11: native `DWMWA_BORDER_COLOR` tint (zero lag). Win10 fallback: click-through badge overlay synced via `EVENT_OBJECT_LOCATIONCHANGE`. |
| Dimming overlays | Focus Mode on | Monitor-level or spotlight-behind-active-window; ~120ms fade; suspended for Start Menu/Alt-Tab/taskbar. |
| Virtual tab bar (V2) | modifier-drag group | Slim bar above the active window; inactive group windows hidden/minimised off-screen. |

## Default hotkeys (all rebindable in Settings)

| Hotkey | Action |
|---|---|
| `Ctrl+Alt+T` | Toggle pin (always-on-top) on foreground window |
| `Ctrl+Alt+G` | Toggle Ghost mode (translucent, click-through) on pinned window |
| `Ctrl+Alt+F` | Toggle Focus Mode |
| `Ctrl+Alt+R` | Roll/unroll focused window (title-bar shade; hover rolled strip to peek) |
| `Ctrl+Alt+Shift+T` | Tab-group foreground with previously focused window |
| `Ctrl+Alt+Shift+G` | Ungroup foreground window from its tab group |
| `Ctrl+Alt+1..9` | Restore workspace 1–9 |
| `Ctrl+Alt+Shift+S` | Capture current layout as a workspace |

Registered via `RegisterHotKey`; conflicts with existing registrations must be
detected and surfaced in Settings rather than failing silently.

## UX principles

- **Never steal input.** Overlays are `WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`;
  the tab bar/picker must not fight the active app for focus. Focus returns
  to the previously active window on dismiss.
- **Never surprise the user.** Restoring never closes unlisted windows by
  default; elevated-window failures warn once per restore, not per window.
- **Feedback is instant and subtle:** border tint on pin, fade on dim,
  tray-notification on restore completion/failure.
- **Keyboard-first:** every tray action reachable by hotkey; Settings fully
  keyboard navigable; visible focus states; respects Windows high-contrast
  where WinUI 3 allows.

## Known UX traps handled by design

- Dim layer must sit behind the active window's **root owner** so dropdowns,
  save dialogs, and context menus are never dimmed (see `03`).
- Start Menu (`Shell_TrayWnd`), Alt-Tab, and system tray suspend/fade the dim.
- Roll-up/peeks and ghost mode only apply to pinned windows, and always have
  an obvious hotkey escape hatch back to normal.
