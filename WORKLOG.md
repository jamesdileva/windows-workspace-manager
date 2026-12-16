# Worklog — Windows Workspace Manager

Newest entries first. One entry per sprint (plus significant mid-sprint
decisions). Each entry: goal, what changed, how it was verified, what's next.

---

## 2026-12-16 — Post-v1.3.0 fix (Firefox): async-settle roll state loss

**Goal (owner-reported):** after the min-height clamp fix, Firefox still
misbehaved — first roll left "a little space" under the address bar,
the next press fully rolled instead of unrolling, and the eventual
unroll restored the wrong (tiny) size.

**Root cause (reproduced live, rect-sampled):** Firefox/Gecko adjusts
*asynchronously* after our placement — full height 653px rolled to a
settled 121px (its chrome minimum: tabs + address + bookmarks) a beat
later, after `Roll()` had already read/learned the immediate height.
That settle arrived as a location change whose height matched neither
the learned rolled height nor the original, so sync forgot the state;
the next press re-rolled and captured the 121px clamp as the new
"original," permanently losing the 653px size (unroll → 121px).
Measured old-build cycle: 653 →(roll) 121 →(roll again) 34 →(unroll)
121. Explorer/VS Code clamp synchronously, which the previous fix
handled; Gecko's async settle needed one more rule.

**Fixed (`Core.RollUp.RollUpService`):** `IsManualUnroll` is now simply
"current height > original height." Any settled height at/below the
original (title-bar target, sync clamp, async settle, peek, or a manual
resize to an intermediate height) keeps the rolled state — sync learns
it as the actual rolled height and preserves `Original` pos/width with
its original height. Only manual growth *past* the original forgets
state (next toggle then rolls from the new size). Semantic note:
manually resizing a rolled window to an intermediate size no longer
counts as an explicit unroll; the toggle restores the original.
8 `IsManualUnroll` tests (111 total).

**Verified live (real hotkeys, old build reproduced first):**
- Firefox: 653 → roll → 121 settle → press → **Unrolled 653** ✅
  (×2 cycles; loop ends at the exact original rect, no restore needed)
- Explorer regression: 543 → 236 clamp → unroll 543 ✅, peek ✅
- VS Code regression: 472 → 271 clamp → unroll 472 ✅, peek ✅
- `dotnet build` 0 warnings; `dotnet test` 111/111 pass.
- Republished to `artifacts/publish` (tray app exited cleanly first —
  the running exe locks the publish output, bundle step fails otherwise).

**Note on "just the title bar":** the roll target *is* the DPI-scaled
title-bar height (34px @96dpi); apps with a higher enforced minimum
settle there instead (Explorer 236, VS Code 271, Firefox 121) and
`SetWindowPos` cannot go below an app's minimum. Firefox could
momentarily sit at 34px via the old buggy double-roll — deliberately
not pursued: that path overwrote the original rect.

---

## 2026-12-16 — Post-v1.3.0 fixes: roll-up unroll + Help listing

**Goal (owner-reported while testing v1.3.0):** `Ctrl+Alt+R` rolled but
would not unroll, and roll-up was missing from Help & the Settings
hotkey hints.

**Root cause (reproduced live before fixing):** apps that enforce a
minimum height clamp the 34px roll target — File Explorer settles at
236px, VS Code/Electron at 271px (measured). `SyncFromLocationChange`
compared the actual height to the *requested* rolled height, read the
clamp as a manual resize ("explicit unroll"), and deleted the rolled
state; every later press therefore re-rolled (consecutive "Rolled up"
log lines, never "Unrolled"). Sprint 8 verification only exercised
Notepad, which allows the full 34px, so this never surfaced.

**Fixed:**
- `Core.RollUp.RollUpService`: remember the *actual* post-roll height
  (`RolledHeight` now set from the placed bounds); new pure
  `IsManualUnroll(current, rolled, original)` — state is kept at the
  rolled height and at the original height (peek expand in flight),
  forgotten only on a genuine manual resize; `TryPeekExpand` flags the
  peek *before* placing (previously after), closing the same race.
