# End-to-End Demonstration Scenario (`v1.0.0`)

This runbook defines the repeatable demonstration script for both the **baseline event-to-webhook flow** and the **early warning + AI narrative report extension**. All events are synthetic (`press-01`, `lathe-02`, `cnc-03`, `conveyor-04`); synthetic scenarios demonstrate software behavior and **do not prove physical failure prediction on real machinery**.

## 0. Clean-Clone Startup (No Secrets Committed)

1. Clone the repository at tag `v1.0.0` (or the target demo branch) into a clean directory and create `.env` from `.env.example`:
   ```bash
   copy .env.example .env
   ```
2. Edit `.env` locally (do not commit it):
   - Set `POSTGRES_PASSWORD` to a local development password (for example `demo-local-pass`).
   - Leave `AI_API_KEY` empty to demonstrate `UNAVAILABLE` graceful degradation, or set a valid OpenRouter key (`AI_ENDPOINT=https://openrouter.ai/api/v1/chat/completions`, `AI_MODEL=openrouter/free`, `AI_TIMEOUT_SECONDS=90`) to demonstrate live `READY` AI reports.
3. Build and start the stack:
   ```bash
   docker compose up --build -d
   docker compose ps
   ```
   Confirm `db`, `api`, and `webhook-stub` are `healthy` and `http://127.0.0.1:5136/api/health` returns `200` (`{"status":"healthy"}`).

## 1. Part 1 - Baseline Flow (`Event -> List/Filter -> Status Change -> Alert -> Webhook Stub`)

1. **Generate a controlled `CRITICAL` event:**
   ```bash
   docker compose --profile generator run --rm event-generator --send --scenario critical-once --machine press-01 --with-event-id
   ```
2. **Inspect in Dashboard (`http://127.0.0.1:5173`):**
   - Open **Events**, filter by machine `press-01` and severity `CRITICAL`, and open the event details.
   - Change the event status from `NEW` -> `ACKNOWLEDGED` -> `RESOLVED` and refresh the page (`F5`) to confirm persistence in PostgreSQL.
3. **Verify Alert and Local Webhook Receiver:**
   - Open **Alerts** in the dashboard (or `GET http://127.0.0.1:5136/api/alerts`) and verify the `ERROR_CRITICAL` alert has `deliveryStatus: SENT`.
   - Open `http://127.0.0.1:8090/requests` and confirm `webhook-stub` received the JSON payload for the `press-01` `CRITICAL` event.

## 2. Part 2 - Early Warning & AI Extension (`Normal -> Gradual WARN -> Episode -> AI Report v1 -> v2 -> sourceEventIds`)

1. **Normal baseline check (no false episode):**
   ```bash
   docker compose --profile generator run --rm event-generator --send --scenario normal --machine press-01 --seed 1 --start 2026-12-20T07:00:00Z
   ```
   Verify `GET http://127.0.0.1:5136/api/early-warnings` returns `[]` (normal variability does not trigger an episode).
2. **Gradual `WARN` degradation (`OPEN` episode before synthetic `ERROR`):**
   ```bash
   docker compose --profile generator run --rm event-generator --send --scenario gradual-degradation --machine conveyor-04 --seed 7 --start 2026-12-20T08:00:00Z
   ```
   Inspect `GET http://127.0.0.1:5136/api/early-warnings` (or Swagger UI `http://127.0.0.1:5136/swagger` / Early Warnings UI view):
   - **Backend Facts (immutable):** `machineId: "conveyor-04"`, `status: "OPEN"`, `ruleVersion: "1.0"`, `baselineWarnAverage`, frozen `threshold`, `currentWarnCount`, per-window counts (`windows`), and exact `sourceEventIds`.
   - **AI Narrative Report (`version: 1`):** Inspect `GET http://127.0.0.1:5136/api/early-warnings/{episodeId}/reports` and highlight the strict separation between backend metrics/event IDs and AI-generated `summary`, `hypotheses` (uncertain possibilities), `recommendedChecks`, and `dataLimitations`.
3. **New `WARN` data -> Report `version: 2` and updated `sourceEventIds`:**
   Send additional `WARN` events for `conveyor-04` in the next 60 s window (`2026-12-20T08:11:00Z` .. `2026-12-20T08:11:50Z`) via `POST http://127.0.0.1:5136/api/events`, then re-query `GET http://127.0.0.1:5136/api/early-warnings/{episodeId}` and `GET http://127.0.0.1:5136/api/early-warnings/{episodeId}/reports`:
   - Confirm `lastUpdatedAt` and `sourceEventIds` include the newly ingested `WARN` events while `baselineWarnAverage` and `threshold` remain frozen.
   - Confirm a new report `version: 2` is appended while `version: 1` remains preserved in history.
4. **Edge Cases - Insufficient Baseline (`INSUFFICIENT_DATA`) and AI Unavailability (`UNAVAILABLE`):**
   - Sending `WARN` events spanning 6 minutes without 5 full preceding baseline windows creates an episode with `status: "INSUFFICIENT_DATA"`, `baselineWarnAverage: null`, `threshold: null`, and reports prefixed with `"Insufficient data to confirm degradation."` and `"Unconfirmed hypothesis:"`.
   - Removing `AI_API_KEY` from `.env` and restarting `api` (`docker compose up -d api`) transitions new reports to `status: "UNAVAILABLE"` (`summary: null`), while event ingestion and `CRITICAL` webhook alerts continue unaffected.

- If the configured AI provider returns an HTTP error, times out, or sends invalid JSON, the report transitions to `status: "GENERATION_FAILED"` (`summary: null`) without blocking event ingestion or alerts.

## 3. Teardown

```bash
docker compose down --remove-orphans
```
