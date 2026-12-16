# ADR-0003 — Universal tabs: virtual tab bar, never `SetParent` reparenting

- **Status:** Accepted (2026-12-15, Sprint 0) — governs Sprint 4 (V2)

## Context

Grouping arbitrary apps into tabs has two shapes: (a) true reparenting with
`SetParent` after stripping caption/frame styles, or (b) a floating virtual
tab bar synced to the active window's bounds while inactive group members
are hidden/minimised.

## Decision

**Virtual tab bar / synchronised bounds.** No `SetParent` on foreign windows,
ever, without a superseding ADR.

## Rationale

Reparenting breaks keyboard focus, DPI scaling, and custom title-bar hit
testing in Chrome, Electron, UWP, and Office — exactly the apps users will
group. The virtual bar keeps each window a native top-level window: zero
broken input focus, works with elevated windows, never corrupts rendering.
Cost (accepted): slightly less "real tab" feel — the bar is a separate
window that must be kept glued to the active member via
`EVENT_OBJECT_LOCATIONCHANGE`.

## Consequences

- Sprint 4 scope is measured against the bar implementation; if even that
  proves janky in practice, tabs stay a cut feature rather than escalating
  to reparenting.
