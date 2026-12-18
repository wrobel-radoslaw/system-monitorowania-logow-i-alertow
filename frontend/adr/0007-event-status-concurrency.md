# ADR-0007: Event status changes with optimistic concurrency

- **Status:** Accepted
- **Date:** 2026-11-16

## Context

Events (logs) must not be edited. Operators only triage them. Two operators can act on the same
event at the same time.

## Decision

- The only write is `PATCH /api/events/{eventId}/status` with `{ expectedStatus, status }`.
  Statuses: `NEW`, `ACKNOWLEDGED`, `RESOLVED`.
- The backend updates the row only if the current status equals `expectedStatus`; otherwise it
  returns `409 Conflict`.
- Allowed moves (enforced by the backend, other pairs get 409): NEW -> ACKNOWLEDGED,
  NEW -> RESOLVED, ACKNOWLEDGED -> RESOLVED. RESOLVED is final. The UI
  (`events/components/StatusActions.tsx`) shows only these actions, none for RESOLVED.
- `useEditEventStatus` sends the status the UI shows as `expectedStatus`. No optimistic update:
  on 2xx the event from the response replaces the detail cache and the row in every cached list
  page; on 400 / 404 / 409 nothing changes and a plain message is shown. Buttons are disabled
  while the request runs.
- After a 409 the mutation fetches the latest event and updates the detail and list caches. If
  that refresh also fails, the UI exposes a separate refresh-failure state.

## Consequences

- \+ No lost updates, no locks.
- \+ Log content stays immutable.
- − The user has to retry after a conflict.
