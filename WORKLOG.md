# Worklog — Windows Workspace Manager

Newest entries first. One entry per sprint (plus significant mid-sprint
decisions). Each entry: goal, what changed, how it was verified, what's next.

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
