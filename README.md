# Production Machine Log and Alert Monitoring System

[![CI](https://github.com/wrobel-radoslaw/system-monitorowania-logow-i-alertow/actions/workflows/ci.yml/badge.svg)](https://github.com/wrobel-radoslaw/system-monitorowania-logow-i-alertow/actions/workflows/ci.yml)

Full-stack web application for collecting, triaging, and monitoring synthetic log events from simulated production machines. The system ingests events, persists them in PostgreSQL, supports operator status workflows, dispatches webhook alerts, detects sustained warning patterns, and generates versioned AI diagnostic reports.

All machine data is synthetic and is generated for `press-01`, `lathe-02`, `cnc-03`, and `conveyor-04`. The application does not connect to physical PLC/SCADA hardware or factory networks. Synthetic scenarios verify software behavior and detection rules; they do not demonstrate failure prediction on real physical machinery.

[Architecture](#architecture) · [Quick start](#quick-start) · [Event generator](#event-generator) · [Early warnings and AI reports](#early-warnings-and-ai-reports) · [Ollama chat](#contextual-chat-with-ollama) · [Tests and CI](#tests-and-ci)

## Capabilities

- **Event ingestion and triage:** create, filter, paginate, inspect, and update events. Event status transitions use optimistic concurrency; stale updates return `409 Conflict`.
- **Critical alerting:** `ERROR` and `CRITICAL` events create `ERROR_CRITICAL` alerts. A background dispatcher sends webhook payloads asynchronously, persists delivery state, retries transient failures, and recovers claimed work after a restart.
- **Deterministic early warning:** a per-machine statistical detector evaluates closed 60-second UTC windows and opens an episode after two consecutive threshold breaches.
- **Versioned AI diagnostics:** an asynchronous worker sends a bounded evidence snapshot to an OpenAI-compatible Chat Completions endpoint. Strict JSON validation and failure isolation keep model output separate from backend-computed facts.
- **Contextual chat API:** `POST /api/chat` sends conversation history and a read-only database snapshot to a local Ollama instance for operational Q&A.
- **Local verification tooling:** deterministic telemetry scenarios, a configurable webhook receiver stub, API integration tests, frontend tests, repository contract checks, and browser E2E tests.

## Architecture

| Component | Technology | Responsibility |
|---|---|---|
| Backend | ASP.NET Core Minimal APIs, .NET 10, EF Core 10, Npgsql, Swashbuckle | REST API, validation, persistence, alerting, early-warning detection, AI adapters |
| Database | PostgreSQL 16 | Events, alerts, early-warning episodes, and versioned reports |
| Frontend | React 19, TypeScript, Vite, TanStack Query | Operator dashboard, event triage, alerts, and early-warning reports |
| Webhook stub | Python standard library | Local HTTP receiver for delivery and retry verification |
| Event generator | Python standard library | Deterministic and randomized synthetic telemetry scenarios |
| Runtime | Docker Compose, Nginx | Local multi-container execution |
| CI | GitHub Actions | Contract and component checks, backend coverage artifact, Compose smoke test, browser E2E |

The API applies EF Core migrations automatically at startup. The four persisted domain tables are `events`, `alerts`, `early_warning_episodes`, and `early_warning_reports`.

The API contract is maintained in [`docs/openapi.yaml`](docs/openapi.yaml). System scope, architecture, responsibilities, and milestones are in [`docs/PROJECT_OVERVIEW.md`](docs/PROJECT_OVERVIEW.md). AI design and limitations are documented in [`docs/ai-usage.md`](docs/ai-usage.md). The local end-to-end verification procedure is in [`docs/DEMO_SCENARIO.md`](docs/DEMO_SCENARIO.md).

## Quick start

Requirements: Docker with Docker Compose v2. Python 3.12+, .NET 10 SDK, and Node 22 are needed only when running the corresponding tools outside containers.

1. Create a local environment file and set a non-empty development database password:

   ```bash
   cp .env.example .env
   ```

   Keep `.env` local. It is ignored by Git. Leave `AI_API_KEY` empty unless AI report generation is configured, and never commit or print credentials.

2. Build and start the application:

   ```bash
   docker compose up --build -d
   docker compose ps
   ```

   Compose runs PostgreSQL, API, frontend and the webhook stub. Wait for `db`, `api`, and `webhook-stub` to report `healthy`.

3. Open the local services (default ports):

   | Service | URL |
   |---|---|
   | Operator UI | http://127.0.0.1:5173 |
   | API health | http://127.0.0.1:5136/api/health |
   | Swagger UI | http://127.0.0.1:5136/swagger |
   | Captured webhook requests | http://127.0.0.1:8090/requests |

   `GET /api/health` returns `200` when the API can reach PostgreSQL and a non-2xx response (`503`) when the database is unavailable.

The published API, frontend, and webhook-stub ports bind to loopback by default. Configure `API_PORT`, `FRONTEND_PORT`, and `WEBHOOK_STUB_PORT` in `.env`. Docker assigns the PostgreSQL host port; inspect it with `docker compose port db 5432`.

Stop the stack with `docker compose down`. Add `-v` only when you intend to permanently delete the PostgreSQL volume and its data.

## Event generator

The generator runs in its own Compose profile and requires no host Python installation:

```bash
docker compose --profile generator run --rm event-generator --send --scenario critical-once
docker compose --profile generator run --rm event-generator --send --count 10 --interval 1
```

`critical-once` sends one controlled `CRITICAL` event for `press-01` by default. The resulting alert is available from `GET /api/alerts`, and its webhook request appears at `http://127.0.0.1:8090/requests`.

The generator can also run directly with Python. Main options are:

| Option | Purpose |
|---|---|
| `--send` | POST events to `{API_URL}/api/events` instead of writing JSON to stdout |
| `--count N` | Number of events to generate |
| `--scenario` | `random`, `critical-once`, `normal`, `warn-spike`, or `gradual-degradation` |
| `--machine` | Target machine for a controlled scenario |
| `--seed` | Reproducible scenario seed |
| `--start` | First scenario timestamp (ISO 8601 with a time zone) |
| `--with-event-id` | Include an optional `eventId` in generated requests |
| `--interval S` | Delay between HTTP sends |
| `--forever` | Send random events continuously (requires `--send`) |
| `--ground-truth FILE` | Write scenario metadata to a separate JSON file; it is not sent to the API |
| `--output FILE` / `-o FILE` | Write generated payloads to a file |
| `--api-url URL` | Override the API base URL; otherwise use `API_URL` or `http://127.0.0.1:5136` |

Sample payloads are in [`fixtures/events.sample.json`](fixtures/events.sample.json). The gradual-degradation fixture and its ground truth are in [`fixtures/gradual-degradation.json`](fixtures/gradual-degradation.json).

## Webhook receiver stub

[`tools/webhook-stub/webhook_stub.py`](tools/webhook-stub/webhook_stub.py) is a local HTTP receiver used to verify delivery behavior without calling a public webhook service:

- `POST /webhook` stores the received JSON payload and returns the status configured by `WEBHOOK_STUB_RESPONSE_STATUS` (default `200`).
- `GET /requests` returns captured requests; `DELETE /requests` clears them.
- `PUT /config/response-status` changes the response at runtime, for example to `400` or `503`.
- `GET /health` is the Compose health check.

The stub is published on `WEBHOOK_STUB_PORT` (default `8090`). Follow its output with `docker compose logs -f webhook-stub`. See [`docs/generator-and-webhook-stub.md`](docs/generator-and-webhook-stub.md) for generator flags, scenarios, and stub details.

## Early warnings and AI reports

The detector evaluates closed 60-second UTC windows independently for each machine. It uses five preceding complete baseline windows and freezes the threshold when an episode opens:

```text
threshold = max(baseline + 2, baseline * 1.5)
```

An episode is opened after two consecutive windows exceed the threshold. Incomplete history is represented explicitly as `INSUFFICIENT_DATA`; it is not treated as confirmed degradation. The Reports views consume live backend data from `GET /api/early-warnings` and `GET /api/early-warnings/{episodeId}/reports`, show backend evidence separately from AI narrative, and support report-version selection.

AI diagnostic reports are generated asynchronously through an OpenAI-compatible Chat Completions endpoint. Configure these variables in `.env`:

- `AI_ENDPOINT`: provider Chat Completions URL.
- `AI_MODEL`: provider model identifier.
- `AI_API_KEY`: provider key; empty by default.
- `AI_TIMEOUT_SECONDS`: request timeout in seconds (default `90`).

Without a complete AI configuration, reports use `UNAVAILABLE`. Provider errors, timeouts, or invalid JSON produce `GENERATION_FAILED`. Neither state blocks event ingestion, `ERROR`/`CRITICAL` alert creation, or webhook delivery. Only a schema-valid `READY` report contains generated narrative fields (`summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`). Backend metrics, timestamps, thresholds, and `sourceEventIds` remain authoritative. See [`docs/ai-usage.md`](docs/ai-usage.md) for the full safeguards and limitations.

## Contextual chat with Ollama

`POST /api/chat` provides a separate synchronous Q&A endpoint backed by a local Ollama instance. Configure `OLLAMA_URL`, `OLLAMA_MODEL`, and `OLLAMA_TIMEOUT_SECONDS` in `.env`. The defaults target Ollama on the Docker host and model `qwen3:8b`.

The request accepts 1 to 30 `user`/`assistant` messages, up to 4,000 characters each, and requires the last message to be from the user. The backend adds a read-only snapshot containing up to 10 active early-warning episodes, 20 recent alerts, and event counts by severity for the previous 24 hours. Upstream failures return `503 Service Unavailable`.

The `/ai/assistant` frontend page remains a local mock experience; it does not currently call `POST /api/chat`. The backend endpoint can be exercised independently through Swagger or an HTTP client.

## Tests and CI

Run the repository-level checks from the root:

```bash
python -m unittest discover -s tests -v
docker compose config --quiet
```

Run the component checks when the relevant SDKs are installed:

```bash
cd frontend && npm ci && npm test && npm run build
cd ..
dotnet test tests/api-integration/ApiIntegrationTests.csproj -c Release
```

The API integration suite uses `WebApplicationFactory`, Testcontainers PostgreSQL, and HTTP stubs for AI providers. Browser E2E tests are `tests/e2e/test_critical_flow.py` and `tests/e2e/test_early_warning_flow.py`; they require the Compose stack, Playwright dependencies, and `E2E_REQUIRED=1`.

GitHub Actions runs the `components`, `compose`, `generator`, `frontend`, `backend`, and `e2e-smoke` jobs for pull requests and pushes to `main`. Backend coverage is uploaded as an informational artifact, without a percentage gate. CI uses a controlled HTTP AI stub and does not require production credentials, deploy the application, or publish images.

## Repository structure

- `backend/`: .NET API, EF Core models and migrations, webhook dispatcher, early-warning detector, and AI services.
- `frontend/`: React operator interface, API data layer, component tests, and architecture decision records.
- `tools/event-generator/`: standard-library Python telemetry generator.
- `tools/webhook-stub/`: standard-library Python webhook receiver.
- `fixtures/`: sample event payloads and deterministic scenario ground truth.
- `tests/`: repository tests, generator/stub tests, API integration tests, and browser E2E tests.
- `docs/`: OpenAPI contract, system overview, AI architecture, verification runbook, and historical M2 verification record.

Release reference: `v1.0.0`. Contribution workflow: [`CONTRIBUTING.md`](CONTRIBUTING.md).
