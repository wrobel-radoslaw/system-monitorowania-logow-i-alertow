# AI Usage, Early Warning Detection, and Verification

## 1. Two-Layer Architecture

The early warning extension separates deterministic anomaly detection from generative narrative reporting:

1. **Deterministic Statistical Rule (`ruleVersion: "1.0"`):**
   - Evaluates closed 60-second `WARN` event windows per `machineId` using event-time watermarks.
   - Computes `baselineWarnAverage` over 5 baseline windows and freezes `threshold = max(baselineWarnAverage + 2, baselineWarnAverage * 1.5)`.
   - Opens an episode (`OPEN`) when 2 consecutive closed windows exceed `threshold`.
   - Marks episodes lacking complete baseline history as `INSUFFICIENT_DATA`.
   - Records exact `sourceEventIds`, window metrics, `detectedAt`, and `lastUpdatedAt` in PostgreSQL (`EarlyWarningEpisodes`).

2. **LLM Narrative Report Layer (`EarlyWarningReports`):**
   - Consumes only the serialized backend evidence snapshot (`EvidenceJson`) for a detected episode.
   - Generates versioned reports (`Version = 1, 2, ...`) containing `summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`.
   - Cannot modify backend-computed metrics, timestamps, thresholds, or `sourceEventIds`.

## 2. Runtime Configuration and Secrets Hygiene

The backend adapter reads AI configuration from environment variables (mapped to `Ai:*` settings):

- `AI_ENDPOINT`: OpenAI-compatible chat completions endpoint (for example local Ollama at `http://localhost:11434/v1/chat/completions` or a controlled HTTP stub in tests).
- `AI_MODEL`: Local or configured model identifier (for example `qwen2.5:3b` or `llama3.2:3b` for local CPU/laptop execution without paid external APIs).
- `AI_API_KEY`: API key value (`change-me-dev-only` for local non-authenticated endpoints; never commit real keys or print them in logs).
- `AI_TIMEOUT_SECONDS`: Per-request HTTP timeout in seconds.

## 3. Response Validation and Failure Modes

- **Schema Validation:** Responses must be valid JSON matching the expected contract (`summary` as non-empty string, `hypotheses`, `recommendedChecks`, and `dataLimitations` as string arrays, with no unexpected fields). Invalid payloads are rejected and stored as `GENERATION_FAILED` with `summary: null` and an `errorMessage`.
- **Unconfigured AI:** When AI settings are omitted, reports are persisted with status `UNAVAILABLE` and `summary: null`.
- **Provider Outage or Timeout:** HTTP 5xx errors or timeouts transition the report to `GENERATION_FAILED` with `summary: null`.
- **Insufficient Data Guardrail:** For `INSUFFICIENT_DATA` episodes, the backend prefixes `summary` with `"Insufficient data to confirm degradation."`, prefixes each hypothesis with `"Unconfirmed hypothesis:"`, and appends a data-limitation statement.
- **Alert Isolation:** `ERROR` and `CRITICAL` event alerting (`GET /api/alerts` and webhook delivery) operates independently and is never blocked by AI unavailability or schema errors.

## 4. Limitations

- Synthetic log scenarios produced by `tools/event-generator/generate_events.py` verify rule behavior, lead time before synthetic `ERROR` events, schema validation, and failure handling. They do not constitute empirical proof of predicting physical hardware failures in production machinery.
- Generated summaries, hypotheses, and recommended checks are decision-support aids and require operator verification.

## 5. Verification Status

- **Automated Integration and Scenario Tests (HTTP Stub):**
  - Executed `dotnet test tests/api-integration/ApiIntegrationTests.csproj -c Release --verbosity normal` -> **103/103 PASS** (including deterministic `normal`, `warn-spike`, and `gradual-degradation` scenarios, schema validation failures, missing config `UNAVAILABLE` mode, factual immutability checks, and alert isolation in `EarlyWarningScenarioQaTests.cs`).
- **Repository Hygiene, Generator, and Webhook Stub Unit Tests:**
  - Executed `python -B -m unittest discover -s tests -v` -> **95/95 PASS** (including Compose, `.env.example`, secret scanning, generator, and webhook-stub checks).
- **Local Live Model Verification Run (Docker Compose + OpenRouter):**
  - Executed `python -B -m unittest tests/e2e/test_early_warning_flow.py -v` with `E2E_REQUIRED=1` against the local Compose stack (`db`, `api`, `frontend`, `webhook-stub`) configured with OpenRouter (`AI_MODEL` set to `openrouter/free`) -> **1/1 PASS (118.8s)**, confirming negative `normal` isolation, `gradual-degradation` detection prior to `firstError`, terminal AI report generation, and independent `CRITICAL` alert delivery.