- `HelpWindow.xaml`: `Ctrl+Alt+R` row in the hotkey table + a
  Roll-up & Peek section (Sprint 8 added the Settings button/hotkey but
  never touched Help). `SettingsWindow.xaml`: `Ctrl+Alt+R` added to the
  footer hotkey hint and the top description.
- 6 new `IsManualUnroll` unit tests (109 total).

**Verified:**
- Reproduced on the old build first, live with real hotkeys/mouse and
  rect sampling: Explorer roll→press = "Rolled up" again, stuck at
  236px; VS Code likewise stuck at 271px. Notepad passed both cycles.
- After fix + republish to `artifacts/publish` (old tray instance
  exited cleanly via its Exit button first): Explorer roll→unroll ✅,
  hover-peek→unroll ✅; VS Code roll (271px clamp)→unroll ✅,
  peek→unroll ✅, window left at its exact original rect.
- `dotnet build` 0 warnings; `dotnet test` 109/109 pass.

**Next:** still PAUSED per owner direction; fixes are in `Unreleased`
(no version bump) until the owner calls a release.

---

## 2026-12-16 — Sprint 8: Roll-Up + Peek → v1.3.0 `.exe` (then paused)

**Goal (owner-requested, final sprint before pause):** window shade +
hover peek, distinct from tabs (which hide inactive members entirely).

**Built:**
- `Core.RollUp.RollUpService`: DPI-scaled title height, roll/unroll via
  border-compensated mover, remembered-rect sync on drag (manual resize
  = unroll), peek expand/collapse, maximized restore-then-roll,
  minimized skipped, `RestoreAll` on exit.
- `App.RollUp.RollUpController`: `Ctrl+Alt+R`, Settings button, tracker
  sync wiring, and the gated peek timer (100ms cursor sampling only
  while ≥1 window is rolled — the one documented exception to
  no-polling; there is no WinEvent for hover).

**Verified live (real hotkeys + mouse):**
- Roll: height 393 → 34px, left/top/width unchanged ✅
- Peek: hover expands to full 393; mouse away re-collapses to 34 ✅
- Move while rolled → unroll lands at new position, original height
  preserved (bug found+fixed: Top sync initially shrank height) ✅
- Maximized: restore-then-roll, unroll to pre-maximize rect ✅
- Pin + roll: topmost retained while rolled and after unroll ✅
- 103 unit tests pass (DPI scaling/clamps, point containment, sync rect).

**Next:** PAUSED here per owner direction. Backlog in roadmap
(code signing, command-line capture, elevation helper, MSIX, auto-update).

---

## 2026-12-16 — Sprint 7: Run-at-Logon Toggle → v1.2.0 `.exe`

**Goal (owner-requested):** optional start-at-sign-in via Settings toggle.

**Built:**
- `Core.Startup.StartupRegistration`: Startup-folder shortcut
  (`%APPDATA%\...\Startup\WindowsWorkspaceManager.lnk` via `WScript.Shell`
  COM) — user-writable, no elevation, no registry writes; visible in
  Task Manager → Startup apps. Pure path/target helpers unit-tested
  (90 tests total).
- Settings **Start with Windows** toggle + persisted `startWithWindows`;
  failed (de)registration reverts the toggle with a status message.
- Launch reconciliation: when enabled, verifies the shortcut targets the
  current exe; a moved portable exe re-registers automatically.

**Mechanism change (live finding):** first implementation used a scheduled
task via `schtasks` — standard-user creation returns *Access Denied* on
this machine (root task-folder ACL), verified manually. Switched to the
Startup folder before shipping; toggle failure path (revert + log) was
observed working from the failed first attempt.

**Verified live:**
- Toggle ON via UI Automation → shortcut created targeting current exe,
  `startWithWindows: true` persisted ✅
- Relaunch → log "Startup registration verified" ✅
- Launch from a copied path → log "refreshed", shortcut target updated ✅
- Toggle OFF → shortcut removed, setting false; test artifacts cleaned ✅
- Settings height raised again (660 → 700) for the new row; README
  screenshot retaken showing the toggle.

**Next:** post-1.0 backlog (roll-up/peeks, code signing, command-line
capture).

