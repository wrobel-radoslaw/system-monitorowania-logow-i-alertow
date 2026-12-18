# Backend

ASP.NET Core Minimal API for the Production Machine Log and Alert Monitoring System. The service targets .NET 10 and uses Entity Framework Core 10, Npgsql, PostgreSQL 16, and Swashbuckle/OpenAPI.

## Runtime responsibilities

- Validate and persist machine events.
- Expose event listing, filtering, pagination, details, and status transitions.
- Create `ERROR_CRITICAL` alerts for `ERROR` and `CRITICAL` events.
- Dispatch webhook payloads asynchronously with bounded retry and restart recovery.
- Detect sustained per-machine `WARN` growth in closed UTC windows.
- Generate asynchronous, versioned AI diagnostic reports from backend-owned evidence.
- Provide contextual chat through a separate local Ollama adapter.

## Data model

EF Core manages four PostgreSQL tables:

| Table | Contents |
|---|---|
| `events` | Event identifier, machine, UTC timestamp, severity, code, message, and triage status |
| `alerts` | Alert/event references, rule, severity, trigger time, delivery status, attempt count, HTTP status, retry time, and claim lease |
| `early_warning_episodes` | Machine-level detection episode, frozen baseline and threshold, window metrics, rule metadata, and source event IDs |
| `early_warning_reports` | Versioned AI report state, evidence snapshot, validated narrative fields, and error details |

New events start with status `NEW`. Allowed transitions are `NEW` to `ACKNOWLEDGED`, `NEW` to `RESOLVED`, and `ACKNOWLEDGED` to `RESOLVED`. A status update includes `expectedStatus`; a stale or illegal transition returns `409 Conflict` without overwriting the current value.

The API applies pending migrations automatically during application startup through `Database.MigrateAsync()`. Automatic migration is skipped in the `Testing` environment so integration tests can control their database lifecycle.

## Configuration

Docker Compose loads the root `.env` file and maps the following settings into the API process:

| Compose variable | .NET configuration key | Purpose |
|---|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | `ConnectionStrings__DefaultConnection` | PostgreSQL connection |
| Internal Compose setting | `Webhook__Url` | Webhook destination; defaults to the local webhook stub |
| `AI_ENDPOINT` | `Ai__Endpoint` | OpenAI-compatible Chat Completions endpoint for diagnostic reports |
| `AI_MODEL` | `Ai__Model` | Diagnostic model identifier |
| `AI_API_KEY` | `Ai__ApiKey` | Optional provider bearer token |
| `AI_TIMEOUT_SECONDS` | `Ai__TimeoutSeconds` | Per-request timeout; default `90` seconds |
| `OLLAMA_URL` | `Ollama__Url` | Ollama base URL; default `http://host.docker.internal:11434` in Compose |
| `OLLAMA_MODEL` | `Ollama__Model` | Local chat model; default `qwen3:8b` |
| `OLLAMA_TIMEOUT_SECONDS` | `Ollama__TimeoutSeconds` | Chat request timeout; default `180` seconds |

When running the API directly, `.env` is not loaded automatically. Export the corresponding .NET configuration variables in the process environment or provide local, untracked configuration. Do not put credentials in source files or command history.

## Run outside Docker

Start PostgreSQL and the webhook stub from the repository root:

```powershell
docker compose up -d --wait db webhook-stub
docker compose port db 5432
```

Use the host and port printed by the last command when setting `ConnectionStrings__DefaultConnection`. Supply the database password through a local environment variable. Set `Webhook__Url` to `http://localhost:8090/webhook` when using the default stub port.

Then build and run the API:

```powershell
dotnet restore backend/backend.csproj
dotnet build backend/backend.csproj -c Release
dotnet run --project backend/backend.csproj --urls http://localhost:5136
```

Open Swagger UI at `http://localhost:5136/swagger`. The API health endpoint is `GET /api/health`: it returns `200` when PostgreSQL is reachable and `503` when the database is unavailable.

## HTTP API

The complete contract is [`../docs/openapi.yaml`](../docs/openapi.yaml). Main endpoint groups:

| Endpoint | Purpose |
|---|---|
| `GET /api/health` | API and database health |
| `POST /api/events` | Create an event; backend assigns `NEW` and generates `eventId` when omitted |
| `GET /api/events` | Filter and paginate events |
| `GET /api/events/{eventId}` | Retrieve one event |
| `PATCH /api/events/{eventId}/status` | Change triage status with optimistic concurrency |
| `GET /api/alerts` | Retrieve alerts and webhook delivery state |
| `GET /api/early-warnings` | List early-warning episodes |
| `GET /api/early-warnings/{episodeId}` | Retrieve episode facts and window evidence |
| `GET /api/early-warnings/{episodeId}/reports` | Retrieve report version history |
| `GET /api/early-warnings/{episodeId}/reports/{version}` | Retrieve one report version and its generation state |
| `POST /api/chat` | Ask the local Ollama-backed assistant using conversation history and a database snapshot |

## Webhook dispatch

`AlertDispatcherService` runs as a background service. It claims pending alerts using a persisted lease, increments the attempt counter, and sends the webhook outside the event-ingestion request. HTTP `429`, HTTP `5xx`, timeouts, and network failures are retryable, with delays of 5 and 30 seconds and a maximum of three attempts. Other HTTP `4xx` responses are terminal. Delivery state and retry metadata are stored in PostgreSQL so expired claims can be recovered after a process restart.

The API does not wait for webhook delivery before acknowledging `POST /api/events`. A webhook failure does not roll back an event or block alert creation.

## Early-warning detection and reports

`EarlyWarningDetectionService` processes each machine independently using closed 60-second UTC windows. It requires five preceding complete baseline windows with observed activity and two consecutive windows above the configured threshold:

```text
threshold = max(baseline average + 2, baseline average * 1.5)
```

The baseline and rule parameters are stored with the episode and are not recalculated from later degradation data. Incomplete baseline history is represented as `INSUFFICIENT_DATA`, with unknown baseline and threshold values returned as `null`.

`EarlyWarningReportQueue`, `AiReportWorker`, `AiReportsService`, and `EarlyWarningReportService` handle asynchronous report generation and versioning. The provider receives a bounded JSON evidence snapshot. The backend accepts only the expected fields: `summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`. It owns all telemetry metrics, timestamps, thresholds, and source event IDs. Unconfigured providers produce `UNAVAILABLE`; provider errors, timeouts, and invalid responses produce `GENERATION_FAILED`. Only `READY` represents a completed report.

## Contextual chat with Ollama

`POST /api/chat` accepts 1 to 30 `user`/`assistant` messages, each up to 4,000 characters, with a final `user` message. `OllamaChatService` adds a read-only database snapshot containing up to 10 active episodes, 20 recent alerts, and 24-hour event counts grouped by severity. It calls the configured local Ollama model, strips `<think>...</think>` reasoning blocks from the returned content, and returns `{ "reply": "..." }`. Invalid conversation history returns `400`; upstream failure, timeout, or malformed provider response returns `503 Service Unavailable`.

This endpoint is independent of the OpenAI-compatible provider used for asynchronous diagnostic reports.

## Tests

Run repository-level Python tests from the root:

```bash
python -m unittest discover -s tests -v
```

Run backend integration tests:

```bash
dotnet test tests/api-integration/ApiIntegrationTests.csproj -c Release --collect:"XPlat Code Coverage"
```

The API integration suite uses `WebApplicationFactory`, Testcontainers PostgreSQL, and controlled AI/Ollama HTTP handlers. CI publishes Cobertura coverage as an informational artifact; it does not enforce a percentage threshold.
