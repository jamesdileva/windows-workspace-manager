# ADR-0002 — Packaging: single-file self-contained `.exe` via GitHub Releases

- **Status:** Accepted (2026-12-15, Sprint 0)

## Context

End users of a tray utility expect: download one exe, double-click, done.
Options were a self-contained single-file exe, a framework-dependent exe
(needs .NET 10 Desktop Runtime preinstalled), or an MSIX installer.

## Decision

Ship **one self-contained single-file `win-x64` exe** per GitHub Release
(see `06-packaging-and-releases.md` for the publish command and checklist).
Unpackaged WinUI 3 (no MSIX identity required at runtime).

## Consequences

- ✅ Zero prerequisites (runtime bundled); portable; easy SHA-256 published
  alongside. ❌ Larger download (~150–200 MB self-contained; measure actual
  size at Sprint 1 and record in `WORKLOG.md`).
- Trimming off by default (WinUI 3 reflection); revisit only behind the
  manual matrix.
- Unsigned until post-MVP signing decision — SmartScreen warning documented
  in release notes. Signing keys never committed (`*.pfx` gitignored).
- A second artefact (MSIX or framework-dependent) may be added later if size
  becomes real user friction; it must not replace the exe-first story without
  a superseding ADR.