---

## 2026-12-16 — Sprint 6: Help & Onboarding → v1.1.0 `.exe`

**Goal (owner-directed):** Make every feature and hotkey discoverable.
Help window + first-run welcome that is **repeatable** — reopenable any
time via Settings ⓘ button or tray menu.

**Built:**
- `HelpWindow`: welcome/quick-start, full hotkey table (mono keys),
  per-feature sections (pin/ghost, focus scopes, workspaces, tabs),
  good-to-know limits (UIPI, hotkey conflicts, capture-while-visible),
  reopen hint footer.
- Wiring: auto-opens once when `hasSeenWelcome` is false (fresh installs
  and upgrades from pre-field settings both see it exactly once;
  persisted immediately), Settings **ⓘ Help & Hotkeys** button, tray
  **Help & Hotkeys** menu item. Pinned-list empty-state hint added.
- Settings height 520 → 660 (the Help row collapsed the Pinned/Tabs row
  at the old height — found via README screenshot audit, verified fixed).
- `AppSettings.HasSeenWelcome` (additive schema v1) + unit tests
  (round-trip + pre-field file loads as not-seen). 81 tests pass.

**Verified live (fresh data dir):**
- First launch: Help auto-opens, `hasSeenWelcome: true` persisted ✅
- Relaunch: Help does **not** auto-open ✅
- Settings ⓘ button (UI Automation invoke): Help reopens; closes cleanly ✅
- Screenshots retaken clean for README (`docs/images/help.png`,
  refreshed `settings.png`); browsers restored after minimize-for-shot.

**Next:** post-1.0 backlog (roadmap): code signing, command-line capture
for relaunch fidelity, run-at-logon.

---

## 2026-12-16 — Sprint 5: Polish Pass + Audit (final) → v1.0.0 `.exe`

**Goal:** Hardening sweep over Sprints 1–4, no new features. Ship v1.0.0.

**Audit findings — fixed same sprint:**
1. `WorkspaceService`: `Process` handle leaked on the launch fast path
   (now `using` guard on all paths).
2. `WorkspaceService`: synchronous `WaitForInputIdle(3000)` blocked the UI
   thread per launch (now `Task.Run`).
3. `WorkspaceService`: `ConfigureAwait(false)` let restore continuations
   mutate pin/ghost collections off the UI thread, racing tracker
   callbacks (removed; restores stay on UI context).
4. `PinService`: shell/transient windows (taskbar flyout pinned in Sprint 1
   testing) are now rejected via `ForegroundClassifier` in `CanPin`.
5. Overlapping workspace restores could race (double hotkey/tray clicks):
   in-progress guard + start log; launch timeouts now logged.
6. First-run tray balloon when `%AppData%` data dir is fresh (smoke-verified
   with moved-aside data dir; no crash).

**Size experiments (measured, smoke-verified):**
- Single-file compression: 338,890,638 → 134,656,771 bytes.
- WASDK sub-packages (`WinUI`+`Foundation` vs meta): → 108,566,987 bytes
  final. Settings controls (ComboBox/ToggleSwitch/ListView) verified
  rendering; adopted. Trimming remains off (WinUI reflection).

**Full live regression on the final build:**
- Pin/ghost cycle (Notepad) ✅ · Firefox pin/unpin ✅ (browser row;
  Chrome not installed on this machine — deferred to user verification)
- Focus spotlight: alpha 128, enum-adjacent below active ✅
- Workspace: UWP Calculator captured as AFH entry, closed, restored via
  relaunch (`calculator://`) and placed at exact captured rect ✅;
  TaskMgr restore-place fails gracefully (UIPI) with summary count ✅
- Tabs: group/switch/ungroup ✅ (re-verified)
- Direct hotkey-on-elevated-window: synthetic input is discarded by UIPI
  before reaching the handler (expected OS behaviour — no log line);
  the programmatic `SetWindowPos` UIPI path is verified via restore.
  Manual row for the owner: focus an admin window, press Ctrl+Alt+T,
  expect "Couldn't pin" status/balloon + `Pin failed` log line.
