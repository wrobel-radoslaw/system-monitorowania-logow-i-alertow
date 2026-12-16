# AI Usage, Early Warning Detection, and Verification

## 1. Two-Layer Architecture

The early warning extension separates deterministic anomaly detection from generative narrative reporting:

1. **Deterministic Statistical Rule (`ruleVersion: "1.0"`):**
   - Evaluates closed 60-second `WARN` event windows per `machineId` using event-time watermarks.
   - Computes `baselineWarnAverage` over 5 preceding full baseline windows and freezes `threshold = max(baselineWarnAverage + 2, baselineWarnAverage * 1.5)` once an episode opens.
   - Opens an episode (`OPEN`) when 2 consecutive closed windows exceed `threshold`.
   - Marks episodes lacking complete baseline history or containing data gaps as `INSUFFICIENT_DATA` (`baselineWarnAverage: null`, `threshold: null`).
   - Persists exact `sourceEventIds`, per-window metrics, `detectedAt`, and `lastUpdatedAt` in PostgreSQL (`EarlyWarningEpisodes`).

2. **LLM Narrative Report Layer (`EarlyWarningReports`):**
   - Runs asynchronously via an in-process background queue (`EarlyWarningReportQueue` + `AiReportWorker`) and consumes only the serialized backend evidence snapshot (`EvidenceJson`) for a detected episode.
   - Generates versioned reports (`Version = 1, 2, ...`) containing `summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`.
   - Cannot modify backend-computed metrics, timestamps, thresholds, or `sourceEventIds`.

## 2. Runtime Configuration and Secrets Hygiene

The backend adapter (`AiReportsService`) reads AI configuration from environment variables mapped to `Ai:*` settings:

- `AI_ENDPOINT`: OpenAI-compatible Chat Completions HTTP endpoint (default in `.env.example`: `https://openrouter.ai/api/v1/chat/completions`; also compatible with local endpoints such as Ollama at `http://localhost:11434/v1/chat/completions` or a controlled HTTP stub in CI/tests).
- `AI_MODEL`: Model identifier passed in the request payload (default in `.env.example`: `openrouter/free`).
- `AI_API_KEY`: Bearer API key (empty by default in `.env.example`; set locally in `.env` when enabling live reports; never commit `.env` or real keys and never print keys to application or CI logs).
- `AI_TIMEOUT_SECONDS`: Per-request HTTP timeout in seconds (default `90`, clamped to `1..300`).

## 3. Response Validation and Failure Modes

- **Schema and Size Validation:** Responses exceeding `64,000` characters or failing strict JSON schema validation (`summary` as non-empty string up to `3,000` chars; `hypotheses`, `recommendedChecks`, and `dataLimitations` as non-empty string arrays; no unexpected or missing fields) are rejected and persisted as `GENERATION_FAILED` with `summary: null` and a sanitized `errorMessage`.
- **Unconfigured AI (`UNAVAILABLE`):** When `AI_ENDPOINT`, `AI_MODEL`, or `AI_API_KEY` is omitted, reports are persisted with status `UNAVAILABLE` and `summary: null` without making external HTTP calls.
- **Provider Outage or Timeout (`GENERATION_FAILED`):** HTTP 4xx/5xx responses, network failures, or timeouts transition the report to `GENERATION_FAILED` with `summary: null`.
- **Insufficient Data Guardrail (`INSUFFICIENT_DATA`):** For episodes without 5 complete baseline windows, the backend prefixes `summary` with `"Insufficient data to confirm degradation."`, prefixes each hypothesis with `"Unconfirmed hypothesis:"`, and appends an explicit data-limitation statement.
- **Alert Isolation:** `ERROR` and `CRITICAL` event ingestion and alerting (`GET /api/alerts` and webhook delivery) operate independently and are never blocked by AI unavailability, timeouts, or schema errors.

## 4. Limitations

- All event streams and scenarios produced by `tools/event-generator/generate_events.py` (`normal`, `warn-spike`, `gradual-degradation`, `critical-once`) are synthetic. Passing tests on synthetic logs verifies deterministic rule behavior, lead time before synthetic `ERROR` events, schema validation, and failure isolation, but **do not constitute empirical proof of predicting physical failures in real production machinery**.
- Generated summaries, hypotheses, and recommended checks are decision-support aids and require operator verification.

## 5. Verification Status

- **Automated Integration and Scenario Tests (HTTP Stub):**
  - Executed `dotnet test tests/api-integration/ApiIntegrationTests.csproj -c Release --collect:"XPlat Code Coverage" --verbosity normal` -> **all PASS** (~90.8% line coverage, including deterministic `normal`, `warn-spike`, and `gradual-degradation` scenarios, `INSUFFICIENT_DATA`, duplicate `eventId` idempotency, host restart recovery, schema validation failures, missing config `UNAVAILABLE` mode, factual immutability checks, and alert isolation in `EarlyWarningScenarioQaTests.cs`).
- **Repository Hygiene, Contract, Fixture, Generator, and Webhook Stub Unit Tests:**
  - Executed `python -B -m unittest discover -s tests -v` -> **all PASS** (including Compose, `.env.example`, OpenAPI contract, JSON fixtures, CI workflow, secret scanning, generator, and webhook-stub checks).
- **CI Full Compose Smoke Test (Secret-Free HTTP Stub):**
  - Executed in GitHub Actions (`e2e-smoke` job) and locally with `E2E_REQUIRED=1` and `E2E_EXPECT_AI_READY=1` against a secret-free local HTTP AI stub -> **PASS** (`test_critical_flow.py` and `test_early_warning_flow.py`, `READY` AI report persisted and read via API, full Compose teardown verified).
- **Local Live Model Verification Run (Docker Compose + OpenRouter):**
  - Executed `python -B -m unittest tests/e2e/test_early_warning_flow.py -v` with `E2E_REQUIRED=1` against the local Compose stack configured with OpenRouter (`AI_MODEL=openrouter/free`) -> **PASS**, confirming negative `normal` isolation, `gradual-degradation` detection prior to `firstError`, terminal AI report generation (`READY` persisted in PostgreSQL and verified via `GET /api/early-warnings/{episodeId}/reports`), and independent `CRITICAL` alert delivery.
