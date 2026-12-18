# AI Architecture and Runtime Behavior

## 1. Separate responsibilities

The system contains two distinct AI-related subsystems. Deterministic detection is performed by backend code; generative models provide narrative support and contextual Q&A. A model never owns or changes telemetry facts.

### Deterministic early-warning detection

`EarlyWarningDetectionService` evaluates each machine independently using closed 60-second UTC windows. It requires five preceding complete baseline windows with observed activity. The baseline is the average number of `WARN` events in those windows. The default threshold is:

```text
threshold = max(baseline + 2, baseline * 1.5)
```

An episode opens after two consecutive complete windows exceed the threshold. The baseline, threshold, window parameters, rule version, per-window counts, and source event IDs are persisted with the episode. Later data can update the episode and append a report version, but it does not raise the frozen baseline or threshold.

When the required history is incomplete, the backend records `INSUFFICIENT_DATA` instead of confirming degradation. Unknown baseline and threshold values remain `null`. A single short `WARN` spike is not sufficient to open a confirmed episode.

### Asynchronous AI diagnostic reports

The report pipeline consists of `EarlyWarningReportQueue`, `AiReportWorker`, `AiReportsService`, and `EarlyWarningReportService`. It runs outside event ingestion and creates versioned reports associated with an episode.

The provider receives a bounded JSON evidence snapshot created by the backend. The response must be a JSON object with exactly four fields:

- `summary`: a non-empty string, up to 3,000 characters.
- `hypotheses`: an array of non-empty strings.
- `recommendedChecks`: an array of non-empty strings.
- `dataLimitations`: an array of non-empty strings.

Unexpected or missing fields, invalid types, empty values, oversized responses, provider errors, and timeouts are rejected. The backend remains authoritative for all machine identifiers, event IDs, timestamps, window metrics, thresholds, and detection state. AI output contributes narrative only.

## 2. Diagnostic report provider configuration

`AiReportsService` uses an OpenAI-compatible Chat Completions endpoint. Configure the provider through the root `.env` file when using Docker Compose, or the equivalent .NET configuration keys when running the API directly.

| Environment variable | Purpose |
|---|---|
| `AI_ENDPOINT` | Full Chat Completions endpoint URL |
| `AI_MODEL` | Model identifier sent in the request |
| `AI_API_KEY` | Bearer token for the provider |
| `AI_TIMEOUT_SECONDS` | Request timeout in seconds (default `90`, clamped by the backend to 1 to 300 seconds) |

The `.env.example` defaults target the OpenRouter free-model router. A compatible endpoint can also be supplied by a local inference service or a controlled HTTP stub. Do not commit provider keys or include sensitive production data in evidence sent to an external provider.

## 3. Report lifecycle and failure isolation

Report lifecycle states are explicit:

- `GENERATION_PENDING`: queued for background processing.
- `GENERATING`: the provider request is in progress.
- `READY`: the response passed schema validation and the narrative is available.
- `GENERATION_FAILED`: provider failure, timeout, malformed JSON, or schema validation failure.
- `UNAVAILABLE`: required provider configuration is missing; no provider request is made.

Only `READY` represents a completed report. Failed or unavailable reports do not contain a fabricated summary. For `INSUFFICIENT_DATA` episodes, the report explicitly states that degradation is unconfirmed and explains the missing baseline history.

AI report generation is isolated from core system behavior. Missing configuration, provider outages, timeouts, and invalid responses do not block event ingestion, `ERROR`/`CRITICAL` alert creation, or webhook dispatch. Episode facts and source event references remain available even when no AI report can be produced.

## 4. Contextual chat with local Ollama

`POST /api/chat` is a separate synchronous endpoint backed by `OllamaChatService`. It does not use the diagnostic-report provider settings. Configure:

| Environment variable | Purpose | Default |
|---|---|---|
| `OLLAMA_URL` | Ollama base URL reachable from the API container | `http://host.docker.internal:11434` |
| `OLLAMA_MODEL` | Local Ollama model | `qwen3:8b` |
| `OLLAMA_TIMEOUT_SECONDS` | Request timeout | `180` seconds |

The request accepts 1 to 30 `user`/`assistant` messages, up to 4,000 characters per message, and requires the final message to have the `user` role. The backend injects a read-only database snapshot containing up to 10 active early-warning episodes, the 20 latest alerts, and event counts by severity for the preceding 24 hours. Model output is returned as `reply`; `<think>...</think>` reasoning blocks are removed before the response is sent. Invalid request history returns `400`; Ollama transport, timeout, or response errors return `503 Service Unavailable`.

The current frontend `/ai/assistant` screen still uses local mock replies and is not connected to this endpoint. The API can be tested independently through Swagger UI or an HTTP client.

## 5. Verification strategy

- **Detector scenarios:** use the deterministic generator with fixed seeds to check normal behavior, a short `warn-spike`, and `gradual-degradation`. Compare episode timing with the separate ground-truth JSON, including lead time before the synthetic `ERROR` event.
- **Data integrity:** verify that every `sourceEventId` belongs to the correct machine and time window, duplicate events do not inflate counts, and report version history survives an application restart.
- **Schema and immutability:** use controlled HTTP provider responses to test valid output, missing/extra fields, invalid types, empty values, oversized output, and attempts to introduce telemetry facts not present in the backend evidence.
- **Failure isolation:** test missing configuration (`UNAVAILABLE`), provider errors, timeouts, malformed JSON, and webhook delivery while confirming that event ingestion and critical alerting continue.
- **Chat behavior:** test message-count/length validation, database context bounds, removal of `<think>` blocks, and `503` mapping for unavailable Ollama.
- **End-to-end behavior:** run the Compose stack with a local HTTP AI stub and verify event ingestion, alert delivery, early-warning detection, report persistence/versioning, and browser rendering.

The automated CI path uses controlled HTTP stubs and does not require production credentials. A separate local run can verify an actual OpenRouter-compatible provider and a local Ollama model.

## 6. Limitations and data handling

All telemetry generated by `tools/event-generator/generate_events.py` and stored in the repository fixtures is synthetic. Passing tests demonstrates software behavior, reproducibility, detector behavior against known scenarios, schema enforcement, and failure isolation. It is not empirical evidence that the system predicts physical failures in real industrial machinery.

AI summaries, hypotheses, and recommended checks are decision-support content, not confirmed root causes or control instructions. Operators must validate them against source telemetry and operational procedures. Do not submit confidential production data to an external AI provider.
