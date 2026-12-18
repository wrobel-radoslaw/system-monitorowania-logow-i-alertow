# Project Overview

## Purpose

The Production Machine Log and Alert Monitoring System is a full-stack web application for ingesting and monitoring structured telemetry events from simulated production machines. It gives operators a central event explorer, status workflow, alert feed, deterministic early-warning detection, and versioned AI diagnostic reports.

The simulated machines are `press-01`, `lathe-02`, `cnc-03`, and `conveyor-04`. All telemetry is synthetic. The system does not connect to physical PLC/SCADA hardware or live factory networks, and synthetic test results do not prove failure prediction on real equipment.

## Architecture

| Layer | Implementation | Responsibility |
|---|---|---|
| API | ASP.NET Core Minimal APIs on .NET 10 | Event ingestion, query/filter APIs, status concurrency, alerts, early warnings, reports, and chat |
| Persistence | EF Core 10, Npgsql, PostgreSQL 16 | Four domain tables with automatic startup migrations |
| Web UI | React 19, TypeScript, Vite, TanStack Query, Nginx | Dashboard shell, Events, Alerts, and Reports views; light/dark theme |
| Telemetry tooling | Python standard library | Deterministic/random event generator and ground-truth output |
| Webhook verification | Python standard library | Configurable local HTTP receiver and request capture |
| Tests & CI | Python unittest, .NET integration tests, Vitest, Playwright, GitHub Actions | Contract, service, UI, integration, and end-to-end verification |

## Backend capabilities

- `events` stores event identity, machine ID, UTC timestamp, severity (`INFO`, `WARN`, `ERROR`, `CRITICAL`), code, message, and triage status (`NEW`, `ACKNOWLEDGED`, `RESOLVED`). Status changes use `expectedStatus` and return `409 Conflict` when the submitted state is stale or the transition is not allowed.
- `alerts` stores `ERROR_CRITICAL` alerts, delivery state, attempt count, last HTTP status, retry timestamp, and claim lease. Webhook delivery runs asynchronously with up to three attempts and restart recovery.
- `early_warning_episodes` stores the detector's per-machine episode facts, frozen baseline and threshold, window metrics, rule metadata, and source event IDs. Detection uses closed 60-second UTC windows, five preceding baseline windows, and two consecutive threshold breaches.
- `early_warning_reports` stores asynchronous, versioned AI report lifecycle state and validated narrative fields. Provider failures are isolated from core ingestion and alert delivery.
- `POST /api/chat` provides a separate local Ollama-backed Q&A endpoint using the caller's conversation history and a read-only database snapshot.

The canonical HTTP contract is [`openapi.yaml`](openapi.yaml). Runtime AI behavior and limitations are documented in [`ai-usage.md`](ai-usage.md).

## Frontend capabilities

The operator interface provides live `Events`, `Alerts`, and `Reports` views backed by the REST API. The Events workflow includes filtering, pagination, details, event creation, status changes, and conflict refresh. The Alerts view exposes webhook delivery state. Reports lists early-warning episodes and displays backend facts separately from AI-generated hypotheses and checks, with report version history.

The Dashboard and `/ai/*` Analysis screens are local demo views. The backend chat endpoint is implemented independently; the current `/ai/assistant` screen is not connected to it.

## Team responsibilities and contributions

| Team member | Role | Engineering contribution |
|---|---|---|
| **Radosław Wróbel** | Project Manager, DevOps & QA | Coordinated team workflow; set up Docker Compose and GitHub Actions CI, including the full-stack `e2e-smoke` job; built the synthetic telemetry generator (including `gradual-degradation` scenarios and ground truth) and configurable webhook stub; wrote the API integration, early-warning scenario, Playwright E2E, and repository hygiene test suites. Verified AI provider integration across OpenRouter and local Ollama, response schema validation, and failure isolation, and wrote the AI usage and local verification documentation (`docs/ai-usage.md`, `docs/DEMO_SCENARIO.md`, and `README.md`). |
| **Natalia Filak** | Backend Engineer (.NET 10 / PostgreSQL 16) | Designed and implemented the ASP.NET Core Minimal APIs, OpenAPI alignment, PostgreSQL/EF Core schema and automatic migrations, and the asynchronous webhook dispatcher with retry and restart recovery. Implemented the statistical early-warning detector, asynchronous versioned AI diagnostic report pipeline with strict JSON validation and failure isolation, and the local Ollama-backed `POST /api/chat` endpoint. |
| **Viktoriia Kaspryk** | Frontend Engineer (React 19 / TypeScript / Vite) | Built the React operator interface, responsive layout, light/dark theme tokens, TanStack Query data layer, live Events and Alerts views (including `409 Conflict` handling), and Vitest component tests. Implemented the Reports views for early-warning episodes and versioned AI reports, separating backend evidence from AI hypotheses and handling degraded AI states. |

## Delivery milestones

| Milestone | Dates | Technical outcome |
|---|---|---|
| M1 | 21 Oct - 4 Nov 2026 | Repository foundation, Docker Compose baseline, offline synthetic event generator, initial OpenAPI contract, and CI skeleton. |
| M2 | 4 - 18 Nov 2026 | Event ingestion and status workflow, asynchronous webhook dispatcher, HTTP generator mode, webhook receiver stub, live Events/Alerts views, and M2 end-to-end verification. |
| M3 | 18 Nov - 21 Dec 2026 | Webhook retry and restart resilience, statistical early-warning detection, asynchronous versioned AI reports, local Ollama contextual chat (`/api/chat`), live Reports view, full CI with Compose E2E smoke test, technical documentation, and the `v1.0.0` release. |

## Operational boundary

The repository provides a reproducible local software environment for synthetic telemetry. It does not provide PLC/SCADA integration, safety control, production deployment, authentication, or evidence of predictive-maintenance performance on real industrial equipment.
