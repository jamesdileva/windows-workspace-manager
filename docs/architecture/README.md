# Architecture Suite — Windows Workspace Manager

The single source of truth for *how this app is built and why*. If code and
docs disagree, fix one of them in the same commit — preferably via a new ADR.

| # | Document | What it answers |
|---|---|---|
| — | [sprint-roadmap.md](sprint-roadmap.md) | What ships when, sprint exit criteria |
| 01 | [system-overview](01-system-overview.md) | What the app is, goals/non-goals, runtime model |
| 02 | [modules-and-boundaries](02-modules-and-boundaries.md) | Project/assembly layout, layering rules |
| 03 | [win32-interop](03-win32-interop.md) | APIs used, CsWin32, DPI, border compensation |
| 04 | [data-and-config](04-data-and-config.md) | Profiles/settings JSON schema, storage, migration |
| 05 | [ui-and-ux](05-ui-and-ux.md) | Tray UX, hotkeys, windows, accessibility |
| 06 | [packaging-and-releases](06-packaging-and-releases.md) | Single-file `.exe`, versioning, releases, signing |
| 07 | [testing-and-verification](07-testing-and-verification.md) | Automated vs manual matrix, sprint gate |
| 08 | [risks-and-mitigations](08-risks-and-mitigations.md) | Known Win32 pitfalls and how each is handled |
| ADR | [adrs/](adrs/) | Decision log (template: `0001`) |

Source material: the original
[blueprint](../../windows-workspace-window-manager-blueprint.md). This suite
operationalises it; where they differ, the ADR explaining the difference wins.

**Reading order for a new contributor/agent:** this index → `sprint-roadmap.md`
→ `01` → `02` → `03`/`08` (before any Win32 code) → relevant module doc.
