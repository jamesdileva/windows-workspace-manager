# AGENTS.md — Windows Workspace Manager

Instructions for any AI agent (or human) working in this repo. Read the
[architecture suite](docs/architecture/README.md) before writing code.

## Project in one paragraph

A lightweight Windows tray daemon (C# / .NET 10 / WinUI 3) that replaces the
paywalled parts of DisplayFusion + Stardock Groupy + WindowTop: window
pinning, focus-mode dimming, and one-click workspace restore. **No kernel
drivers, no registry hacks, no polling loops, no telemetry.** Final deliverable
per release is a single-file, self-contained `.exe`.

## Sprint workflow (mandatory, every sprint)

Do not skip steps. A sprint is not "done" until its exit criteria pass.

1. **Plan + scope** — update `docs/architecture/sprint-roadmap.md`: state the
   sprint goal, in-scope items, explicit out-of-scope items, and exit criteria,
   *before* implementing.
2. **Implement** — smallest change that meets scope. Stay inside the module
   boundaries in `docs/architecture/02-modules-and-boundaries.md`.
3. **Test + verify** — run the automated suite (`dotnet test`) *and* the manual
   verification matrix in `docs/architecture/07-testing-and-verification.md`
   relevant to the change. Win32 behaviour cannot be fully unit-tested; never
   claim a feature works from unit tests alone.
4. **Commit + push** — conventional commit (`feat:`, `fix:`, `docs:`, `chore:`),
   one logical change per commit. Update `WORKLOG.md` (what/why/evidence) and
   `CHANGELOG.md` (`Unreleased` section) in the same sprint, then push.

If a step cannot be completed (e.g. no second monitor to test on), say so
explicitly in `WORKLOG.md` instead of silently skipping it.

## Non-negotiable architecture invariants

- **Event-driven, never poll.** Use `SetWinEventHook`
  (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_LOCATIONCHANGE`,
  `EVENT_OBJECT_DESTROY`, `EVENT_OBJECT_CREATE`) — do not add timer-based
  window polling. Unhook cleanly on exit.
- **Win32 via `user32.dll`/`dwmapi.dll` only.** Use the `CsWin32` source
  generator (`NativeMethods.txt`) for type-safe bindings. Never add a kernel
  driver or write registry keys to achieve a feature.
- **`PerMonitorV2` DPI awareness** declared in `app.manifest`. When moving a
  window across monitors, call `SetWindowPos` twice (move, then resize) so
  Windows applies the new DPI scaling first.
- **Invisible-border compensation.** Always use
  `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` for visual bounds and
  pad `SetWindowPos` by the `GetWindowRect` delta so windows sit flush.
- **`HWND_TOPMOST` is the pin mechanism**, highlighted on Windows 11 via
  `DwmSetWindowAttribute(DWMWA_BORDER_COLOR)`. Re-apply topmost if a pinned
  window loses `WS_EX_TOPMOST` (topmost wars) — event-driven, not a loop.
- **Overlays are click-through**: `WS_EX_TRANSPARENT | WS_EX_LAYERED |
  WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`. Focus dimming sits directly behind the
  active window's **root owner** (`GetAncestor(hwnd, GA_ROOTOWNER)`) so popups
  and menus stay above the dim layer. Never intercept clicks.
- **No `SetParent` reparenting** for tabs (V2). Use the virtual tab bar design
  in the blueprint §4 — `SetParent` breaks focus/DPI/hit-testing in
  Chrome/Electron/UWP/Office.
- **Fail gracefully on UIPI.** A non-elevated app cannot move elevated windows.
  Catch `ACCESS_DENIED`, show a subtle warning, continue with the rest.
- **Match windows by process name + title regex**, never by the launcher PID
  alone (Electron apps delegate to an existing process and exit immediately;
  UWP apps are hosted in `ApplicationFrameHost.exe`).

## Conventions

- Target `net10.0-windows`, `win-x64`. Keep the UI layer thin: all Win32 logic
  lives in the services layer so it is testable without a UI.
- Workspace profiles/settings live in `%AppData%\WindowsWorkspaceManager\`
  (`profiles.json`, `settings.json`) — never in the repo root, never committed.
- Profile schema is versioned (`schemaVersion` field) from Sprint 3 on; see
  `docs/architecture/04-data-and-config.md`.
- Nullable enabled, warnings as errors in CI. `.editorconfig` is authoritative
  for formatting.
- Record significant decisions as ADRs in `docs/architecture/adrs/`
  (see `0001` for the format) — especially anything that reverses an earlier doc.

## What not to do

- Don't commit `bin/`, `obj/`, publish output, `.pfx` signing keys, or user
  profiles (all covered by `.gitignore` — if you think you need an exception,
  you're probably wrong).
- Don't "fix" a Win32 quirk with a sleep/timer/retry-loop until you've checked
  the pitfalls list in `docs/architecture/08-risks-and-mitigations.md`.
- Don't change the tech stack or packaging model without a new ADR.
- Don't mark sprint items done in the roadmap without verification evidence.
