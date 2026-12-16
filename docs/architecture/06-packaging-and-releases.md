# 06 — Packaging & Releases

Decision record: [ADR-0002](adrs/0002-packaging-and-distribution.md).

## Deliverable

Each release ships **one self-contained, single-file `win-x64` `.exe`** from
GitHub Releases — double-click to run, no installer, no runtime prerequisite,
no admin rights. Target command (wired up in Sprint 1):

```powershell
dotnet publish src/WindowsWorkspaceManager/WindowsWorkspaceManager.csproj `
  -c Release -p:Platform=x64 -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:PublishTrimmed=false
```

Size history: Sprint 1 shipped 338,809,548 bytes. Sprint 5 audit reduced
this with (a) single-file compression (`EnableCompressionInSingleFile`:
339 MB → 135 MB, smoke-verified) and (b) sub-package references
(`Microsoft.WindowsAppSDK.WinUI` + `.Foundation` instead of the meta
package, dropping AI/ML/Widgets/Search/WebView2 runtimes this app never
uses: → ~109 MB). First launch extracts the bundle (standard .NET
single-file caching applies).

Trimming (`PublishTrimmed`) is **off by default** — WinUI 3/XAML is
reflection-heavy; enable only behind a full manual verification pass. If exe
size becomes a complaint, evaluate MSIX or framework-dependent as a *second*
artefact, not a replacement.

## Versioning

- **SemVer** (`vMAJOR.MINOR.PATCH`), annotated git tags (`v0.1.0` …).
- Assembly/file version stamped from the tag at publish time; `CHANGELOG.md`
  follows Keep a Changelog and is updated in the release sprint.
- Pre-1.0: `0.x` sprints may break profile schema only via `schemaVersion`
  migrations (see `04`).

## Release checklist

1. `dotnet test` green + manual matrix rows for changed areas (`07`).
2. Publish single-file exe; smoke-run it on a clean-ish profile (no
   `%AppData%\WindowsWorkspaceManager` present).
3. Tag `vX.Y.Z`, create GitHub Release with exe + changelog excerpt.
4. Update `WORKLOG.md` with release evidence (file size, idle RAM snapshot).

## Signing

Unsigned for now (SmartScreen will warn — documented in release notes with
SHA-256 hashes). Code-signing certificate is a post-MVP decision; signing keys
must never enter the repo (`.gitignore` covers `*.pfx`). MSIX/auto-update is
explicitly deferred until after v1.0 feedback.

## CI

GitHub Actions (`.github/workflows/ci.yml`): build + test on `windows-latest`
for every push/PR once the solution exists (Sprint 1). Release publishing is a
manual/tag-triggered job, not per-commit.
