# ADR-0003: Server state in TanStack Query

- **Status:** Accepted
- **Date:** 2026-11-16

## Context

Almost all data comes from the API. It needs caching, refetching, loading and error states, and
updates after mutations.

## Decision

- All server data goes through TanStack Query. There is no global store (Redux, Zustand).
- Each slice keeps plain request functions and its query-key factory in `api/`
  (e.g. `events/api/events-api.ts`, `events/api/event-keys.ts`), and one hook per use case in
  `hooks/` (`useEvents`, `useEvent`, `useCreateEvent`, `useEditEventStatus`). Pages and
  components call only these hooks, never `useQuery`/`useMutation` directly.
- Query keys are defined in each feature's `api/` directory. They cover event lists/details, alerts, health, early-warning episodes, report histories, and individual report versions.
- `eventKeys.lists()` invalidates every cached event list at once.
- Mutations update the detail cache with `setQueryData` and invalidate the lists.
- TanStack Query Devtools are mounted in `app/providers.tsx` (development builds only).
- UI state (filters, page) lives in the URL (ADR-0006); local state in `useState`.

## Consequences

- \+ No hand-written fetch/loading/cache code.
- − Query keys must stay consistent; they are defined only in `api/`.
