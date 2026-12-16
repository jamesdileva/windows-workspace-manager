# Security Policy

## Posture

Windows Workspace Manager is a **local-only** tray utility: no accounts, no
network calls, no telemetry. Settings and workspace profiles are stored as
JSON under `%AppData%\WindowsWorkspaceManager\` on the user's machine.

It deliberately never uses kernel drivers or registry modifications, and
works (degraded gracefully) without administrator rights.

## Reporting a vulnerability

Please **do not** open a public issue for security problems. Use GitHub's
private vulnerability reporting on this repository
(*Security → Advisories → Report a vulnerability*), or contact the maintainer
via their GitHub profile. Include reproduction steps and affected version.

## Supported versions

Pre-1.0 (`0.x`): only the latest release/sprint build is supported.