- Multi-monitor/mixed-DPI: still pending hardware (single-display machine);
  logic unit-tested. Explicitly deferred, not claimed.

**Deferred (explicit, post-1.0 backlog):** Chrome live row, multi-monitor
live row, direct elevated-hotkey manual row, command-line capture for
relaunch fidelity, code signing, run-at-logon.

**Next:** v1.0.0 release (this entry). Future work per roadmap backlog.

---

## 2026-12-16 — Sprint 4: Universal App Tabs (virtual tab bar) → v0.4.0 `.exe`

**Goal:** Group arbitrary windows under a floating tab bar — ADR-0003
virtual tabs, never `SetParent`.

**Built:**
- Core.Tabs: `TabGroup` model, pure `DropOverlap` (centre-inside or ≥50%
  overlap), `InputState` (modifier sampling on tracker events),
  `ShowWindow` hide/show helpers. 80 unit tests (8 new).
- App: `TabBarWindow` (borderless always-on-top bar built in code,
  screenshot-verified) + `TabGroupController`: hotkey grouping
  (`Ctrl+Alt+Shift+T` with previously-focused window, `…+G` ungroup),
  modifier-drag detection (foreground-only tracking, 250ms debounce,
  topmost-at-drop target), bar glued above active member and following
  its moves, groups dissolve on member close.

**Verified live:**
- Hotkey group: partner hidden, front shown, bar positioned exactly above
  active member (ext bounds −34px) ✅
- UIA tab-button click switches members (visibility swaps correctly) ✅
- Ungroup hotkey: both windows shown, bar hides ✅
- Drag grouping: with unambiguous topmost target, drop groups correctly
  (partner hidden) ✅; with crowded drop zones it groups with the actual
  topmost window under the drop point (VS Code observed) — z-order-first
  selection implemented from that finding.
- Bugs found+fixed same sprint: bar self-activation hid itself
  (`SW_SHOWNOACTIVATE` + ignore own-process fg events); animated
  background windows (desktop pet) false-triggering drag tracking
  (foreground-only); transient IME windows polluting previous-window
  tracking and group eligibility (`IsGroupable` guards).
- Pending (Sprint 5 audit): UWP/Chrome live grouping, multi-monitor/DPI bar.

**Next:** Sprint 5 — Polish Pass + Audit (final sprint before v1.0).

---

## 2026-12-16 — Sprint 3: One-click Workspaces → v0.3.0 `.exe`

**Goal:** Capture/restore full layouts; persist settings/profiles safely.

**Built:**
- Core.Config: `AppSettings`/`SettingsStore`, `ProfileStore` (envelope
  `{schemaVersion, workspaces}`), atomic writes, corrupt fallback with
  `.bak` backup, schema-version handling (docs/architecture/04).
- Core.Workspaces: `WindowEnumerator` (UWP-cloaked/toolwindow/shell/own
  filtering; minimized windows excluded from capture after live finding),
  scoring `WindowMatcher` (path+title additive; ApplicationFrameHost
  title-based matching), `LaunchHints` (Electron `--new-window`, UWP URIs),
  `WindowMover` (border compensation + cross-monitor double-`SetWindowPos`),
  `WorkspaceService` (two-phase restore: title-evidence matches → launch
  fresh via tracker CREATE events (8s) → path-only fallback; opt-in
  close-unlisted, default off). Tracker gained `EVENT_OBJECT_CREATE`.
- App: `Ctrl+Alt+1..9` restore, `Ctrl+Alt+Shift+S` quick-capture, tray
  workspace menu, Settings workspace section (name/capture/combo/reuse
  toggle), settings persistence wired to focus state changes. 72 tests.

**Verified live:**
- Capture via Settings UI: `profiles.json` entries byte-match independently
  measured extended-frame bounds for both test Notepads ✅
- Mutate (move one, close the other, spawn unrelated) → `Ctrl+Alt+1`:
  moved window restored **exact** (±0px), closed window relaunched and
  placed exact ("9 placed (1 newly launched)" incl. 5 VS Code windows
  matched by path+title), unrelated window untouched bit-exact ✅
