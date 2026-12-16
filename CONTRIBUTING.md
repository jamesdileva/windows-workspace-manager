# Contributing

Thanks for helping build a free, lightweight Windows window manager.

## Workflow

This project runs on a fixed sprint loop (full rules in [`AGENTS.md`](AGENTS.md)):

1. **Plan + scope** in [`docs/architecture/sprint-roadmap.md`](docs/architecture/sprint-roadmap.md)
2. **Implement** inside the module boundaries in `docs/architecture/02-modules-and-boundaries.md`
3. **Test + verify** — `dotnet test` plus the manual matrix in
   `docs/architecture/07-testing-and-verification.md`
4. **Commit + push** — conventional commits (`feat:`/`fix:`/`docs:`/`chore:`),
   with `WORKLOG.md` and `CHANGELOG.md` updated

Read the [architecture suite](docs/architecture/README.md) first — especially
`03-win32-interop.md` and `08-risks-and-mitigations.md`. Almost every "obvious
quick fix" here (polling, `SetParent`, PID-based matching) is a known trap.

## Setup (from Sprint 1)

- Windows 10 22H2 / Windows 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

```powershell
dotnet build -c Release
dotnet test -c Release
```

## Ground rules

- No kernel drivers, no registry hacks, no telemetry — ever.
- Significant decisions need an ADR in `docs/architecture/adrs/`.
- Never commit `bin/`, `obj/`, user profiles, or signing keys.
