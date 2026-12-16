# Sprint Roadmap — Windows Workspace Manager

**Workflow for every sprint:** Plan + scope → Implement → Test + verify →
Commit + push (see `AGENTS.md`). A sprint starts by filling in its scope and
exit criteria here; it ends only when they are verified and logged in
`WORKLOG.md`.

Stack for all sprints: **C# / .NET 10 / WinUI 3**, tray daemon, CsWin32,
single-file self-contained `.exe` per release (ADRs 0001–0002).

---

## Sprint 0 — Bootstrap (docs, repo, decisions) ✅ Done 2026-12-15

**Scope:** architecture suite, `README`/`AGENTS`/`WORKLOG`, hygiene files,
public GitHub repo. No code.

**Exit criteria:**
- [x] Architecture suite + this roadmap committed and pushed
- [x] Public repo `jamesdileva/windows-workspace-manager` exists with MIT license
- [x] Stack/packaging/license decisions recorded as ADRs

## Sprint 1 — Core daemon & pinning MVP → first `.exe`

**Goal:** A tray app you can actually run: pin any window, ghost any pinned
window. Ship the first single-file exe.

**In scope:**
- Solution + WinUI 3 shell: tray icon/menu, Settings stub, `app.manifest`
  (`PerMonitorV2`), exit cleanly unhooks everything
- CsWin32 `NativeMethods.txt`; `WindowTracker` via `SetWinEventHook`
- `RegisterHotKey`: `Ctrl+Alt+T` pin toggle — `HWND_TOPMOST` +
  `DWMWA_BORDER_COLOR` highlight (Win10 overlay fallback), topmost-war
  re-assert; `Ctrl+Alt+G` Ghost (layered, `WS_EX_TRANSPARENT`, ~50% opacity)
- `dotnet publish` single-file self-contained exe; CI build+test on Windows
- Unit tests for border-compensation math + hotkey parsing

**Out of scope:** Focus Mode, workspaces, roll-up/peeks, run-at-logon.

**Exit criteria:**
- [ ] `Ctrl+Alt+T/G` work on VS Code, Chrome, Explorer, Terminal (manual matrix)
- [ ] Pinned window stays topmost; unpin restores border/default Z-order
- [ ] Ghost clicks pass through to the window behind
- [ ] Idle RAM + exe size measured and recorded in `WORKLOG.md` (ADR-0001 gate)
- [ ] Single-file exe published (release or artifact), smoke-run clean-profile
- [ ] `dotnet test` green in CI

## Sprint 2 — Focus Mode dimming

**Goal:** Dim everything except what you're working on — monitor-level first,
spotlight second.

**In scope:**
- Click-through layered overlays (`WS_EX_TRANSPARENT|WS_EX_LAYERED|WS_EX_NOACTIVATE`)
- `EVENT_SYSTEM_FOREGROUND` switching with ~120ms fade; `GA_ROOTOWNER`
  tracking so popups/menus stay lit; Start Menu/Alt-Tab/taskbar suspension
- Settings: opacity, scope (per-monitor vs spotlight), toggle hotkey

**Out of scope:** Workspaces, tabs.

**Exit criteria:**
- [ ] Dim follows foreground across monitors; popups/dialogs never dimmed
- [ ] Start Menu/Alt-Tab usable & un-dimmed while Focus Mode is on
- [ ] No click interception anywhere (verified with overlapping windows)
- [ ] Manual matrix rows for popups + shell UI ticked in `WORKLOG.md`

## Sprint 3 — One-click Workspaces

**Goal:** Capture/restore full window layouts across monitors and DPI scales.

**In scope:**
- Capture: enumerate windows (exe path, title regex, monitor, visual bounds
  with border compensation) → `profiles.json` (`schemaVersion: 1`, `04`)
- Restore: reuse-vs-fresh toggle, launch + wait-for-HWND (5–8s timeout),
  double-`SetWindowPos` DPI handling, UWP/Electron matching, graceful UIPI
  failures with one summary warning
- Tray quick-launch list + `Ctrl+Alt+1..9` restore + capture hotkey

**Out of scope:** `closeUnlistedWindows` default-on behaviour (stays opt-in),
cloud sync, tabs.

**Exit criteria:**
- [ ] Layout restores flush (zero gaps) on single + mixed-DPI dual monitor
- [ ] Electron/UWP/elevated cases behave per `08` (R1–R5) — matrix ticked
- [ ] Profile round-trips through migrations tests; corrupted-file fallback works
- [ ] No unrelated windows closed on restore (default settings)

## Sprint 4 (V2) — Universal App Tabs

**Goal:** Group arbitrary apps under one virtual tab bar. No `SetParent`
(ADR-0003).

**In scope:**
- Modifier-drag (`Ctrl`/`Alt`) group detection; floating bar synced to the
  active window's bounds via `LOCATIONCHANGE`
- Hide/minimise inactive group windows; synchronise move/resize across group

**Exit criteria:** TBD at sprint planning — must include Chrome/Electron/UWP
grouping without focus/DPI breakage, or the feature is cut to "nice-to-have".

---

## Future / backlog (unscheduled)

- Roll-up (window shade) + quick-peek thumbnails for pinned windows
- Run-at-logon toggle; optional elevation helper for moving admin windows
- Code signing / MSIX artefact if download friction warrants it
- Auto-update (only via new ADR)