- Persistence: scope→PerMonitor + opacity 50→60 via UI Automation survive
  restart (settings.json + log "Loaded … scope=PerMonitor opacity=60%") ✅
- Corrupt `profiles.json` → WARN recovery, `.bak` preserved, daemon alive ✅
- Pending rows (honest): mixed-DPI dual monitor (single-monitor machine),
  Chrome (not installed), elevated/UIPI + live UWP launch (matcher
  unit-tested) — all rolled into Sprint 5 audit matrix.

**Next:** Sprint 4 (V2 tabs, scope decision) then Sprint 5 polish+audit (owner-requested final sprint, added to roadmap).

---

## 2026-12-16 — Sprint 2: Focus Mode dimming → v0.2.0 `.exe`

**Goal:** Dim everything except the focused window — Spotlight + Per-monitor
scopes, popups/shell UI never dimmed, zero click interception.

**Built:**
- Core: `MonitorQueries` (`EnumDisplayMonitors` + `MONITORINFOEXW` via
  CsWin32 with pinned EX struct), pure `FocusGeometry` (virtual-screen union,
  monitors-to-dim, fade steps), `ForegroundClassifier` (shell/own suspension),
  `GetRootOwner`, overlay alpha/Z-order helpers. 45 unit tests (23 new).
- App: `DimOverlayWindow` (borderless, layered, click-through) +
  `FocusController` (generation-guarded ~120ms fades, spotlight sandwich via
  `PlaceBehindWindow` behind `GA_ROOTOWNER`, per-monitor overlays),
  `Ctrl+Alt+F`, tray check-item, Settings scope/opacity controls.

**Verified live (SendInput hotkeys + Win32 readback + screenshots):**
- Spotlight: overlay covers virtual screen exactly, alpha settles 128,
  adjacent-below active window in enum z-order on *both* foreground switches
  (delta=1), back window luminance halves (239→119) ✅
- Owned popup: stays above overlay in z-order (popup < overlay < owner) ✅
- Shell: Win key → `CoreWindow`/"Search" (SearchHost.exe) suspends dim
  (overlay hidden, alpha 0), Esc + refocus resumes; classifier fixed from
  live evidence (titled CoreWindow must exclude; UWP frames are
  `ApplicationFrameWindow`) ✅
- Click-through: click covered by overlay activates window behind ✅
- Per-monitor on this single-monitor machine: correctly shows no dim
  (overlays exist, alpha 0); selection logic unit-tested. Multi-monitor
  live row pending hardware.
- Idle after Sprint 2: ~162 MB WS / ~94 MB private (overlays created).

**Bugs found by verification (fixed same sprint):**
- Startup crash: `Slider` RangeBase assignment from embedded PRI throws
  (unpackaged single-file) — replaced Slider with −/+ stepper buttons.
- Classifier missed titled Search host — fixed + regression tests.

**Next (Sprint 3):** One-click Workspaces + persisted settings/profiles.

---

## 2026-12-15 — Sprint 1: Tray daemon + pinning MVP → v0.1.0 `.exe`

**Goal:** First runnable app: pin any window (`Ctrl+Alt+T`), ghost it
(`Ctrl+Alt+G`), ship a single-file exe.

**Built:**
- Solution: WinUI 3 app (x64-only, unpackaged: `WindowsPackageType=None` +
  `WindowsAppSDKSelfContained=true` — required for a runnable single-file
  exe on Windows App SDK 2.7; verified via a throwaway probe app first),
  `.Core` library (CsWin32 `PInvoke` from root `NativeMethods.txt`,
  `SetWinEventHook` tracker, `PinService`/`GhostService`, border math,
  hotkey parsing), xUnit tests (22).
- Tray via WinForms `NotifyIcon` through a bare `FrameworkReference`
  (`<UseWindowsForms>` conflicts with WinUI XAML, MC6000); hidden Settings
  window hosts `RegisterHotKey`; single-instance mutex; `%AppData%` file log;
  graceful Exit restores every pinned/ghosted window.

