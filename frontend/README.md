# Frontend

React operator interface for the Production Machine Log and Alert Monitoring System.

**Stack:** React 19, TypeScript, Vite, React Router 7, TanStack Query, Tailwind CSS v4, Vitest, React Testing Library, MSW, ESLint, and Prettier.

Architecture decisions are recorded in [`adr/`](adr/), with a reusable template at [`adr/0000-template.md`](adr/0000-template.md).

## Run locally

Requires Node 22.

```bash
cd frontend
npm ci
cp .env.example .env   # PowerShell: Copy-Item .env.example .env
npm run dev            # http://localhost:5173
```

Restart the Vite dev server after changing `.env`.

| Variable | Behavior |
|---|---|
| `VITE_USE_MOCKS` | `true` enables MSW for views that define mock handlers; `false` disables browser mocks |
| `VITE_API_URL` | Leave empty in development. Vite proxies `/api` to `http://localhost:5136` |

The `Events`, `Alerts`, and `Reports` views use the live backend API. `VITE_USE_MOCKS` does not replace those production data paths with fake records.

## Scripts

| Command | Purpose |
|---|---|
| `npm run dev` | Start the Vite development server |
| `npm run build` | Run TypeScript checks and create a production build |
| `npm run preview` | Serve the production build locally |
| `npm test` | Run the Vitest suite once |
| `npm run test:watch` | Run Vitest in watch mode |
| `npm run lint` | Run ESLint, including feature-boundary rules |
| `npm run format` | Format files with Prettier |
| `npm run typecheck` | Run TypeScript checks only |

## Live API views

### Events

The Events view uses backend data for the event list, filters, pagination, details, creation, and status updates:

- `GET /api/events`: list, filter, and paginate events.
- `GET /api/events/{eventId}`: load the selected event details.
- `POST /api/events`: create an event.
- `PATCH /api/events/{eventId}/status`: submit the current `expectedStatus` and target status.

Allowed status transitions are `NEW` to `ACKNOWLEDGED` or `RESOLVED`, and `ACKNOWLEDGED` to `RESOLVED`. `RESOLVED` is terminal. A `409 Conflict` does not produce a speculative UI update; the page reports the conflict and refreshes the current event state.

The API does not currently expose a text-search parameter. Date, machine, severity, and status filters are mapped to the supported API query parameters.

### Alerts

The Alerts view uses `GET /api/alerts` and displays the linked event, machine, severity, rule, trigger time, delivery status, and attempt information. Delivery states are shown as `PENDING`, `SENT`, or `FAILED`.

### Reports and early warnings

The Reports views use the live early-warning API:

- `GET /api/early-warnings`: list episodes.
- `GET /api/early-warnings/{episodeId}`: load backend-computed facts and window evidence.
- `GET /api/early-warnings/{episodeId}/reports`: load version history.
- `GET /api/early-warnings/{episodeId}/reports/{version}`: load a selected version.

The list supports machine and status filters. Episode details separate deterministic backend evidence (baseline, threshold, window counts, rule metadata, timestamps, and `sourceEventIds`) from AI-generated narrative (`summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`). The view handles `INSUFFICIENT_DATA`, `UNAVAILABLE`, `GENERATION_FAILED`, pending generation, and ready reports, and supports switching between report versions.

The API polls episode details and report history so a newly generated version becomes visible without a page reload.

## Local mock views and backend chat endpoint

The Dashboard and the `/ai/*` Analysis screens currently use local demo data. The `/ai/assistant` screen generates local mock replies and is not wired to the backend chat endpoint.

The backend independently exposes `POST /api/chat`, which uses a local Ollama model and a read-only database snapshot. See [`../backend/README.md`](../backend/README.md) and [`../docs/ai-usage.md`](../docs/ai-usage.md) for its request contract and runtime configuration.

## Routes

| Path | Page |
|---|---|
| `/` | Redirect to `/dashboard` |
| `/dashboard` | Dashboard (local demo data) |
| `/events` | Live event explorer |
| `/events/:eventId` | Live event details |
| `/alerts` | Live alert feed |
| `/reports` | Live early-warning episode list |
| `/reports/:episodeId` | Live episode details and report history |
| `/raports`, `/raports/:episodeId` | Legacy redirects to `/reports` |
| `/ai/summaries`, `/ai/anomalies`, `/ai/root-cause`, `/ai/assistant` | Local AI Analysis demo views |
| `*` | Not found |

## Structure

```text
src/
  app/        providers, router, responsive application shell
  features/   dashboard, events, alerts, reports, and ai feature slices
  shared/     reusable UI, API client, hooks, and test utilities
  styles/     Tailwind entry point, design tokens, and design notes
```

Feature boundaries are enforced by ESLint:

- A feature imports another feature only through its public `index.ts`.
- `shared/` contains code used by multiple features and does not import from `app/` or `features/`.
- Server state is managed with TanStack Query; URL search parameters hold shareable filters and pagination state.
- Tests are colocated with the components and pages they cover.

Design tokens and responsive layout behavior are documented in [ADR-0008](adr/0008-design-tokens-theme-layout.md) and [`src/styles/log-monitor-design-handoff.md`](src/styles/log-monitor-design-handoff.md).
