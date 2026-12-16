# Production Machine Log and Alert Monitoring System

[![ci](https://github.com/wrobel-radoslaw/system-monitorowania-logow-i-alertow/actions/workflows/ci.yml/badge.svg)](https://github.com/wrobel-radoslaw/system-monitorowania-logow-i-alertow/actions/workflows/ci.yml)

Local demonstrator for collecting events from production machines, displaying them on a dashboard, and alerting on failures. It operates exclusively on synthetic events (`press-01`, `lathe-02`, `cnc-03`, `conveyor-04`): there are no real machines, PLC controllers, or sensors, and tests on synthetic logs do not prove the prediction of failures in real physical machinery. Team project for the "Digitization of Production Systems" course.

[How it works](#how-it-works) · [Quick start](#quick-start) · [Generating events](#generating-events) · [Working on the API](#working-on-the-api-without-a-container) · [Early warning and AI](#early-warning-and-ai-reports) · [Demo scenario](#demo-scenario) · [Tests](#tests) · [Troubleshooting](#troubleshooting)

## How it works

```text
generator (Python) -> API (.NET 10) -> PostgreSQL 16 -> dashboard (React + Nginx)
                          |
                          +-> alert ERROR/CRITICAL -> webhook-stub (local receiver)
```

- An event has a severity of `INFO`, `WARN`, `ERROR`, or `CRITICAL` and a status of `NEW` -> `ACKNOWLEDGED` -> `RESOLVED`.
- An `ERROR` or `CRITICAL` event creates an alert (rule `ERROR_CRITICAL`), which the API sends to a webhook. Delivery is attempted up to 3 times, with retries after 5 s and 30 s. HTTP 5xx, HTTP 429, timeouts, and connection errors are retried; other responses (for example 400 or 404) are not. Delivery status: `PENDING`, `SENT`, `FAILED`.
- The early warning module detects a sustained increase in `WARN` counts per machine in closed 60 s windows and creates versioned narrative reports using an optional HTTP AI model.
- API contract: [`docs/openapi.yaml`](docs/openapi.yaml). AI architecture and limitations: [`docs/ai-usage.md`](docs/ai-usage.md). Step-by-step demo script: [`docs/DEMO_SCENARIO.md`](docs/DEMO_SCENARIO.md). Broader overview: [`docs/PROJECT_OVERVIEW.md`](docs/PROJECT_OVERVIEW.md).

**Status:** the dashboard `Events` view (list, filters, details, status change) and `Alerts` view use live data from the API. Early warning episodes and AI reports are inspected via the REST API / Swagger UI (`GET /api/early-warnings`, `GET /api/early-warnings/{episodeId}/reports`) and the early warning dashboard view. The repository does not contain a `LICENSE` file.

## Requirements

- Docker with Docker Compose v2 (full stack).
- Python 3.12+ (only for running the generator, E2E browser tests, and repository tests outside Docker).
- .NET 10 SDK (running the API outside Docker and the integration tests).
- Node 22 (working on the frontend outside Docker, see [`frontend/README.md`](frontend/README.md)).

## Quick start

The commands are the same in cmd, PowerShell, Git Bash, bash, and zsh. Run them in the repository root directory.

1. Copy `.env.example` to `.env` and set your own `POSTGRES_PASSWORD` in it (keep `AI_API_KEY` empty unless you want live AI report generation). The `.env` file is listed in `.gitignore`; do not commit it and never print secrets to logs.
2. Start the stack (the first build takes a few minutes). Compose runs PostgreSQL, API, frontend and the webhook stub:

   ```bash
   docker compose up --build -d
   docker compose ps
   ```

3. Wait until `db`, `api`, and `webhook-stub` show the `healthy` status, then open:

   | What | Address (default ports) |
   |---|---|
   | Dashboard | http://127.0.0.1:5173 |
   | API health | http://127.0.0.1:5136/api/health (`200` = API connected to the database, `503` = database unavailable) |
   | Swagger UI | http://127.0.0.1:5136/swagger |
   | Received webhooks | http://127.0.0.1:8090/requests |

4. Send events (see below) and view them in the `Events` and `Alerts` tabs.

Host ports (bound to `127.0.0.1` only) are set in `.env`: `API_PORT`, `FRONTEND_PORT`, `WEBHOOK_STUB_PORT`. The database host port is assigned by Docker and does not need configuration. To see the port currently mapped to the API, run `docker compose port api 8080`.

Stopping: `docker compose down` keeps the data. `docker compose down -v` **permanently deletes** the database volume.

## Generating events

The generator runs in a container, so it does not require Python on your machine:

```bash
docker compose --profile generator run --rm event-generator --send --scenario critical-once
docker compose --profile generator run --rm event-generator --send --count 10 --interval 1
```

`critical-once` sends a single `CRITICAL` event for `press-01`. Shortly afterwards, the alert is visible at `GET /api/alerts`, and the webhook payload is visible at `http://127.0.0.1:8090/requests`.

Main options (run `--help` for the full list):

| Option | Meaning |
|---|---|
| `--send` | send events to `POST {API_URL}/api/events` instead of printing them |
| `--count N` | number of events (default 10) |
| `--scenario` | `random`, `critical-once`, `normal`, `warn-spike`, `gradual-degradation` |
| `--machine` | machine used by the scenario (`press-01`, `lathe-02`, `cnc-03`, `conveyor-04`) |
| `--seed`, `--start` | repeatable output; `--start` sets the first timestamp (ISO 8601 with time zone) |
| `--with-event-id` | add an optional `eventId` (UUID) to each event |
| `--interval S` | pause in seconds between sends |
| `--forever` | periodic `random` mode without a limit on the number of events (requires `--send`) |
| `--ground-truth FILE` | write the scenario ground truth to a JSON file (not sent to the API) |
| `-o`, `--output FILE` | write the generated events to a file instead of stdout |
| `--api-url URL` | API address (default: `API_URL` environment variable, otherwise `http://127.0.0.1:5136`) |

Sample data is available in [`fixtures/events.sample.json`](fixtures/events.sample.json).

Webhook stub: [`tools/webhook-stub/webhook_stub.py`](tools/webhook-stub/webhook_stub.py) is a local receiver with these endpoints:

- `POST /webhook` receives alert payloads and answers with the status set in `WEBHOOK_STUB_RESPONSE_STATUS` (default `200`).
- `GET /requests` lists the received requests; `DELETE /requests` clears the list.
- `PUT /config/response-status` with body `{"status": 200}`, `{"status": 400}`, or `{"status": 503}` changes the response status at runtime.
- `GET /health` is the health check used by Compose.

The stub is exposed on `WEBHOOK_STUB_PORT` (default `8090`). To follow its logs, run `docker compose logs -f webhook-stub`.

Full details on the generator and the stub: [`docs/generator-i-stub.md`](docs/generator-i-stub.md).

## Working on the API without a container

When you want to run the backend with `dotnet run` (for example, for debugging) while keeping the database in Docker:

```bash
docker compose up -d --wait db webhook-stub
docker compose port db 5432
```

The last command prints the database address, for example `127.0.0.1:15432`. Stop the API container first if it is running (`docker compose stop api`), because it uses the same API port `5136`. Then run the backend with the database port and the password from `.env`:

```bash
dotnet run --project backend --ConnectionStrings:DefaultConnection="Host=127.0.0.1;Port=DB_PORT;Database=csp;Username=csp;Password=${POSTGRES_PASSWORD}" --Webhook:Url=http://localhost:8090/webhook
```

Replace `DB_PORT` with the port from `docker compose port db 5432` and set `POSTGRES_PASSWORD` in your shell to the value from `.env`. Keep the password free of `"` and `;`. EF Core migrations are applied automatically on startup. More: [`backend/README.md`](backend/README.md).

## Early warning and AI reports

For each machine, the API counts `WARN` events in full 60 s windows. An episode opens when 2 consecutive windows exceed the threshold `max(baseline + 2, baseline * 1.5)`, where the baseline is the average of the 5 preceding windows. Episodes are returned by `GET /api/early-warnings`, and their versioned reports by `GET /api/early-warnings/{episodeId}/reports`.

Demo (events must be newer than those already stored, so use a fresh database or a later `--start`):

```bash
docker compose --profile generator run --rm event-generator --send --scenario gradual-degradation --seed 7 --start 2026-12-20T08:00:00Z
```

Reports are generated asynchronously by a model called over HTTP (OpenAI Chat Completions-compatible API). This feature is **optional** and configured via environment variables in `.env`:

- `AI_ENDPOINT`: Chat Completions endpoint (default in `.env.example`: `https://openrouter.ai/api/v1/chat/completions`; also compatible with local endpoints such as Ollama).
- `AI_MODEL`: Model identifier (default in `.env.example`: `openrouter/free`).
- `AI_API_KEY`: Provider API key (empty by default; do not commit real keys or print them in logs).
- `AI_TIMEOUT_SECONDS`: Per-request HTTP timeout in seconds (default `90`).

Runtime behavior and safeguards:

- By default, `AI_API_KEY` in `.env` is empty. Everything else works, and reports have the `UNAVAILABLE` status.
- To enable live reports, set `AI_API_KEY` in `.env`, then run `docker compose up -d api`. Do not commit `.env` or expose keys in console output.
- Once a key is set, only sanitized episode evidence (machine identifier, `WARN` counts per window, frozen thresholds, and `sourceEventIds`) is sent to the configured model provider. Do not send confidential production data.
- The model response is strictly validated against a fixed JSON schema (`summary`, `hypotheses`, `recommendedChecks`, `dataLimitations`). A provider error, timeout, or invalid response sets the report to `GENERATION_FAILED` (`summary: null`) and never blocks event ingestion or `ERROR`/`CRITICAL` alert dispatch. Report statuses: `GENERATION_PENDING`, `GENERATING`, `READY`, `GENERATION_FAILED`, `UNAVAILABLE`.
- Backend metrics, timestamps, thresholds, and `sourceEventIds` cannot be altered by the AI model. All data is synthetic, so synthetic test runs do not prove that the method predicts failures of real machines. Full details: [`docs/ai-usage.md`](docs/ai-usage.md).

## Demo scenario

A complete walkthrough for both the baseline flow (`event -> list/filter -> status update -> alert -> local webhook receiver`) and the early warning + AI extension flow (`normal -> gradual-degradation -> early warning -> AI report v1 -> updated report v2 -> sourceEventIds`, plus `INSUFFICIENT_DATA` and AI unavailability handling) is documented in [`docs/DEMO_SCENARIO.md`](docs/DEMO_SCENARIO.md). Release tag `v1.0.0` marks the verified demonstration commit.

## Tests

```bash
dotnet test tests/api-integration/ApiIntegrationTests.csproj
python -m unittest discover -s tests -v
docker compose config --quiet
```

- The API integration tests use Testcontainers, so they require a running Docker daemon and the .NET 10 SDK.
- The browser E2E tests (`tests/e2e/test_critical_flow.py` and `tests/e2e/test_early_warning_flow.py`) require a running Compose stack on the default ports, the packages from `tests/e2e/requirements.txt`, and `E2E_REQUIRED=1`.
- On Linux and macOS the Python interpreter is usually called `python3`; use it instead of `python`.
- GitHub Actions (`ci`) validates OpenAPI and fixtures, builds and tests the backend (publishing an informational Cobertura coverage artifact without a blocking percentage gate), builds the frontend, and runs a secret-free Docker Compose smoke test with both E2E suites against a local HTTP AI stub on every pull request and push to `main`. It does not deploy the application or publish images.

## Troubleshooting

| Symptom | Cause and solution |
|---|---|
| `docker compose` fails with `Copy .env.example to .env and set POSTGRES_PASSWORD` | `.env` is missing or `POSTGRES_PASSWORD` is empty. Complete step 1 of the quick start. |
| `ports are not available` on startup | `API_PORT`, `FRONTEND_PORT` or `WEBHOOK_STUB_PORT` is used by another process. Set a different free port for it in `.env` and run `docker compose up -d` again. |
| `password authentication failed` (code `28P01`) in the API logs | The database password is applied only when the volume is first created, so changing `POSTGRES_PASSWORD` later does not update it. Restore the old password in `.env`, or change the password inside the existing database: `docker compose exec db psql -U csp -d csp -c "ALTER USER csp WITH PASSWORD 'new-password';"` and use the same value in `.env`. Alternatively, `docker compose down -v` deletes the database and its data. |
| `dotnet run` fails with a missing configuration error | `ConnectionStrings:DefaultConnection` or `Webhook:Url` is not set. Use the command from "Working on the API without a container". |
| The generator reports HTTP `409` | An event with the same `eventId` already exists. This happens when the same `--seed` and `--start` are used again. Change `--start`. |
| The `gradual-degradation` scenario creates no episode | Events with a `--start` earlier than the events already stored do not open an episode. Use a later `--start` or a fresh database. |
| `GET /api/health` returns `503` | The API cannot reach the database. Check `docker compose ps` and `docker compose logs db api`. |

## Repository structure

- `backend/`: API (ASP.NET Core, EF Core, migrations, webhook dispatcher, early warning, AI reports)
- `frontend/`: dashboard (React, TypeScript, Vite)
- `tools/event-generator/`: event generator (Python, standard library only)
- `tools/webhook-stub/`: local webhook receiver (Python, standard library only)
- `fixtures/`: sample data, including `events.sample.json` and `gradual-degradation.json`
- `tests/`: API integration tests, browser E2E tests, generator tests, repository hygiene tests
- `docs/`: API contract, AI usage documentation, and demo runbook

Contribution guidelines (branches, pull requests, reviews): [`CONTRIBUTING.md`](CONTRIBUTING.md).