**Verified (automated, real keystrokes via SendInput + Win32 readback):**
- Notepad, VS Code (Electron), File Explorer, Windows Terminal: pin
  (`WS_EX_TOPMOST` set) → ghost (`WS_EX_LAYERED|WS_EX_TRANSPARENT`, alpha 128)
  → unghost (styles restored) → unpin (topmost cleared), all ✅.
- Native tint: screenshot perimeter of pinned Notepad is RGB(255,176,0)
  (2,534 samples), absent after unpin. Note: `DwmGetWindowAttribute` query
  for border colour returns `E_INVALIDARG` on this build (26300) — the
  `Set` call's success + screenshot are the evidence. Frameless windows
  (VS Code) don't render the DWM tint; pinning still works.
- Ghost click-through: click on ghosted front window activated the window
  behind it ✅. Second instance exits immediately (code 0) ✅. Exit button
  (UI Automation invoke): process exits, pinned window restored ✅.
- Settings window screenshot-checked; stale-pin prune added after a
  transient shell flyout lingered in the list.
- Tests: 22/22 pass (caught + fixed a right/bottom-edge sign bug in border
  compensation before first publish).

**Measurements (ADR-0001 gate):** exe 338,809,548 bytes (~323 MiB);
idle ~154 MB working set / ~87 MB private (blank WinUI probe: ~144 MB WS —
so our daemon adds little over the framework floor). Decision: stay on
.NET/WinUI 3; track package-surface trimming (AI/ML/Widgets/Search/WebView2
pulled by the WASDK meta-package) as optimisation backlog. Chrome matrix
row pending (not installed here); elevated-window row pending manual UAC test.

**Next (Sprint 2):** Focus Mode dimming (see roadmap).

---

## 2026-12-15 — Sprint 0: Project bootstrap (docs, repo, decisions)

**Goal:** Turn the idea blueprint into an executable plan: architecture suite,
root docs/hygiene, public GitHub repo — before writing any code.

**Decisions locked (see ADRs):**

- Repo: `windows-workspace-manager` (public), display name *Windows Workspace Manager*.
- Stack: **C# / .NET 10 / WinUI 3** + CsWin32, tray daemon, event-driven via
  `SetWinEventHook` ([ADR-0001](docs/architecture/adrs/0001-tech-stack.md)).
  Rust/Tauri was the alternative: smaller RAM/exe, but much heavier Win32
  interop for this feature set (hooks, DWM, DPI, overlays) — revisit only if a
  Sprint 0/1 spike proves .NET idle RAM unacceptable.
- Packaging: single-file self-contained `.exe` ([ADR-0002](docs/architecture/adrs/0002-packaging-and-distribution.md)).
- License: MIT.

**Created:**

- Architecture suite in `docs/architecture/` (overview, modules, Win32 interop,
  data/config, UI/UX, packaging, testing, risks, `sprint-roadmap.md`, ADRs).
- `README.md`, `AGENTS.md` (sprint loop: plan+scope → implement → test+verify →
  commit+push), this `WORKLOG.md`, `CHANGELOG.md`.
- Hygiene: `.gitignore` (.NET/WinUI), `.gitattributes`, `.editorconfig`,
  `LICENSE`, CI workflow stub, issue/PR templates.
- Public GitHub repo `jamesdileva/windows-workspace-manager`, initial commit pushed.
- Local folder renamed `windows workspace + windows manager` →
  `windows-workspace-manager` (contents moved; the old empty folder may remain
  locked by the open session — delete it after closing).

**Verified:** `gh`/`git`/`.NET 10 SDK` present; GitHub auth OK as `jamesdileva`;
OpenCode already at `v1.19.6`. Repo files confirmed on GitHub after push.

**Next (Sprint 1):** Solution + WinUI 3 tray shell, `RegisterHotKey`,
`Ctrl+Alt+T` pinning + `Ctrl+Alt+G` Ghost mode, first single-file `.exe`.
Exit criteria in `docs/architecture/sprint-roadmap.md`.

---

*Template for future entries:*

```
## YYYY-MM-DD — Sprint N: <title>
Goal: …
Changed: …
Verified: … (tests run + manual matrix rows)
Known gaps: …
Next: …
```
