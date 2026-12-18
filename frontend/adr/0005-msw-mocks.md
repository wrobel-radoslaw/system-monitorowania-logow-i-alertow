# ADR-0005: MSW for mocks; fake data for pages without an API

- **Status:** Accepted
- **Date:** 2026-11-16

## Context

The frontend is built in parallel with the backend. Tests and local dev must work without it.

## Decision

- Each slice has `mocks/handlers.ts` (MSW), following `docs/openapi.yaml`.
- The same handlers serve tests (Node, `shared/test/server.ts`) and the browser
  (`shared/test/browser.ts`).
- Browser mocks run only when `import.meta.env.DEV && VITE_USE_MOCKS === 'true'` (`main.tsx`). The
  import is dropped from production builds.
- Dashboard and AI Analysis screens that do not have a live backend data path use static
  `mocks/fake-data.ts`; these modules are imported directly and are present in production builds.
- Events, Alerts, and Reports use the live backend API. Their tests stub HTTP responses inline;
  they do not switch these views to fake production data when `VITE_USE_MOCKS=true`.

## Consequences

- \+ Pages use the same API calls with mocks and with the real backend.
- \+ Tests check real HTTP behaviour (status codes, 409, ProblemDetails).
- − Mocks can drift from the backend; keep them in line with `openapi.yaml`.
- − Fake data must be removed once each real endpoint exists.
